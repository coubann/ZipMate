using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZipMate
{
    public class ShellInstallResult
    {
        public bool Success;
        public string Message = "";
        public string Detail = "";
    }

    public static class ShellIntegration
    {
        private const string Base = @"Software\Classes";
        private const string Marker = @"Software\ZipMate";

        private static readonly string[] ArchiveExtensions = FileAssociations.Extensions;

        private static readonly string[] ArchiveVerbKeys =
        {
            "ZipMate01Open", "ZipMate02ExtractHere", "ZipMate03ExtractFolder",
            "ZipMate04ExtractTo", "ZipMate05Test", "ZipMate06Info"
        };
        private static readonly string[] AddVerbKeys =
        {
            "ZipMate01AddDialog", "ZipMate02Add7z", "ZipMate03AddZip"
        };

        private static string CurrentExe
        {
            get { return Application.ExecutablePath; }
        }

        private static string Q(string text)
        {
            return "\"" + text + "\"";
        }

        public static bool IsInstalled()
        {
            try
            {
                using (RegistryKey marker = Registry.CurrentUser.OpenSubKey(Marker))
                {
                    if (marker == null) return false;
                    string exe = marker.GetValue("InstallExe") as string;
                    if (!string.Equals(exe, CurrentExe, StringComparison.OrdinalIgnoreCase)) return false;
                }
                using (RegistryKey check = Registry.CurrentUser.OpenSubKey(Base + @"\SystemFileAssociations\.7z\shell\ZipMate01Open\command"))
                    if (check == null) return false;
                using (RegistryKey check2 = Registry.CurrentUser.OpenSubKey(Base + @"\AllFilesystemObjects\shell\ZipMate01AddDialog\command"))
                    if (check2 == null) return false;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static ShellInstallResult Install()
        {
            return InstallForExe(CurrentExe);
        }

        /// <summary>Registers the context-menu handlers for a specific ZipMate.exe path.</summary>
        public static ShellInstallResult InstallForExe(string exe)
        {
            ShellInstallResult result = new ShellInstallResult();
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                    throw new FileNotFoundException("无法定位 ZipMate.exe。");
                exe = Path.GetFullPath(exe);
                string exeQuoted = Q(exe);
                string icon = exeQuoted + ",0";

                foreach (string ext in ArchiveExtensions)
                {
                    string shellBase = Base + @"\SystemFileAssociations\" + ext + @"\shell\";
                    AddArchiveVerb(shellBase + "ZipMate01Open", "用 ZipMate 打开(&O)", icon, exeQuoted + " --open \"%1\"");
                    AddArchiveVerb(shellBase + "ZipMate02ExtractHere", "解压到当前文件夹(&H)", icon, exeQuoted + " --extract-here \"%1\"");
                    AddArchiveVerb(shellBase + "ZipMate03ExtractFolder", "解压到同名文件夹(&E)", icon, exeQuoted + " --extract-folder \"%1\"");
                    AddArchiveVerb(shellBase + "ZipMate04ExtractTo", "解压到指定文件夹(&X)…", icon, exeQuoted + " --extract-to \"%1\"");
                    AddArchiveVerb(shellBase + "ZipMate05Test", "测试压缩包(&T)", icon, exeQuoted + " --test \"%1\"");
                    AddArchiveVerb(shellBase + "ZipMate06Info", "压缩包信息(&I)", icon, exeQuoted + " --info \"%1\"");
                }

                AddFileMenus(Base + @"\AllFilesystemObjects\shell\", exeQuoted, icon);

                AssociationResult association = FileAssociations.Register(exe);
                if (!association.Success)
                {
                    result.Success = false;
                    result.Message = association.Message;
                    result.Detail = association.Detail;
                    return result;
                }

                using (RegistryKey marker = Registry.CurrentUser.CreateSubKey(Marker))
                {
                    marker.SetValue("InstallExe", exe, RegistryValueKind.String);
                    marker.SetValue("Version", AppInfo.Version, RegistryValueKind.String);
                    marker.SetValue("InstalledAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), RegistryValueKind.String);
                }
                Native.NotifyAssociationsChanged();
                result.Success = true;
                result.Message = "ZipMate 右键菜单和压缩包关联已启用。\r\n已为 " + ArchiveExtensions.Length
                    + " 种压缩包扩展名注册直接命令，并为文件和文件夹注册三个直接压缩命令。\r\n"
                    + association.Message + "\r\n\r\n仅对当前用户生效。";
                return result;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("安装右键菜单", ex);
                result.Success = false;
                if (ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
                    result.Message = "当前会话的权限不足，无法写入资源管理器菜单设置。\r\n请使用 ZipMate 安装版（ZipMate-Setup.exe）完成安装；如果你在受限的远程或沙箱会话中，请在普通桌面会话中运行安装程序。";
                else
                    result.Message = "无法写入当前用户的资源管理器菜单设置。";
                result.Detail = ex.ToString();
                return result;
            }
        }

        private static void AddArchiveVerb(string keyPath, string label, string icon, string command)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
            {
                key.SetValue("", label, RegistryValueKind.String);
                key.SetValue("MUIVerb", label, RegistryValueKind.String);
                key.SetValue("Icon", icon, RegistryValueKind.String);
                key.SetValue("Position", "Top", RegistryValueKind.String);
                key.SetValue("MultiSelectModel", "Single", RegistryValueKind.String);
            }
            using (RegistryKey cmd = Registry.CurrentUser.CreateSubKey(keyPath + @"\command"))
                cmd.SetValue("", command, RegistryValueKind.String);
        }

        private static void AddFileMenus(string shellPrefix, string exeQuoted, string icon)
        {
            AddArchiveVerb(shellPrefix + "ZipMate01AddDialog", "添加到压缩文件(&A)…", icon,
                exeQuoted + " --add-dialog \"%1\"");
            AddArchiveVerb(shellPrefix + "ZipMate02Add7z", "添加到同名 7z 压缩包", icon,
                exeQuoted + " --add-7z \"%1\"");
            AddArchiveVerb(shellPrefix + "ZipMate03AddZip", "添加到同名 ZIP 压缩包", icon,
                exeQuoted + " --add-zip \"%1\"");
        }

        public static ShellInstallResult Uninstall()
        {
            ShellInstallResult result = new ShellInstallResult();
            try
            {
                AssociationResult association = FileAssociations.Unregister();
                foreach (string ext in ArchiveExtensions)
                {
                    string shellBase = Base + @"\SystemFileAssociations\" + ext + @"\shell\";
                    foreach (string verb in ArchiveVerbKeys)
                        Registry.CurrentUser.DeleteSubKeyTree(shellBase + verb, false);
                }
                Registry.CurrentUser.DeleteSubKeyTree(Base + @"\*\shell\ZipMateTools", false);
                Registry.CurrentUser.DeleteSubKeyTree(Base + @"\Directory\shell\ZipMateTools", false);
                foreach (string verb in AddVerbKeys)
                {
                    Registry.CurrentUser.DeleteSubKeyTree(Base + @"\*\shell\" + verb, false);
                    Registry.CurrentUser.DeleteSubKeyTree(Base + @"\Directory\shell\" + verb, false);
                    Registry.CurrentUser.DeleteSubKeyTree(Base + @"\AllFilesystemObjects\shell\" + verb, false);
                }
                Registry.CurrentUser.DeleteSubKeyTree(Marker, false);
                Native.NotifyAssociationsChanged();
                result.Success = association.Success;
                result.Message = association.Success
                    ? "ZipMate 右键菜单和压缩包关联已卸载。\r\n程序、压缩包和个人文件均未受影响。"
                    : association.Message;
                if (!association.Success) result.Detail = association.Detail;
                return result;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("卸载右键菜单", ex);
                result.Success = false;
                result.Message = "卸载时遇到问题，部分菜单项可能仍然存在。";
                result.Detail = ex.ToString();
                return result;
            }
        }
    }
}
