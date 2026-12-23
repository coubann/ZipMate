using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using ZipMate;

[assembly: AssemblyTitle("ZipMate 安装程序")]
[assembly: AssemblyDescription("ZipMate 压缩管家安装与卸载程序")]
[assembly: AssemblyCompany("ZipMate Project")]
[assembly: AssemblyProduct("ZipMate")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]
[assembly: AssemblyInformationalVersion("1.1.1")]
[assembly: ComVisible(false)]

namespace ZipMateSetup
{
    public class InstallOptions
    {
        public string InstallDir = "";
        public bool DesktopShortcut = true;
        public bool StartMenuShortcut = true;
        public bool RegisterIntegration = true;
        public bool LaunchAfterInstall;
        public string SetupExePath;
    }

    public class InstallResult
    {
        public bool Success;
        public string Message = "";
        public string Detail = "";
        public string InstalledExe = "";
        public List<string> Warnings = new List<string>();
    }

    public static class InstallerCore
    {
        public const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZipMate";
        public static readonly string ProductLabel = "ZipMate 压缩管家 " + AppInfo.Version;

        public static string DefaultInstallDir
        {
            get
            {
                string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(baseDir, "Programs", "ZipMate");
            }
        }

        private static string Q(string text) { return "\"" + text + "\""; }

