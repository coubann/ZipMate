using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace ZipMate
{
    public class AssociationResult
    {
        public bool Success;
        public string Message = "";
        public string Detail = "";
    }

    /// <summary>
    /// Registers a per-user ProgID for archive files and adds ZipMate to each archive
    /// type's OpenWithProgids list. When Windows has no UserChoice for an extension,
    /// the per-user default is set so double-click opens ZipMate. Existing UserChoice
    /// entries are deliberately left untouched; Windows protects those for the user.
    /// </summary>
    public static class FileAssociations
    {
        public const string ProgId = "ZipMate.Archive";
        public const string ApplicationsKey = @"Software\Classes\Applications\ZipMate.exe";
        public const string BackupRoot = @"Software\ZipMate\AssocBackup";

        // Kept in sync with the context-menu extension list in ShellIntegration.
        public static readonly string[] Extensions =
        {
            ".7z", ".zip", ".zipx", ".rar", ".r00", ".tar", ".gz", ".tgz", ".bz2", ".tbz2",
            ".tbz", ".xz", ".txz", ".lzma", ".cab", ".iso", ".udf", ".wim", ".swm", ".esd",
            ".arj", ".lzh", ".lha", ".z", ".taz", ".cpio", ".rpm", ".deb", ".001", ".dmg",
            ".vhd", ".vhdx", ".vdi", ".qcow", ".qcow2", ".chm", ".img", ".apfs", ".squashfs"
        };

        private static string Q(string text) { return "\"" + text + "\""; }

        public static AssociationResult Register(string exe)
        {
            AssociationResult result = new AssociationResult();
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                    throw new FileNotFoundException("无法定位 ZipMate.exe。");
                exe = Path.GetFullPath(exe);
                string icon = Q(exe) + ",0";
                string command = Q(exe) + " --open \"%1\"";

                using (RegistryKey prog = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
                {
                    prog.SetValue("", "ZipMate 压缩包", RegistryValueKind.String);
                    prog.SetValue("FriendlyTypeName", "ZipMate 压缩包", RegistryValueKind.String);
                    prog.SetValue("AlwaysShowExt", "", RegistryValueKind.String);
                    using (RegistryKey iconKey = prog.CreateSubKey("DefaultIcon"))
                        iconKey.SetValue("", icon, RegistryValueKind.String);
                    using (RegistryKey cmd = prog.CreateSubKey(@"shell\open\command"))
                        cmd.SetValue("", command, RegistryValueKind.String);
                }
                using (RegistryKey app = Registry.CurrentUser.CreateSubKey(ApplicationsKey))
                {
                    app.SetValue("FriendlyAppName", "ZipMate 压缩管家", RegistryValueKind.String);
                    using (RegistryKey cmd = app.CreateSubKey(@"shell\open\command"))
                        cmd.SetValue("", command, RegistryValueKind.String);
                }

                int openWith = 0;
                int associated = 0;
                foreach (string ext in Extensions)
                {
                    string extKeyPath = @"Software\Classes\" + ext;
                    using (RegistryKey extKey = Registry.CurrentUser.CreateSubKey(extKeyPath))
                    {
                        using (RegistryKey owp = extKey.CreateSubKey("OpenWithProgids"))
                        {
                            owp.SetValue(ProgId, "", RegistryValueKind.String);
                            openWith++;
                        }
                        BackUpDefaultIfNeeded(ext, extKey);

                        object current = extKey.GetValue("", null);
                        string currentText = current as string;
                        if (current == null || string.Equals(currentText, ProgId, StringComparison.Ordinal))
                        {
                            extKey.SetValue("", ProgId, RegistryValueKind.String);
                            associated++;
                        }
                    }
                    // OpenWithProgids for compound/tar aliases is harmless and makes
                    // "Open with" discover ZipMate for these extensions as well.
                }
                using (RegistryKey appPaths = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\ZipMate.exe\SupportedTypes"))
                {
                    foreach (string ext in Extensions)
                        appPaths.SetValue(ext, "", RegistryValueKind.String);
                }

                Native.NotifyAssociationsChanged();
                result.Success = true;
                result.Message = "已为 " + openWith + " 种压缩包扩展名添加 ZipMate 打开方式，并为 "
                    + associated + " 种格式写入 ZipMate 关联。\r\n如果已在 Windows“默认应用”中手动指定了其他程序，系统会继续使用你的选择。";
                return result;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("注册压缩包关联", ex);
                result.Success = false;
                result.Message = "无法写入压缩包文件关联。";
                result.Detail = ex.ToString();
                if (ex is UnauthorizedAccessException || ex is SecurityException)
                    result.Message = "当前会话的权限不足，无法注册压缩包关联。请使用 ZipMate 安装版，或在普通桌面会话中运行安装脚本。";
                return result;
            }
        }

        private static void BackUpDefaultIfNeeded(string ext, RegistryKey extKey)
        {
            using (RegistryKey backups = Registry.CurrentUser.CreateSubKey(BackupRoot))
            using (RegistryKey existing = backups.OpenSubKey(ext))
            {
                if (existing != null) return;
                using (RegistryKey backup = backups.CreateSubKey(ext))
                {
                    object original = extKey.GetValue("", null);
                    string originalText = original as string;
                    backup.SetValue("HadDefault", original == null ? 0 : 1, RegistryValueKind.DWord);
                    backup.SetValue("Default", originalText ?? "", RegistryValueKind.String);
                }
            }
        }

        public static AssociationResult Unregister()
        {
            AssociationResult result = new AssociationResult();
            try
            {
                using (RegistryKey backups = Registry.CurrentUser.OpenSubKey(BackupRoot))
                {
                    if (backups != null)
                    {
                        foreach (string ext in backups.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey backup = backups.OpenSubKey(ext))
                                using (RegistryKey extKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext, true))
                                {
                                    if (extKey != null)
                                    {
                                        string current = extKey.GetValue("", null) as string;
                                        if (string.Equals(current, ProgId, StringComparison.Ordinal))
                                        {
                                            int had = backup == null ? 0 : Convert.ToInt32(backup.GetValue("HadDefault", 0));
                                            string oldDefault = backup == null ? "" : (backup.GetValue("Default") as string ?? "");
                                            if (had == 1) extKey.SetValue("", oldDefault, RegistryValueKind.String);
                                            else extKey.DeleteValue("", false);
                                        }
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                AppPaths.LogException("恢复压缩包关联 " + ext, ex);
                            }
                        }
                    }
                }
                foreach (string ext in Extensions)
                {
                    using (RegistryKey extKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext, true))
                    using (RegistryKey owp = extKey == null ? null : extKey.OpenSubKey("OpenWithProgids", true))
                    {
                        if (owp != null)
                        {
                            try { owp.DeleteValue(ProgId, false); }
                            catch (Exception) { }
                        }
                    }
                }
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ProgId, false);
                Registry.CurrentUser.DeleteSubKeyTree(ApplicationsKey, false);
                Registry.CurrentUser.DeleteSubKeyTree(BackupRoot, false);
                Native.NotifyAssociationsChanged();
                result.Success = true;
                result.Message = "ZipMate 的压缩包关联已移除；其他程序的关联没有被改动。";
                return result;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("卸载压缩包关联", ex);
                result.Success = false;
                result.Message = "无法清理压缩包关联。";
                result.Detail = ex.ToString();
                if (ex is UnauthorizedAccessException || ex is SecurityException)
                    result.Message = "当前会话的权限不足，无法清理压缩包关联。";
                return result;
            }
        }
    }
}
