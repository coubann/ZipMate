using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ZipMate
{
    public static class AppInfo
    {
        public const string Name = "ZipMate";
        public const string DisplayName = "ZipMate 压缩管家";
        public const string Version = "1.1.1";
        public const string EngineVersion = "26.06";
        public const string Website = "https://www.7-zip.org/";
    }

    public static class AppPaths
    {
        public static string ExeDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); }
        }

        public static string ExePath
        {
            get { return Path.Combine(ExeDir, "ZipMate.exe"); }
        }

        public static string SevenZipExe
        {
            get { return Path.Combine(ExeDir, "engine", "7z.exe"); }
        }

        public static string SevenZipDll
        {
            get { return Path.Combine(ExeDir, "engine", "7z.dll"); }
        }

        public static string LicenseFile
        {
            get { return Path.Combine(ExeDir, "LICENSES", "7-Zip-License.txt"); }
        }

        public static string ReadmeFile
        {
            get { return Path.Combine(ExeDir, "使用说明.txt"); }
        }

        public static bool IsPortable
        {
            get { return File.Exists(Path.Combine(ExeDir, "portable.ini")); }
        }

        public static string DataDir
        {
            get
            {
                if (IsPortable) return Path.Combine(ExeDir, "data");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZipMate");
            }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDir, "settings.ini"); }
        }

        public static string LogFile
        {
            get { return Path.Combine(DataDir, "zipmate.log"); }
        }

        public static void EnsureDataDir()
        {
            try { Directory.CreateDirectory(DataDir); }
            catch (Exception) { }
        }

        public static void LogLine(string message)
        {
            try
            {
                EnsureDataDir();
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine;
                File.AppendAllText(LogFile, line, Encoding.UTF8);
            }
            catch (Exception)
            {
            }
        }

        public static void LogException(string context, Exception ex)
        {
            LogLine("[" + context + "] " + ex);
        }
    }

    public static class AppState
    {
        private static bool _forcedHeadless;

        public static bool Headless
        {
            get { return _forcedHeadless || Environment.GetEnvironmentVariable("ZIPMATE_HEADLESS") == "1"; }
            set { _forcedHeadless = value; }
        }

        public static AppSettings Settings;
    }

    public class AppSettings
    {
        public string DefaultFormat = "7z";
        public int DefaultLevel = 5;
        public bool ShowResult = true;
        public bool ConfirmDelete = true;
        public bool CleanTempOnExit = true;
        public List<string> Recent = new List<string>();
        public List<string> Favorites = new List<string>();

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(AppPaths.SettingsFile)) return s;
                string section = "";
                foreach (string raw in File.ReadAllLines(AppPaths.SettingsFile, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(";")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2).ToLowerInvariant();
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();
                    if (section == "recent")
                    {
                        if (value.Length > 0) s.Recent.Add(value);
                        continue;
                    }
                    if (section == "favorites")
                    {
                        if (value.Length > 0) s.Favorites.Add(value);
                        continue;
                    }
                    if (key == "default_format" && (value == "7z" || value == "zip" || value == "tar"))
                        s.DefaultFormat = value;
                    else if (key == "default_level") s.DefaultLevel = ClampLevel(ParseInt(value, 5));
                    else if (key == "show_result") s.ShowResult = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                    else if (key == "confirm_delete") s.ConfirmDelete = value != "0" && !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    else if (key == "clean_temp") s.CleanTempOnExit = value != "0" && !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                AppPaths.LogException("读取设置", ex);
            }
            s.Recent = s.Recent.Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
            s.Favorites = s.Favorites.Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToList();
            return s;
        }

        public void Save()
        {
            try
            {
                AppPaths.EnsureDataDir();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("; ZipMate settings");
                sb.AppendLine("default_format=" + DefaultFormat);
                sb.AppendLine("default_level=" + DefaultLevel);
                sb.AppendLine("show_result=" + (ShowResult ? "1" : "0"));
                sb.AppendLine("confirm_delete=" + (ConfirmDelete ? "1" : "0"));
                sb.AppendLine("clean_temp=" + (CleanTempOnExit ? "1" : "0"));
                sb.AppendLine();
                sb.AppendLine("[recent]");
                foreach (string p in Recent) sb.AppendLine(p);
                sb.AppendLine();
                sb.AppendLine("[favorites]");
                foreach (string p in Favorites) sb.AppendLine(p);
                File.WriteAllText(AppPaths.SettingsFile, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                AppPaths.LogException("保存设置", ex);
            }
        }

        public void AddRecent(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            Recent.RemoveAll(delegate(string s) { return string.Equals(s, path, StringComparison.OrdinalIgnoreCase); });
            Recent.Insert(0, path);
            while (Recent.Count > 12) Recent.RemoveAt(Recent.Count - 1);
        }

        public static int ClampLevel(int level)
        {
            if (level <= 0) return 0;
            if (level <= 2) return 1;
            if (level <= 4) return 3;
            if (level <= 6) return 5;
            if (level <= 8) return 7;
            return 9;
        }

        private static int ParseInt(string s, int fallback)
        {
            int n;
            return int.TryParse(s, out n) ? n : fallback;
        }
    }

    public static class TempFiles
    {
        public static string ViewRoot
        {
            get { return Path.Combine(Path.GetTempPath(), "ZipMate", "view"); }
        }

        public static string NewViewDirectory()
        {
            string dir = Path.Combine(ViewRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void CleanupViewRoot()
        {
            try
            {
                if (!Directory.Exists(ViewRoot)) return;
                foreach (string dir in Directory.GetDirectories(ViewRoot))
                {
                    try { Directory.Delete(dir, true); }
                    catch (Exception) { }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
