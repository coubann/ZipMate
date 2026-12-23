using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZipMate
{
    internal enum CliAction
    {
        None, Open, ExtractHere, ExtractFolder, ExtractTo, Test, Info,
        AddDialog, Add7z, AddZip, Pack, InstallShell, UninstallShell, Wizard, About
    }

    internal class CliOptions
    {
        public CliAction Action = CliAction.None;
        public List<string> Positionals = new List<string>();
        public string Password;
        public int? Level;
        public bool EncryptNames;
        public bool Solid = true;
        public string Volume;
        public string OutputDir;
        public bool Notify;
        public bool Headless;

        public static CliOptions Parse(string[] args)
        {
            CliOptions o = new CliOptions();
            if (args == null) return o;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                string low = arg.ToLowerInvariant();
                if (low == "--open") { o.Action = CliAction.Open; continue; }
                if (low == "--extract-here") { o.Action = CliAction.ExtractHere; continue; }
                if (low == "--extract-folder") { o.Action = CliAction.ExtractFolder; continue; }
                if (low == "--extract-to") { o.Action = CliAction.ExtractTo; continue; }
                if (low == "--test") { o.Action = CliAction.Test; continue; }
                if (low == "--info") { o.Action = CliAction.Info; continue; }
                if (low == "--add-dialog") { o.Action = CliAction.AddDialog; continue; }
                if (low == "--add-7z") { o.Action = CliAction.Add7z; continue; }
                if (low == "--add-zip") { o.Action = CliAction.AddZip; continue; }
                if (low == "--pack") { o.Action = CliAction.Pack; continue; }
                if (low == "--install-shell") { o.Action = CliAction.InstallShell; continue; }
                if (low == "--uninstall-shell") { o.Action = CliAction.UninstallShell; continue; }
                if (low == "--wizard") { o.Action = CliAction.Wizard; continue; }
                if (low == "--about") { o.Action = CliAction.About; continue; }
                if (low == "--password")
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("--password 后面缺少密码参数。");
                    o.Password = args[++i];
                    continue;
                }
                if (low == "--level")
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("--level 后面缺少 0 到 9 的数字。");
                    int n;
                    if (!int.TryParse(args[++i], out n) || n < 0 || n > 9)
                        throw new ArgumentException("--level 必须是 0 到 9 的数字。");
                    o.Level = n;
                    continue;
                }
                if (low == "--volume")
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("--volume 后面缺少大小，例如 64m。");
                    o.Volume = args[++i];
                    continue;
                }
                if (low == "--out")
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("--out 后面缺少目标文件夹。");
                    o.OutputDir = args[++i];
                    continue;
                }
                if (low == "--encrypt-names") { o.EncryptNames = true; continue; }
                if (low == "--no-solid") { o.Solid = false; continue; }
                if (low == "--notify") { o.Notify = true; continue; }
                if (low == "--headless") { o.Headless = true; continue; }
                if (arg.StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException("未知参数：" + arg);
                o.Positionals.Add(arg);
            }
            if (o.Action == CliAction.None && o.Positionals.Count > 0) o.Action = CliAction.Open;
            return o;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                AppPaths.LogException("界面线程异常", e.Exception);
                if (!AppState.Headless)
                {
                    try { ErrorDialog.Show(null, "ZipMate 遇到问题", e.Exception.Message, e.Exception.ToString()); }
                    catch (Exception) { }
                }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                AppPaths.LogLine("未处理的异常：" + (e.ExceptionObject == null ? "(null)" : e.ExceptionObject.ToString()));
            };

            CliOptions options;
            try
            {
                options = CliOptions.Parse(args);
            }
            catch (Exception ex)
            {
                AppPaths.LogException("命令行参数", ex);
                if (!AppState.Headless)
                    MessageBox.Show("命令行参数有误：" + ex.Message, "ZipMate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }
            if (options.Headless) AppState.Headless = true;
            AppState.Settings = AppSettings.Load();
            int code = 0;
            try
            {
                code = Dispatch(options);
            }
            catch (Exception ex)
            {
                AppPaths.LogException("主流程异常", ex);
                if (!AppState.Headless)
                    ErrorDialog.Show(null, "ZipMate 遇到问题", ex.Message, ex.ToString());
                code = 1;
            }
            finally
            {
                if (AppState.Settings != null && AppState.Settings.CleanTempOnExit) TempFiles.CleanupViewRoot();
            }
            return code;
        }

        private static int Dispatch(CliOptions o)
        {
            switch (o.Action)
            {
                case CliAction.InstallShell:
                    {
                        ShellInstallResult r = ShellIntegration.Install();
                        if (o.Notify && !AppState.Headless)
                            MessageBox.Show(r.Message,
                                "ZipMate 菜单与关联", MessageBoxButtons.OK,
                                r.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                        return r.Success ? 0 : 1;
                    }
                case CliAction.UninstallShell:
                    {
                        ShellInstallResult r = ShellIntegration.Uninstall();
                        if (o.Notify && !AppState.Headless)
                            MessageBox.Show(r.Message,
                                "ZipMate 菜单与关联", MessageBoxButtons.OK,
                                r.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                        return r.Success ? 0 : 1;
                    }
                case CliAction.ExtractHere:
                    return CliTasks.Extract(o, CliAction.ExtractHere);
                case CliAction.ExtractFolder:
                    return CliTasks.Extract(o, CliAction.ExtractFolder);
                case CliAction.ExtractTo:
                    return CliTasks.Extract(o, CliAction.ExtractTo);
                case CliAction.Test:
                    return CliTasks.Test(o);
                case CliAction.Info:
                    return CliTasks.Info(o);
                case CliAction.AddDialog:
                    return CliTasks.AddDialog(o);
                case CliAction.Add7z:
                    return CliTasks.QuickPack(o, "7z");
                case CliAction.AddZip:
                    return CliTasks.QuickPack(o, "zip");
                case CliAction.Pack:
                    return CliTasks.Pack(o);
                case CliAction.About:
                    AboutDialog.Show(null);
                    return 0;
                case CliAction.Wizard:
                case CliAction.Open:
                case CliAction.None:
                default:
                    using (MainForm main = new MainForm())
                    {
                        if (o.Positionals.Count > 0) main.SetInitialPath(o.Positionals[0]);
                        if (o.Action == CliAction.Wizard) main.SetStartWizard(true);
                        Application.Run(main);
                    }
                    return 0;
            }
        }
    }

    internal static class CliTasks
    {
        private static void LogLine(string text)
        {
            AppPaths.LogLine(text);
        }

        private static int Fail(string title, string message, string details, int code)
        {
            AppPaths.LogLine(title + "：" + message + (string.IsNullOrEmpty(details) ? "" : "\r\n" + details));
            if (!AppState.Headless) ErrorDialog.Show(null, title, message, details ?? "");
            return code;
        }

        private static ArchiveListing LoadListing(string archive, ref string password, out int errorCode)
        {
            errorCode = 0;
            bool retry = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                ArchiveListing listing = SevenZipEngine.ListArchive(archive, password);
                if (listing.Success) return listing;
                if (!AppState.Headless && SevenZipEngine.LooksLikePasswordError(listing.AllText))
                {
                    string p = PasswordDialog.Ask(null, Path.GetFileName(archive), retry);
                    if (p == null) { errorCode = 1223; return null; }
                    password = p;
                    retry = true;
                    continue;
                }
                bool pwdError = SevenZipEngine.LooksLikePasswordError(listing.AllText);
                errorCode = 2;
                Fail("无法打开压缩包",
                    pwdError ? "密码不正确，或压缩包头部已加密且无法读取。"
                    : "这个文件不是 ZipMate 支持的压缩包，或者文件已经损坏。",
                    listing.AllText, 2);
                return null;
            }
            errorCode = 2;
            return null;
        }

        private static bool EnsurePassword(ArchiveListing listing, IEnumerable<ArchiveItem> items, ref string password, out int failureCode)
        {
            failureCode = 0;
            if (password != null) return true;
            if (items == null || !items.Any(delegate(ArchiveItem i) { return i.Encrypted; })) return true;
            if (AppState.Headless)
            {
                failureCode = Fail("需要密码", "压缩包内容已加密，静默模式请使用 --password 提供密码。", "", 2);
                return false;
            }
            string p = PasswordDialog.Ask(null, Path.GetFileName(listing.ArchivePath), false);
            if (p == null) { failureCode = 1223; return false; }
            password = p;
            return true;
        }

        private static bool TargetExistsCollision(List<ArchiveItem> subtree, string target, out int collisions)
        {
            collisions = 0;
            if (!Directory.Exists(target)) return false;
            foreach (ArchiveItem item in subtree)
            {
                if (item.IsDirectory) continue;
                try { if (File.Exists(Path.Combine(target, item.FullPath))) collisions++; }
                catch (Exception) { }
            }
            return collisions > 0;
        }

        public static int Extract(CliOptions o, CliAction action)
        {
            if (o.Positionals.Count < 1)
                return Fail("缺少压缩包", "请在命令中指定要解压的压缩包。", "", 2);
            string archive = Path.GetFullPath(o.Positionals[0]);
            if (!File.Exists(archive)) return Fail("找不到压缩包", "找不到这个压缩包：\n" + archive, archive, 2);
            string[] entryFilter = o.Positionals.Skip(1).ToArray();
            string password = string.IsNullOrEmpty(o.Password) ? null : o.Password;
            string parent = Path.GetDirectoryName(archive);
            // Common Explorer fast path: "Extract to <name>\" with a fresh target.
            // Skip the extra full archive listing; extraction itself will tell us if
            // a password is needed, and there cannot be overwrite collisions yet.
            if (AppState.Headless && entryFilter.Length == 0 && action == CliAction.ExtractFolder && string.IsNullOrEmpty(o.OutputDir))
            {
                string freshTarget = Path.Combine(parent, FileTypes.GetArchiveBaseName(archive));
                if (!Directory.Exists(freshTarget) && !File.Exists(freshTarget))
                    return ExtractFreshFolder(archive, freshTarget, password);
            }
            int listingError;
            ArchiveListing listing = LoadListing(archive, ref password, out listingError);
            if (listing == null) return listingError;
            List<ArchiveItem> subtree = entryFilter.Length > 0
                ? listing.GetSubtree(entryFilter) : new List<ArchiveItem>(listing.Items);
            if (entryFilter.Length > 0 && subtree.Count == 0)
                return Fail("找不到所选项目", "压缩包中没有找到指定的项目。", string.Join("\r\n", entryFilter), 2);

            string target;
            if (!string.IsNullOrEmpty(o.OutputDir))
            {
                try { target = Path.GetFullPath(o.OutputDir); }
                catch (Exception ex) { return Fail("目标路径无效", ex.Message, o.OutputDir, 2); }
            }
            else if (action == CliAction.ExtractHere) target = parent;
            else if (action == CliAction.ExtractFolder) target = Path.Combine(parent, FileTypes.GetArchiveBaseName(archive));
            else
            {
                if (AppState.Headless)
                    return Fail("需要目标文件夹", "静默模式下使用 --extract-to 时，请同时提供 --out <目标文件夹>。", "", 2);
                string defaultTarget = Path.Combine(parent, FileTypes.GetArchiveBaseName(archive));
                target = ExtractTargetDialog.Ask(null, defaultTarget);
                if (string.IsNullOrEmpty(target)) return 1223;
            }
            if (File.Exists(target))
                return Fail("目标路径无效", "目标路径是一个文件，不是文件夹。", target, 2);
            int collisions;
            if (TargetExistsCollision(subtree, target, out collisions) && collisions > 0)
            {
                if (!AppState.Headless && !ConfirmDialog.Ask(null, "目标位置已有同名文件",
                    "目标位置已有 " + collisions + " 个同名文件。\n\n继续会覆盖这些文件，是否继续？",
                    "覆盖并继续", "取消", true)) return 1223;
            }
            int pwdFailure;
            if (!EnsurePassword(listing, subtree, ref password, out pwdFailure)) return pwdFailure;
            long extractionBytes = subtree.Where(delegate(ArchiveItem i) { return !i.IsDirectory; })
                .Sum(delegate(ArchiveItem i) { return i.Size; });

            ExtractRequest request = new ExtractRequest();
            request.ArchivePath = archive;
            request.TargetDirectory = target;
            request.Password = password;
            request.Entries = entryFilter.Length > 0 ? entryFilter : null;
            EngineResult result = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                request.Password = password;
                result = ProgressDialog.Execute(null, "正在解压", "目标：" + target,
                    delegate(IProgressReporter reporter) { return SevenZipEngine.Extract(request, reporter); }, extractionBytes);
                if (result.Success || result.Cancelled) break;
                if (!AppState.Headless && SevenZipEngine.LooksLikePasswordError(result))
                {
                    string p = PasswordDialog.Ask(null, Path.GetFileName(archive), true);
                    if (p == null) return 1223;
                    password = p;
                    continue;
                }
                break;
            }
            if (result == null) return 2;
            if (result.Cancelled) return 1223;
            if (!result.Success)
                return Fail("解压失败", SevenZipEngine.FriendlyError(result), result.AllText,
                    result.ExitCode > 0 ? result.ExitCode : 2);

            int files = subtree.Count(delegate(ArchiveItem i) { return !i.IsDirectory; });
            long bytes = extractionBytes;
            bool warning = result.HasWarnings;
            LogLine("解压完成：" + archive + " -> " + target + "，文件数 " + files);
            if (!AppState.Headless && AppState.Settings.ShowResult)
            {
                string message = warning
                    ? "解压已完成，但 7-Zip 报告了一些警告。部分项目可能未完全处理，请查看详细信息。"
                    : "已成功解压 " + files + " 个文件" + (bytes > 0 ? "（" + Ui.FormatSize(bytes) + "）" : "") + "到目标文件夹。";
                ResultDialog.Show(null, warning ? "解压完成（有警告）" : "解压完成", message, target, warning,
                    warning ? result.AllText : null, "打开目标文件夹", delegate { Ui.OpenInExplorer(target); });
            }
            return result.ExitCode == 1 ? 1 : 0;
        }

        private static int ExtractFreshFolder(string archive, string target, string password)
        {
            ExtractRequest request = new ExtractRequest();
            request.ArchivePath = archive;
            request.TargetDirectory = target;
            request.Password = password;
            EngineResult result = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                request.Password = password;
                result = ProgressDialog.Execute(null, "正在解压", "目标：" + target,
                    delegate(IProgressReporter reporter) { return SevenZipEngine.Extract(request, reporter); });
                if (result.Success || result.Cancelled) break;
                if (!AppState.Headless && SevenZipEngine.LooksLikePasswordError(result))
                {
                    string p = PasswordDialog.Ask(null, Path.GetFileName(archive), true);
                    if (p == null) return 1223;
                    password = p;
                    continue;
                }
                break;
            }
            if (result == null) return 2;
            if (result.Cancelled) return 1223;
            if (!result.Success)
                return Fail("解压失败", SevenZipEngine.FriendlyError(result), result.AllText,
                    result.ExitCode > 0 ? result.ExitCode : 2);
            int files = Directory.Exists(target)
                ? Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length : 0;
            bool warning = result.HasWarnings;
            LogLine("解压完成：" + archive + " -> " + target + "，文件数 " + files);
            if (!AppState.Headless && AppState.Settings.ShowResult)
            {
                string message = warning
                    ? "解压已完成，但 7-Zip 报告了一些警告。部分项目可能未完全处理，请查看详细信息。"
                    : "已成功解压 " + files + " 个文件到目标文件夹。";
                ResultDialog.Show(null, warning ? "解压完成（有警告）" : "解压完成", message, target, warning,
                    warning ? result.AllText : null, "打开目标文件夹", delegate { Ui.OpenInExplorer(target); });
            }
            return result.ExitCode == 1 ? 1 : 0;
        }

        public static int Test(CliOptions o)
        {
            if (o.Positionals.Count < 1) return Fail("缺少压缩包", "请指定要测试的压缩包。", "", 2);
            string archive = Path.GetFullPath(o.Positionals[0]);
            if (!File.Exists(archive)) return Fail("找不到压缩包", "找不到这个压缩包：\n" + archive, archive, 2);
            string password = string.IsNullOrEmpty(o.Password) ? null : o.Password;
            int listingError;
            ArchiveListing listing = LoadListing(archive, ref password, out listingError);
            if (listing == null) return listingError;
            int pwdFailure;
            if (!EnsurePassword(listing, listing.Items, ref password, out pwdFailure)) return pwdFailure;

            EngineResult result = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                string pwd = password;
                result = ProgressDialog.Execute(null, "正在测试压缩包", "正在校验：" + Path.GetFileName(archive),
                    delegate(IProgressReporter reporter) { return SevenZipEngine.Test(archive, pwd, reporter); }, listing.TotalSize);
                if (result.Success || result.Cancelled) break;
                if (!AppState.Headless && SevenZipEngine.LooksLikePasswordError(result))
                {
                    string p = PasswordDialog.Ask(null, Path.GetFileName(archive), true);
                    if (p == null) return 1223;
                    password = p;
                    continue;
                }
                break;
            }
            if (result == null) return 2;
            if (result.Cancelled) return 1223;
            if (!result.Success)
                return Fail("测试失败", SevenZipEngine.FriendlyError(result), result.AllText,
                    result.ExitCode > 0 ? result.ExitCode : 2);
            LogLine("测试通过：" + archive);
            if (!AppState.Headless && AppState.Settings.ShowResult)
            {
                bool warning = result.HasWarnings;
                ResultDialog.Show(null, warning ? "测试完成（有警告）" : "测试完成",
                    warning ? "7-Zip 完成校验，但报告了一些警告。请查看详细信息。" : "压缩包完整无损，未发现错误。",
                    archive, warning, warning ? result.AllText : null, "", null);
            }
            return result.ExitCode == 1 ? 1 : 0;
        }

        private static List<KeyValuePair<string, string>> ArchiveInfoRows(ArchiveListing l)
        {
            List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
            long total = l.TotalSize;
            double ratio = total > 0 && l.PhysicalSize > 0 ? (1.0 - (double)l.PhysicalSize / total) * 100.0 : -1;
            rows.Add(new KeyValuePair<string, string>("压缩包", Path.GetFileName(l.ArchivePath)));
            rows.Add(new KeyValuePair<string, string>("完整路径", l.ArchivePath));
            rows.Add(new KeyValuePair<string, string>("格式", l.ArchiveType.Length > 0 ? l.ArchiveType.ToUpperInvariant() : "未知"));
            rows.Add(new KeyValuePair<string, string>("物理大小", Ui.FormatSize(l.PhysicalSize)));
            rows.Add(new KeyValuePair<string, string>("未压缩大小", Ui.FormatSize(total)));
            rows.Add(new KeyValuePair<string, string>("项目数量", l.FileCount + " 个文件，" + l.FolderCount + " 个文件夹"));
            rows.Add(new KeyValuePair<string, string>("总体压缩率", ratio >= 0 ? ratio.ToString("0.0") + "%" : "—"));
            rows.Add(new KeyValuePair<string, string>("固实压缩", l.GetHeader("Solid", "") == "+" ? "是" : l.GetHeader("Solid", "") == "-" ? "否" : "—"));
            rows.Add(new KeyValuePair<string, string>("压缩方法", l.GetHeader("Method", "—")));
            rows.Add(new KeyValuePair<string, string>("加密项目", l.AnyEncrypted ? l.Items.Count(delegate(ArchiveItem i) { return i.Encrypted; }) + " 个" : "无"));
            rows.Add(new KeyValuePair<string, string>("数据块 / 分卷", l.GetHeader("Blocks", "—")));
            string comment = l.GetHeader("Comment", "");
            if (!string.IsNullOrEmpty(comment)) rows.Add(new KeyValuePair<string, string>("注释", comment));
            return rows;
        }

        public static int Info(CliOptions o)
        {
            if (o.Positionals.Count < 1) return Fail("缺少压缩包", "请指定要查看的压缩包。", "", 2);
            string archive = Path.GetFullPath(o.Positionals[0]);
            if (!File.Exists(archive)) return Fail("找不到压缩包", "找不到这个压缩包：\n" + archive, archive, 2);
            string password = string.IsNullOrEmpty(o.Password) ? null : o.Password;
            int err;
            ArchiveListing listing = LoadListing(archive, ref password, out err);
            if (listing == null) return err;
            if (!AppState.Headless)
                InfoDialog.Show(null, "压缩包信息", "由 7-Zip 读取的压缩包元数据", ArchiveInfoRows(listing));
            return 0;
        }

        private static string BuildSummary(string archive, EngineResult result)
        {
            long size = 0;
            try { FileInfo fi = new FileInfo(archive); if (fi.Exists) size = fi.Length; }
            catch (Exception) { }
            string message = "已创建压缩包" + (size > 0 ? "（" + Ui.FormatSize(size) + "）。" : "。");
            if (result.HasWarnings)
                message = "压缩包已经创建，但 7-Zip 报告了一些警告。部分文件可能没有完整处理，请查看详细信息。";
            return message;
        }

        private static void ShowPackSuccess(string archive, EngineResult result)
        {
            if (AppState.Headless || !AppState.Settings.ShowResult) return;
            if (!File.Exists(archive) && File.Exists(archive + ".001"))
                archive = archive + ".001";
            bool warning = result.HasWarnings;
            ResultDialog.Show(null, warning ? "压缩完成（有警告）" : "压缩完成",
                BuildSummary(archive, result), archive, warning, warning ? result.AllText : null,
                "在 ZipMate 中查看", delegate { StartZipMate("--open", archive); });
        }

        private static EngineResult RunPack(CliOptions o, PackRequest request, out int failureCode)
        {
            failureCode = 0;
            EngineResult result = ProgressDialog.Execute(null, "正在创建压缩包", "目标：" + request.ArchivePath,
                delegate(IProgressReporter reporter) { return SevenZipEngine.Pack(request, reporter); });
            if (result.Cancelled) { failureCode = 1223; return result; }
            if (!result.Success)
            {
                failureCode = Fail("压缩失败", SevenZipEngine.FriendlyError(result), result.AllText,
                    result.ExitCode > 0 ? result.ExitCode : 2);
                return result;
            }
            LogLine("压缩完成：" + request.ArchivePath);
            ShowPackSuccess(request.ArchivePath, result);
            return result;
        }

        private static bool ValidatePackOptions(CliOptions o, string format, out string volumeSwitch, out int failureCode)
        {
            failureCode = 0;
            volumeSwitch = null;
            if (!string.IsNullOrEmpty(o.Password) && format == "tar")
            {
                failureCode = Fail("TAR 不支持加密", "TAR 仅用于打包，不支持密码。请选择 7z 或 ZIP。", "", 2);
                return false;
            }
            if (o.EncryptNames && format != "7z")
            {
                failureCode = Fail("不支持加密文件名", "只有 7z 格式支持加密文件名。", "", 2);
                return false;
            }
            if (!string.IsNullOrEmpty(o.Volume))
            {
                if (format != "7z")
                {
                    failureCode = Fail("不支持分卷", "当前仅 7z 格式支持创建分卷。", "", 2);
                    return false;
                }
                volumeSwitch = PathUtil.MakeVolumeSwitch(o.Volume);
                if (volumeSwitch == null)
                {
                    failureCode = Fail("分卷大小格式不正确", "请使用例如 64m、700m、1g 这样的写法。", o.Volume, 2);
                    return false;
                }
            }
            return true;
        }

        public static int Pack(CliOptions o)
        {
            if (o.Positionals.Count < 2)
                return Fail("缺少参数", "用法：ZipMate.exe --pack <输出压缩包> <输入文件或文件夹> [...]", "", 2);
            string archive;
            try { archive = Path.GetFullPath(o.Positionals[0]); }
            catch (Exception ex) { return Fail("输出路径无效", ex.Message, o.Positionals[0], 2); }
            string format = FileTypes.FormatFromExtension(archive);
            if (format.Length == 0)
                return Fail("无法识别格式", "输出压缩包的扩展名必须是 .7z、.zip 或 .tar。", archive, 2);
            string volumeSwitch;
            int failureCode;
            if (!ValidatePackOptions(o, format, out volumeSwitch, out failureCode)) return failureCode;
            PackRequest request = new PackRequest();
            request.ArchivePath = archive;
            request.Format = format;
            request.Level = o.Level.HasValue ? AppSettings.ClampLevel(o.Level.Value) : AppState.Settings.DefaultLevel;
            request.Password = string.IsNullOrEmpty(o.Password) ? null : o.Password;
            request.EncryptNames = o.EncryptNames;
            request.Solid = o.Solid;
            request.VolumeSize = volumeSwitch;
            request.Sources = o.Positionals.Skip(1).ToArray();
            EngineResult result = RunPack(o, request, out failureCode);
            if (!result.Success) return failureCode;
            return result.ExitCode == 1 ? 1 : 0;
        }

        public static int QuickPack(CliOptions o, string format)
        {
            if (o.Positionals.Count < 1) return Fail("缺少要压缩的项目", "请指定要压缩的文件或文件夹。", "", 2);
            string input = Path.GetFullPath(o.Positionals[0]);
            if (!File.Exists(input) && !Directory.Exists(input))
                return Fail("找不到要压缩的项目", "找不到这个文件或文件夹：\n" + input, input, 2);
            string volumeSwitch;
            int failureCode;
            if (!ValidatePackOptions(o, format, out volumeSwitch, out failureCode)) return failureCode;
            string trimmed = input.TrimEnd('\\');
            string parent = Path.GetDirectoryName(trimmed);
            string baseName = FileTypes.GetArchiveBaseName(trimmed);
            string archive = Path.Combine(parent, baseName + FileTypes.ExtensionForFormat(format));
            if (string.Equals(archive, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                baseName += "（重新打包）";
                archive = Path.Combine(parent, baseName + FileTypes.ExtensionForFormat(format));
            }
            if (Directory.Exists(archive))
                return Fail("无法创建压缩包", "同名文件夹已经存在，不能在这里创建压缩包。", archive, 2);
            if (File.Exists(archive))
            {
                if (!AppState.Headless && !ConfirmDialog.Ask(null, "压缩包已存在",
                    "同名压缩包已经存在。\n\n继续会向其中添加或更新本次选择的内容，而不是清空旧压缩包。",
                    "添加/更新", "取消", false)) return 1223;
            }
            PackRequest request = new PackRequest();
            request.ArchivePath = archive;
            request.Format = format;
            request.Level = o.Level.HasValue ? AppSettings.ClampLevel(o.Level.Value) : AppState.Settings.DefaultLevel;
            request.Password = string.IsNullOrEmpty(o.Password) ? null : o.Password;
            request.EncryptNames = o.EncryptNames && format == "7z";
            request.Solid = o.Solid;
            request.VolumeSize = volumeSwitch;
            request.Sources = new string[] { input };
            EngineResult result = RunPack(o, request, out failureCode);
            if (!result.Success) return failureCode;
            return result.ExitCode == 1 ? 1 : 0;
        }

        public static int AddDialog(CliOptions o)
        {
            if (AppState.Headless) return Fail("需要图形界面", "--add-dialog 不能在静默模式下使用。", "", 2);
            if (o.Positionals.Count < 1) return Fail("缺少要压缩的项目", "没有选择要压缩的文件或文件夹。", "", 2);
            try
            {
                using (AddArchiveDialog dlg = new AddArchiveDialog(o.Positionals.ToArray()))
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                        ShowPackSuccess(dlg.CreatedArchivePath, dlg.CreatedResult);
                }
                return 0;
            }
            catch (Exception ex)
            {
                return Fail("无法创建压缩包", ex.Message, ex.ToString(), 2);
            }
        }

        private static void StartZipMate(params string[] args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.Arguments = string.Join(" ", args.Select(SevenZipEngine.QuoteArg).ToArray());
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                AppPaths.LogException("启动 ZipMate", ex);
            }
        }
    }
}