        public static void CleanupDirectoryQuietly(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && Directory.Exists(path)) Directory.Delete(path, true); }
            catch (Exception) { }
        }

        public static string ExtractEmbeddedPayload(out string tempRoot)
        {
            tempRoot = Path.Combine(Path.GetTempPath(), "ZipMateSetup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ZipMate.payload.zip"))
            {
                if (s == null) throw new InvalidOperationException("安装包资源缺失：ZipMate.payload.zip");
                using (ZipArchive archive = new ZipArchive(s, ZipArchiveMode.Read))
                    archive.ExtractToDirectory(tempRoot);
            }
            string payload = Path.Combine(tempRoot, "ZipMate");
            if (!File.Exists(Path.Combine(payload, "ZipMate.exe")) || !File.Exists(Path.Combine(payload, "engine", "7z.exe")))
                throw new InvalidOperationException("安装包中的 ZipMate 文件不完整。");
            return payload;
        }

        public static InstallResult InstallFromPayload(string payloadDir, InstallOptions options)
        {
            InstallResult result = new InstallResult();
            try
            {
                if (options == null) throw new ArgumentNullException("options");
                if (string.IsNullOrEmpty(options.InstallDir)) throw new ArgumentException("没有指定安装目录。");
                if (string.IsNullOrEmpty(options.SetupExePath)) options.SetupExePath = Application.ExecutablePath;
                if (!File.Exists(options.SetupExePath)) throw new FileNotFoundException("安装程序自身文件不存在。", options.SetupExePath);
                string dest = Path.GetFullPath(options.InstallDir).TrimEnd('\\');
                if (dest.Length == 2 && dest[1] == ':') dest += "\\";
                string sourceExe = Path.Combine(payloadDir, "ZipMate.exe");
                if (!File.Exists(sourceExe) || !File.Exists(Path.Combine(payloadDir, "engine", "7z.exe")))
                    throw new InvalidOperationException("安装源文件不完整；请重新下载安装包。");

                if (File.Exists(dest)) throw new IOException("安装路径是一个文件，请选择一个文件夹。");
                Directory.CreateDirectory(dest);
                CopyPayload(payloadDir, dest);

                string installedExe = Path.Combine(dest, "ZipMate.exe");
                string uninstaller = Path.Combine(dest, "ZipMate-Uninstall.exe");
                if (!string.Equals(Path.GetFullPath(options.SetupExePath), Path.GetFullPath(uninstaller), StringComparison.OrdinalIgnoreCase))
                    File.Copy(options.SetupExePath, uninstaller, true);

                string desktopLink = null;
                string startMenuFolder = null;
                if (options.DesktopShortcut)
                {
                    desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ZipMate.lnk");
                    if (!CreateShortcut(desktopLink, installedExe, "", "ZipMate 压缩管家", installedExe))
                        result.Warnings.Add("桌面快捷方式创建失败。");
                }
                if (options.StartMenuShortcut)
                {
                    startMenuFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ZipMate");
                    Directory.CreateDirectory(startMenuFolder);
                    if (!CreateShortcut(Path.Combine(startMenuFolder, "ZipMate.lnk"), installedExe, "", "ZipMate 压缩管家", installedExe))
                        result.Warnings.Add("开始菜单快捷方式创建失败。");
                    CreateShortcut(Path.Combine(startMenuFolder, "卸载 ZipMate.lnk"), uninstaller, "--uninstall",
                        "卸载 ZipMate 压缩管家", installedExe);
                }

                if (options.RegisterIntegration)
                {
                    ShellInstallResult shell = ShellIntegration.InstallForExe(installedExe);
                    if (!shell.Success)
                    {
                        result.Success = false;
                        result.Message = shell.Message;
                        result.Detail = shell.Detail;
                        return result;
                    }
                }

                using (RegistryKey marker = Registry.CurrentUser.CreateSubKey(@"Software\ZipMate"))
                {
                    marker.SetValue("InstallDir", dest, RegistryValueKind.String);
                    marker.SetValue("Uninstaller", uninstaller, RegistryValueKind.String);
                    if (!string.IsNullOrEmpty(desktopLink)) marker.SetValue("DesktopShortcut", desktopLink, RegistryValueKind.String);
                    if (!string.IsNullOrEmpty(startMenuFolder)) marker.SetValue("StartMenuFolder", startMenuFolder, RegistryValueKind.String);
                    marker.SetValue("InstalledBy", "ZipMate-Setup", RegistryValueKind.String);
                }
                WriteUninstallEntry(dest, installedExe, uninstaller);
                Native.NotifyAssociationsChanged();

                result.Success = true;
                result.InstalledExe = installedExe;
                result.Message = "ZipMate 已安装到：\r\n" + dest
                    + (result.Warnings.Count > 0 ? "\r\n\r\n提示：\r\n- " + string.Join("\r\n- ", result.Warnings.ToArray()) : "");
                return result;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("安装 ZipMate", ex);
                result.Success = false;
                result.Message = ex.Message;
                result.Detail = ex.ToString();
                return result;
            }
        }

        private static void CopyPayload(string payloadDir, string dest)
        {
            string payloadRoot = Path.GetFullPath(payloadDir).TrimEnd('\\') + "\\";
            foreach (string file in Directory.GetFiles(payloadDir, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(payloadRoot.Length);
                if (rel.StartsWith("data\\", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(rel, "ZipMate-Uninstall.exe", StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(dest, rel);
                string targetDir = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);
                File.Copy(file, target, true);
            }
        }

        private static void WriteUninstallEntry(string installDir, string installedExe, string uninstaller)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
            {
                key.SetValue("DisplayName", ProductLabel, RegistryValueKind.String);
                key.SetValue("DisplayVersion", AppInfo.Version, RegistryValueKind.String);
                key.SetValue("Publisher", "ZipMate Project", RegistryValueKind.String);
                key.SetValue("DisplayIcon", installedExe + ",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                key.SetValue("UninstallString", Q(uninstaller) + " --uninstall", RegistryValueKind.String);
                key.SetValue("QuietUninstallString", Q(uninstaller) + " --uninstall --silent", RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                try
                {
                    long bytes = Directory.GetFiles(installDir, "*", SearchOption.AllDirectories).Sum(delegate(string f) { return new FileInfo(f).Length; });
                    key.SetValue("EstimatedSize", (int)Math.Max(1, bytes / 1024), RegistryValueKind.DWord);
                }
                catch (Exception) { }
            }
        }

        public static bool CreateShortcut(string shortcutPath, string target, string arguments, string description, string iconPath)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortCut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description ?? "" });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(target) });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                return File.Exists(shortcutPath);
            }
            catch (Exception ex)
            {
                AppPaths.LogException("创建快捷方式 " + shortcutPath, ex);
                return false;
            }
            finally
            {
                try { if (shortcut != null) Marshal.FinalReleaseComObject(shortcut); } catch (Exception) { }
                try { if (shell != null) Marshal.FinalReleaseComObject(shell); } catch (Exception) { }
            }
        }

        public static bool IsInstalledAt(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "ZipMate.exe"));
        }

        public static int UninstallFromDirectory(string installDir, bool removeFiles)
        {
            string notes = "";
            try
            {
                installDir = Path.GetFullPath(installDir).TrimEnd('\\');
                string desktopLink = null;
                string startMenuFolder = null;
                using (RegistryKey marker = Registry.CurrentUser.OpenSubKey(@"Software\ZipMate"))
                {
                    if (marker != null)
                    {
                        desktopLink = marker.GetValue("DesktopShortcut") as string;
                        startMenuFolder = marker.GetValue("StartMenuFolder") as string;
                    }
                }
                if (string.IsNullOrEmpty(desktopLink))
                    desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ZipMate.lnk");
                if (string.IsNullOrEmpty(startMenuFolder))
                    startMenuFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ZipMate");
                try { if (File.Exists(desktopLink)) File.Delete(desktopLink); } catch (Exception ex) { AppPaths.LogException("删除桌面快捷方式", ex); notes += "桌面快捷方式未能删除；"; }
                try { if (Directory.Exists(startMenuFolder)) Directory.Delete(startMenuFolder, true); } catch (Exception ex) { AppPaths.LogException("删除开始菜单快捷方式", ex); notes += "开始菜单快捷方式未能删除；"; }

                ShellInstallResult shell = ShellIntegration.Uninstall();
                if (!shell.Success) notes += shell.Message + "；";
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false);
                Native.NotifyAssociationsChanged();
                if (removeFiles)
                {
                    string cmd = "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q " + Q(installDir);
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmd);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                    Process.Start(psi);
                }
                return shell.Success ? 0 : 1;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("卸载 ZipMate", ex);
                return 1;
            }
        }
    }

    public class SetupForm : Form
    {
        private readonly string _payloadDir;
        private readonly string _payloadTempRoot;
        private TextBox _dirBox;
        private CheckBox _desktop;
        private CheckBox _startMenu;
        private CheckBox _integration;
        private CheckBox _launch;
        private ProgressBar _progress;
        private Label _status;
        private Button _install;
        private Button _cancel;
        private LinkLabel _uninstallLink;
        public bool InstallSucceeded;
        public bool Cancelled;

        public SetupForm(string payloadDir, string payloadTempRoot)
        {
            _payloadDir = payloadDir;
            _payloadTempRoot = payloadTempRoot;
            Text = "ZipMate " + AppInfo.Version + " 安装程序";
            ClientSize = new Size(680, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            try { Icon = Icon.ExtractAssociatedIcon(Path.Combine(payloadDir, "ZipMate.exe")); }
            catch (Exception) { }

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 96;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush b = new LinearGradientBrush(header.ClientRectangle,
                    Color.FromArgb(9, 40, 91), Color.FromArgb(24, 103, 205), 15F))
                    e.Graphics.FillRectangle(b, header.ClientRectangle);
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(24, 255, 255, 255)))
                    e.Graphics.FillEllipse(glow, header.Width - 340, -170, 440, 310);
            };
            try
            {
                PictureBox logo = new PictureBox();
                logo.Image = Icon.ExtractAssociatedIcon(Path.Combine(payloadDir, "ZipMate.exe")).ToBitmap();
                logo.Size = new Size(54, 54);
                logo.Location = new Point(26, 21);
                logo.SizeMode = PictureBoxSizeMode.Zoom;
                logo.BackColor = Color.Transparent;
                header.Controls.Add(logo);
            }
            catch (Exception) { }
            Label ht = new Label();
            ht.Text = "安装 ZipMate 压缩管家";
            ht.AutoSize = true;
            ht.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            ht.ForeColor = Color.White;
            ht.BackColor = Color.Transparent;
            ht.Location = new Point(96, 20);
            header.Controls.Add(ht);
            Label hs = new Label();
            hs.Text = "7-Zip 内核 · WinRAR 风格桌面体验 · 安装快捷方式、右键菜单与压缩包关联";
            hs.AutoSize = true;
            hs.Font = new Font("Microsoft YaHei UI", 9F);
            hs.ForeColor = Color.FromArgb(214, 233, 255);
            hs.BackColor = Color.Transparent;
            hs.Location = new Point(99, 58);
            header.Controls.Add(hs);
            Controls.Add(header);

            Label intro = MakeLabel("选择安装位置，然后点击“安装”。安装程序会为当前用户注册右键菜单和压缩包打开方式。", 26, 115, 630, 42, Color.FromArgb(35, 49, 72), 9F);
            Controls.Add(intro);
            Label dl = MakeLabel("安装目录", 28, 168, 200, 22, Color.FromArgb(60, 78, 104), 9F);
            Controls.Add(dl);
            _dirBox = new TextBox();
            _dirBox.Location = new Point(28, 192);
            _dirBox.Size = new Size(534, 27);
            _dirBox.Text = InstallerCore.IsInstalledAt(InstallerCore.DefaultInstallDir)
                ? InstallerCore.DefaultInstallDir : InstallerCore.DefaultInstallDir;
            Controls.Add(_dirBox);
            Button browse = MakeButton("浏览…", false);
            browse.Location = new Point(572, 190);
            browse.Size = new Size(80, 31);
            browse.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "选择 ZipMate 的安装目录";
                    dlg.ShowNewFolderButton = true;
                    try { if (Directory.Exists(_dirBox.Text)) dlg.SelectedPath = _dirBox.Text; }
                    catch (Exception) { }
                    if (dlg.ShowDialog(this) == DialogResult.OK) _dirBox.Text = Path.Combine(dlg.SelectedPath, "ZipMate");
                }
            };
            Controls.Add(browse);
            Label exists = MakeLabel("如果目标目录已有 ZipMate，将执行更新 / 修复安装；其他文件不会被动。", 28, 228, 630, 22, Color.FromArgb(116, 131, 154), 8.25F);
            Controls.Add(exists);

            _desktop = MakeCheck("创建桌面快捷方式", 30, 268, true);
            _startMenu = MakeCheck("创建开始菜单快捷方式（含卸载入口）", 30, 298, true);
            _integration = MakeCheck("注册右键菜单与压缩包打开方式（RAR、7z、ZIP、TAR 等）", 30, 328, true);
            _launch = MakeCheck("安装完成后启动 ZipMate", 30, 358, true);
            Controls.Add(_desktop);
            Controls.Add(_startMenu);
            Controls.Add(_integration);
            Controls.Add(_launch);

            Label note = MakeLabel("说明：ZipMate 会为 39 种压缩包扩展名添加右键命令和“打开方式”，并写入当前用户默认关联。"
                + "如果你曾在 Windows“默认应用”中手动指定其他程序，系统会保留该选择；此时仍可从右键“打开方式”选择 ZipMate。"
                + "卸载入口位于开始菜单、设置 → 应用，或安装目录里的 ZipMate-Uninstall.exe。", 30, 397, 620, 54, Color.FromArgb(116, 131, 154), 8.25F);
            Controls.Add(note);

            _progress = new ProgressBar();
            _progress.Location = new Point(30, 457);
            _progress.Size = new Size(620, 14);
            _progress.Style = ProgressBarStyle.Continuous;
            Controls.Add(_progress);
            _status = MakeLabel("准备就绪。", 30, 476, 620, 24, Color.FromArgb(90, 107, 132), 8.25F);
            Controls.Add(_status);

            _install = MakeButton("安装", true);
            _install.Location = new Point(552, 507);
            _install.Size = new Size(98, 36);
            _install.Click += delegate(object s, EventArgs e) { DoInstall(); };
            Controls.Add(_install);
            _cancel = MakeButton("取消", false);
            _cancel.Location = new Point(454, 507);
            _cancel.Size = new Size(90, 36);
            _cancel.Click += delegate(object s, EventArgs e) { Cancelled = true; Close(); };
            Controls.Add(_cancel);
            AcceptButton = _install;
            CancelButton = _cancel;
            _uninstallLink = new LinkLabel();
            _uninstallLink.Text = "卸载目标目录中已安装的 ZipMate";
            _uninstallLink.AutoSize = true;
            _uninstallLink.Location = new Point(30, 516);
            _uninstallLink.Font = new Font("Microsoft YaHei UI", 8.25F);
            _uninstallLink.LinkColor = Color.FromArgb(75, 100, 135);
            _uninstallLink.LinkClicked += delegate(object s, LinkLabelLinkClickedEventArgs e) { StartUninstaller(); };
            Controls.Add(_uninstallLink);
            FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                InstallerCore.CleanupDirectoryQuietly(_payloadTempRoot);
            };
        }

        private static Label MakeLabel(string text, int x, int y, int w, int h, Color color, float size)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.ForeColor = color;
            l.Font = new Font("Microsoft YaHei UI", size);
            l.BackColor = Color.Transparent;
            return l;
        }

        private CheckBox MakeCheck(string text, int x, int y, bool value)
        {
            CheckBox cb = new CheckBox();
            cb.Text = text;
            cb.Location = new Point(x, y);
            cb.AutoSize = true;
            cb.Checked = value;
            cb.BackColor = Color.White;
            cb.ForeColor = Color.FromArgb(35, 49, 72);
            return cb;
        }

        private Button MakeButton(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(210, 222, 240);
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(15, 88, 199) : Color.FromArgb(231, 241, 255);
            b.BackColor = primary ? Color.FromArgb(23, 105, 224) : Color.White;
            b.ForeColor = primary ? Color.White : Color.FromArgb(35, 49, 72);
            b.Font = new Font("Microsoft YaHei UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private void DoInstall()
        {
            string dest = _dirBox.Text.Trim().Trim('"');
            if (dest.Length == 0)
            {
                MessageBox.Show(this, "请先选择安装目录。", "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try { dest = Path.GetFullPath(dest); }
            catch (Exception)
            {
                MessageBox.Show(this, "安装目录格式不正确。", "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (Directory.Exists(dest) && !installerHasExisting(dest))
            {
                string[] entries;
                try { entries = Directory.GetFileSystemEntries(dest); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "无法访问安装目录：" + ex.Message, "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (entries.Length > 0)
                {
                    MessageBox.Show(this, "目标文件夹不是空的，也不是已有的 ZipMate 安装目录。\n请选择一个空文件夹或 ZipMate 的安装目录。",
                        "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (File.Exists(dest))
            {
                MessageBox.Show(this, "目标路径是一个文件，请选择文件夹。", "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            InstallOptions options = new InstallOptions();
            options.InstallDir = dest;
            options.DesktopShortcut = _desktop.Checked;
            options.StartMenuShortcut = _startMenu.Checked;
            options.RegisterIntegration = _integration.Checked;
            options.SetupExePath = Application.ExecutablePath;
            _install.Enabled = false;
            _cancel.Enabled = false;
            _dirBox.Enabled = false;
            _desktop.Enabled = false;
            _startMenu.Enabled = false;
            _integration.Enabled = false;
            _launch.Enabled = false;
            _uninstallLink.Enabled = false;
            _progress.Style = ProgressBarStyle.Marquee;
            _status.Text = "正在复制程序并注册菜单与关联，请稍候…";
            Application.DoEvents();
            InstallResult result = InstallerCore.InstallFromPayload(_payloadDir, options);
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 100;
            if (!result.Success)
            {
                _install.Enabled = true;
                _cancel.Enabled = true;
                _dirBox.Enabled = true;
                _desktop.Enabled = true;
                _startMenu.Enabled = true;
                _integration.Enabled = true;
                _launch.Enabled = true;
                _uninstallLink.Enabled = true;
                _status.Text = "安装没有完成。";
                string details = result.Message;
                if (!string.IsNullOrEmpty(result.Detail)) details += "\r\n\r\n" + result.Detail;
                MessageBox.Show(this, details, "ZipMate 安装失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            InstallSucceeded = true;
            _status.Text = "安装完成。";
            Application.DoEvents();
            MessageBox.Show(this, result.Message, "ZipMate 安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (_launch.Checked)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(result.InstalledExe);
                    psi.UseShellExecute = true;
                    psi.WorkingDirectory = Path.GetDirectoryName(result.InstalledExe);
                    Process.Start(psi);
                }
                catch (Exception ex) { AppPaths.LogException("启动 ZipMate", ex); }
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        private bool installerHasExisting(string dir)
        {
            return File.Exists(Path.Combine(dir, "ZipMate.exe"));
        }

        private void StartUninstaller()
        {
            string dest = _dirBox.Text.Trim();
            string uninstaller = Path.Combine(dest, "ZipMate-Uninstall.exe");
            if (!File.Exists(uninstaller))
            {
                MessageBox.Show(this, "目标目录中没有找到 ZipMate-Uninstall.exe。\n如果 ZipMate 安装在其他位置，请从开始菜单或 Windows 设置 → 应用 中卸载。",
                    "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(uninstaller, "--uninstall");
                psi.UseShellExecute = true;
                psi.WorkingDirectory = dest;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法启动卸载程序：" + ex.Message, "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool uninstall = args.Any(delegate(string a) { return a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase); });
            bool silent = args.Any(delegate(string a) { return a.Equals("--silent", StringComparison.OrdinalIgnoreCase); });
            bool keepFiles = args.Any(delegate(string a) { return a.Equals("--keep-files", StringComparison.OrdinalIgnoreCase); });
            try
            {
                if (uninstall)
                {
                    string dir = Path.GetDirectoryName(Application.ExecutablePath);
                    if (!silent)
                    {
                        DialogResult answer = MessageBox.Show("将从本机卸载 ZipMate 压缩管家，并移除它添加的快捷方式、右键菜单和压缩包关联。\r\n\r\n不会删除你的压缩包或个人文件。是否继续？",
                            "卸载 ZipMate", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                        if (answer != DialogResult.OK) return 1223;
                    }
                    int code = InstallerCore.UninstallFromDirectory(dir, !keepFiles);
                    if (!silent)
                        MessageBox.Show(code == 0 ? "ZipMate 已卸载。" : "卸载已完成，但部分项目未能清理。请查看安装目录中的日志或重启后再试。",
                            "卸载 ZipMate", MessageBoxButtons.OK, code == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    return code;
                }

                if (silent)
                {
                    string dir = InstallerCore.DefaultInstallDir;
                    for (int i = 0; i < args.Length - 1; i++)
                        if (args[i].Equals("--dir", StringComparison.OrdinalIgnoreCase)) dir = args[i + 1];
                    string payloadTemp;
                    string payload = InstallerCore.ExtractEmbeddedPayload(out payloadTemp);
                    try
                    {
                        InstallOptions options = new InstallOptions();
                        options.InstallDir = dir;
                        options.SetupExePath = Application.ExecutablePath;
                        options.DesktopShortcut = !args.Any(delegate(string a) { return a.Equals("--no-desktop", StringComparison.OrdinalIgnoreCase); });
                        options.StartMenuShortcut = !args.Any(delegate(string a) { return a.Equals("--no-startmenu", StringComparison.OrdinalIgnoreCase); });
                        options.RegisterIntegration = !args.Any(delegate(string a) { return a.Equals("--no-integration", StringComparison.OrdinalIgnoreCase); });
                        InstallResult r = InstallerCore.InstallFromPayload(payload, options);
                        return r.Success ? 0 : 1;
                    }
                    finally { InstallerCore.CleanupDirectoryQuietly(payloadTemp); }
                }

                string temp;
                string extracted = InstallerCore.ExtractEmbeddedPayload(out temp);
                using (SetupForm form = new SetupForm(extracted, temp))
                {
                    Application.Run(form);
                    return form.InstallSucceeded ? 0 : (form.Cancelled ? 1223 : 1);
                }
            }
            catch (Exception ex)
            {
                AppPaths.LogException("安装程序", ex);
                if (!silent)
                    MessageBox.Show("安装程序遇到问题：\r\n" + ex.Message, "ZipMate 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
