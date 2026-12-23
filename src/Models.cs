using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZipMate
{
    /// <summary>One row in the file list, either from the file system or from an archive.</summary>
    public class ArchiveItem
    {
        public string Name = "";
        public string FullPath = "";
        public string ParentPath = "";
        public bool IsDirectory;
        public bool FromArchive;
        public long Size;
        public long PackedSize = -1;
        public DateTime Modified = DateTime.MinValue;
        public string Attributes = "";
        public string Crc = "";
        public bool Encrypted;
        public string Method = "";

        public string TypeLabel
        {
            get { return FileTypes.Describe(Name, IsDirectory); }
        }

        public double RatioPercent
        {
            get
            {
                if (IsDirectory || PackedSize < 0 || Size <= 0) return -1;
                return (1.0 - ((double)PackedSize / (double)Size)) * 100.0;
            }
        }

        public bool IsArchiveFile
        {
            get { return !IsDirectory && FileTypes.IsArchiveName(Name); }
        }
    }

    /// <summary>Parsed result of "7z l -slt".</summary>
    public class ArchiveListing
    {
        public string ArchivePath = "";
        public string Output = "";
        public string ErrorText = "";
        public int ExitCode = -1;
        public Dictionary<string, string> Header = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<ArchiveItem> Items = new List<ArchiveItem>();

        public bool Success
        {
            get { return ExitCode == 0 || ExitCode == 1; }
        }

        public string ArchiveType
        {
            get
            {
                string value;
                if (Header.TryGetValue("Type", out value)) return value;
                return "";
            }
        }

        public string GetHeader(string key, string fallback)
        {
            string value;
            if (Header.TryGetValue(key, out value) && !string.IsNullOrEmpty(value)) return value;
            return fallback;
        }

        public long PhysicalSize
        {
            get
            {
                long n;
                if (long.TryParse(GetHeader("Physical Size", ""), out n)) return n;
                return 0;
            }
        }

        public bool AnyEncrypted
        {
            get { return Items.Any(delegate(ArchiveItem i) { return i.Encrypted; }); }
        }

        public int FileCount
        {
            get { return Items.Count(delegate(ArchiveItem i) { return !i.IsDirectory; }); }
        }

        public int FolderCount
        {
            get { return Items.Count(delegate(ArchiveItem i) { return i.IsDirectory; }); }
        }

        public long TotalSize
        {
            get { return Items.Where(delegate(ArchiveItem i) { return !i.IsDirectory; }).Sum(delegate(ArchiveItem i) { return i.Size; }); }
        }

        public List<ArchiveItem> GetChildren(string parentPath)
        {
            string parent = PathUtil.NormalizeEntryPath(parentPath);
            return Items.Where(delegate(ArchiveItem i)
            {
                return string.Equals(i.ParentPath, parent, StringComparison.OrdinalIgnoreCase);
            }).ToList();
        }

        public ArchiveItem Find(string fullPath)
        {
            string p = PathUtil.NormalizeEntryPath(fullPath);
            return Items.FirstOrDefault(delegate(ArchiveItem i)
            {
                return string.Equals(i.FullPath, p, StringComparison.OrdinalIgnoreCase);
            });
        }

        public bool DirectoryExists(string path)
        {
            string p = PathUtil.NormalizeEntryPath(path);
            if (p.Length == 0) return true;
            ArchiveItem exact = Find(p);
            if (exact != null && exact.IsDirectory) return true;
            return Items.Any(delegate(ArchiveItem i)
            {
                return i.FullPath.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase);
            });
        }

        /// <summary>Returns every file/directory at or below the supplied roots.</summary>
        public List<ArchiveItem> GetSubtree(IEnumerable<string> roots)
        {
            List<string> clean = (roots ?? Enumerable.Empty<string>())
                .Select(PathUtil.NormalizeEntryPath)
                .Where(delegate(string s) { return s.Length > 0; })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (clean.Count == 0) return new List<ArchiveItem>(Items);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<ArchiveItem> result = new List<ArchiveItem>();
            foreach (ArchiveItem item in Items)
            {
                bool include = clean.Any(delegate(string root)
                {
                    return string.Equals(item.FullPath, root, StringComparison.OrdinalIgnoreCase)
                        || item.FullPath.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
                });
                if (include && seen.Add(item.FullPath)) result.Add(item);
            }
            return result;
        }

        public string AllText
        {
            get
            {
                if (string.IsNullOrEmpty(ErrorText)) return Output;
                return Output + "\n" + ErrorText;
            }
        }
    }

    /// <summary>A place shown in the main window: a disk folder or an archive subfolder.</summary>
    public class Location
    {
        public string FsPath;
        public string ArchiveFile;
        public string EntryPath = "";

        public bool IsArchive
        {
            get { return !string.IsNullOrEmpty(ArchiveFile); }
        }

        public static Location ForFolder(string path)
        {
            Location l = new Location();
            l.FsPath = Path.GetFullPath(path);
            return l;
        }

        public static Location ForArchive(string archiveFile, string entryPath)
        {
            Location l = new Location();
            l.ArchiveFile = Path.GetFullPath(archiveFile);
            l.EntryPath = PathUtil.NormalizeEntryPath(entryPath);
            return l;
        }

        public string DisplayPath
        {
            get
            {
                if (!IsArchive) return FsPath;
                if (EntryPath.Length == 0) return ArchiveFile;
                return ArchiveFile + "\\" + EntryPath;
            }
        }

        public Location GetParent()
        {
            if (IsArchive)
            {
                if (EntryPath.Length > 0)
                {
                    int slash = EntryPath.LastIndexOf('\\');
                    return ForArchive(ArchiveFile, slash < 0 ? "" : EntryPath.Substring(0, slash));
                }
                string parent = Path.GetDirectoryName(ArchiveFile);
                return string.IsNullOrEmpty(parent) ? null : ForFolder(parent);
            }
            DirectoryInfo info = new DirectoryInfo(FsPath);
            DirectoryInfo p = info.Parent;
            return p == null ? null : ForFolder(p.FullName);
        }

        public static Location ParseDisplayPath(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            text = Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
            try
            {
                if (Directory.Exists(text)) return ForFolder(text);
                if (File.Exists(text)) return ForArchive(text, "");

                // Find the first existing archive file that is followed by a subfolder.
                int pos = text.IndexOf('\\');
                while (pos > 0)
                {
                    string prefix = text.Substring(0, pos);
                    if (File.Exists(prefix) && FileTypes.IsArchiveName(prefix))
                    {
                        return ForArchive(prefix, text.Substring(pos + 1));
                    }
                    pos = text.IndexOf('\\', pos + 1);
                }
            }
            catch (ArgumentException)
            {
            }
            catch (NotSupportedException)
            {
            }
            catch (PathTooLongException)
            {
            }
            return null;
        }
    }

    public class PackRequest
    {
        public string ArchivePath = "";
        public string Format = "7z";
        public int Level = 5;
        public string Password;
        public bool EncryptNames;
        public bool Solid = true;
        public string VolumeSize;
        public string[] Sources = new string[0];
    }

    public class ExtractRequest
    {
        public string ArchivePath = "";
        public string TargetDirectory = "";
        public string Password;
        /// <summary>Archive-relative paths to extract. Null/empty means the whole archive.</summary>
        public string[] Entries;
    }

    public static class PathUtil
    {
        public static string NormalizeEntryPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string p = path.Replace('/', '\\').Trim();
            while (p.StartsWith("\\", StringComparison.Ordinal)) p = p.Substring(1);
            while (p.EndsWith("\\", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 1);
            if (p == ".") return "";
            return p;
        }

        public static string ParentOf(string normalizedPath)
        {
            int slash = normalizedPath.LastIndexOf('\\');
            return slash <= 0 ? "" : normalizedPath.Substring(0, slash);
        }

        public static string NameOf(string normalizedPath)
        {
            int slash = normalizedPath.LastIndexOf('\\');
            return slash < 0 ? normalizedPath : normalizedPath.Substring(slash + 1);
        }

        public static long ParseLong(string text, long fallback)
        {
            long n;
            if (!string.IsNullOrEmpty(text) && long.TryParse(text.Trim(), out n)) return n;
            return fallback;
        }

        public static string MakeRelative(string fromDirectory, string fullPath)
        {
            string from = Path.GetFullPath(fromDirectory).TrimEnd('\\');
            string to = Path.GetFullPath(fullPath);
            Uri fromUri = new Uri(from + "\\");
            Uri toUri = new Uri(to);
            string rel = Uri.UnescapeDataString(fromUri.MakeRelativeUri(toUri).ToString());
            return rel.Replace('/', '\\');
        }

        public static string MakeVolumeSwitch(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string t = text.Trim();
            if (t.Length == 0 || t == "不分卷" || t == "无") return null;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(
                t, @"^(\d+(?:\.\d+)?)\s*(KB|MB|GB|K|M|G)?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            double value;
            if (!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out value)) return null;
            string unit = m.Groups[2].Success ? m.Groups[2].Value.ToUpperInvariant() : "MB";
            if (unit == "K") unit = "KB";
            if (unit == "M") unit = "MB";
            if (unit == "G") unit = "GB";
            double mb = value * (unit == "KB" ? 1.0 / 1024.0 : unit == "GB" ? 1024.0 : 1.0);
            if (mb < 1.0 || mb > 1024.0 * 1024.0) return null;
            return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + unit.Substring(0, 1).ToLowerInvariant();
        }
    }

    public static class FileTypes
    {
        public static readonly HashSet<string> ArchiveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".7z", ".zip", ".zipx", ".rar", ".r00", ".tar", ".gz", ".tgz", ".bz2", ".tbz2",
            ".tbz", ".xz", ".txz", ".lzma", ".cab", ".iso", ".udf", ".wim", ".swm", ".esd",
            ".arj", ".lzh", ".lha", ".z", ".taz", ".cpio", ".rpm", ".deb", ".001", ".dmg",
            ".vhd", ".vhdx", ".vdi", ".qcow", ".qcow2", ".chm", ".img", ".apfs", ".squashfs"
        };

        private static readonly Dictionary<string, string> Descriptions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { ".txt", "文本文档" }, { ".md", "Markdown 文档" }, { ".log", "日志文件" },
                { ".ini", "配置文件" }, { ".cfg", "配置文件" }, { ".conf", "配置文件" },
                { ".rtf", "RTF 文档" }, { ".doc", "Word 文档" }, { ".docx", "Word 文档" },
                { ".odt", "OpenDocument 文档" }, { ".xls", "Excel 表格" }, { ".xlsx", "Excel 表格" },
                { ".ods", "OpenDocument 表格" }, { ".ppt", "PowerPoint 演示文稿" },
                { ".pptx", "PowerPoint 演示文稿" }, { ".odp", "OpenDocument 演示文稿" },
                { ".pdf", "PDF 文档" }, { ".jpg", "JPEG 图像" }, { ".jpeg", "JPEG 图像" },
                { ".png", "PNG 图像" }, { ".gif", "GIF 图像" }, { ".bmp", "BMP 图像" },
                { ".webp", "WebP 图像" }, { ".tif", "TIFF 图像" }, { ".tiff", "TIFF 图像" },
                { ".svg", "SVG 矢量图" }, { ".psd", "Photoshop 图像" }, { ".ico", "图标" },
                { ".mp3", "MP3 音频" }, { ".wav", "WAV 音频" }, { ".flac", "FLAC 无损音频" },
                { ".aac", "AAC 音频" }, { ".ogg", "OGG 音频" }, { ".m4a", "M4A 音频" },
                { ".mp4", "MP4 视频" }, { ".mkv", "MKV 视频" }, { ".avi", "AVI 视频" },
                { ".mov", "QuickTime 视频" }, { ".wmv", "WMV 视频" }, { ".flv", "FLV 视频" },
                { ".webm", "WebM 视频" }, { ".exe", "应用程序" }, { ".msi", "Windows 安装包" },
                { ".dll", "应用程序扩展" }, { ".sys", "系统文件" }, { ".com", "命令程序" },
                { ".bat", "Windows 批处理文件" }, { ".cmd", "Windows 命令脚本" },
                { ".ps1", "PowerShell 脚本" }, { ".lnk", "快捷方式" },
                { ".cs", "C# 源文件" }, { ".py", "Python 源文件" }, { ".js", "JavaScript 文件" },
                { ".ts", "TypeScript 文件" }, { ".json", "JSON 文件" }, { ".xml", "XML 文档" },
                { ".html", "HTML 文档" }, { ".htm", "HTML 文档" }, { ".css", "样式表" },
                { ".java", "Java 源文件" }, { ".c", "C 源文件" }, { ".cpp", "C++ 源文件" },
                { ".h", "C/C++ 头文件" }, { ".hpp", "C++ 头文件" }, { ".go", "Go 源文件" },
                { ".rs", "Rust 源文件" }, { ".php", "PHP 脚本" }, { ".sql", "SQL 脚本" },
                { ".sh", "Shell 脚本" }, { ".yml", "YAML 文件" }, { ".yaml", "YAML 文件" },
                { ".toml", "TOML 配置" }, { ".csv", "CSV 表格" }, { ".iso", "光盘映像" },
                { ".img", "磁盘映像" }, { ".vhd", "虚拟硬盘" }, { ".vhdx", "虚拟硬盘" },
                { ".apk", "Android 应用包" }, { ".jar", "Java 归档" }, { ".epub", "EPUB 电子书" },
                { ".ttf", "TrueType 字体" }, { ".otf", "OpenType 字体" },
                { ".zip", "ZIP 压缩包" }, { ".7z", "7z 压缩包" }, { ".rar", "RAR 压缩包" },
                { ".tar", "TAR 归档" }, { ".gz", "GZip 压缩文件" }, { ".xz", "XZ 压缩文件" },
                { ".bz2", "BZip2 压缩文件" }, { ".cab", "CAB 压缩包" }, { ".wim", "WIM 映像" }
            };

        public static bool IsArchiveName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string ext;
            try { ext = Path.GetExtension(name); }
            catch (ArgumentException) { return false; }
            return ArchiveExtensions.Contains(ext);
        }

        public static bool IsExecutableName(string name)
        {
            string ext = "";
            try { ext = Path.GetExtension(name); } catch (ArgumentException) { }
            switch (ext.ToLowerInvariant())
            {
                case ".exe": case ".msi": case ".bat": case ".cmd": case ".com":
                case ".scr": case ".ps1": case ".vbs": case ".vbe": case ".js":
                case ".jse": case ".wsf": case ".wsh": case ".lnk": case ".reg":
                    return true;
            }
            return false;
        }

        public static string Describe(string name, bool isDirectory)
        {
            if (isDirectory) return "文件夹";
            string ext = "";
            try { ext = Path.GetExtension(name); } catch (ArgumentException) { }
            string desc;
            if (!string.IsNullOrEmpty(ext) && Descriptions.TryGetValue(ext, out desc)) return desc;
            if (IsArchiveName(name)) return "压缩包";
            if (!string.IsNullOrEmpty(ext)) return ext.TrimStart('.').ToUpperInvariant() + " 文件";
            return "文件";
        }

        public static string IconKey(string name, bool isDirectory)
        {
            if (isDirectory) return "folder";
            if (IsArchiveName(name)) return "archive";
            string ext = "";
            try { ext = Path.GetExtension(name); } catch (ArgumentException) { }
            ext = ext.ToLowerInvariant();
            switch (ext)
            {
                case ".txt": case ".md": case ".log": case ".ini": case ".cfg": case ".conf":
                    return "file_text";
                case ".jpg": case ".jpeg": case ".png": case ".gif": case ".bmp":
                case ".webp": case ".tif": case ".tiff": case ".svg": case ".psd": case ".ico":
                case ".heic":
                    return "file_image";
                case ".mp3": case ".wav": case ".flac": case ".aac": case ".ogg":
                case ".m4a": case ".wma": case ".ape":
                    return "file_audio";
                case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv":
                case ".flv": case ".webm": case ".m4v": case ".mpg": case ".mpeg":
                    return "file_video";
                case ".pdf":
                    return "file_pdf";
                case ".doc": case ".docx": case ".odt": case ".rtf": case ".ppt":
                case ".pptx": case ".odp":
                    return "file_doc";
                case ".xls": case ".xlsx": case ".ods": case ".csv":
                    return "file_sheet";
                case ".cs": case ".js": case ".ts": case ".tsx": case ".jsx": case ".json":
                case ".xml": case ".html": case ".htm": case ".css": case ".py": case ".java":
                case ".c": case ".cpp": case ".h": case ".hpp": case ".go": case ".rs":
                case ".php": case ".sh": case ".bat": case ".cmd": case ".ps1": case ".sql":
                case ".yml": case ".yaml": case ".toml":
                    return "file_code";
                case ".exe": case ".msi": case ".dll": case ".sys": case ".com":
                case ".scr": case ".msix": case ".appx":
                    return "file_exe";
                default:
                    return "file_generic";
            }
        }

        public static string GetArchiveBaseName(string archivePath)
        {
            string name = Path.GetFileName(archivePath);
            if (string.IsNullOrEmpty(name)) return "压缩包";
            string lower = name.ToLowerInvariant();
            if (lower.EndsWith(".001", StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - 4);
                lower = name.ToLowerInvariant();
            }
            string[] compounds = { ".tar.gz", ".tar.bz2", ".tar.xz", ".tar.zst" };
            foreach (string c in compounds)
            {
                if (lower.EndsWith(c, StringComparison.Ordinal))
                    return name.Substring(0, name.Length - c.Length);
            }
            string without = Path.GetFileNameWithoutExtension(name);
            return string.IsNullOrEmpty(without) ? name : without;
        }

        public static string ExtensionForFormat(string format)
        {
            if (format == "zip") return ".zip";
            if (format == "tar") return ".tar";
            return ".7z";
        }

        public static string FormatFromExtension(string path)
        {
            string ext;
            try { ext = Path.GetExtension(path).ToLowerInvariant(); }
            catch (ArgumentException) { return ""; }
            if (ext == ".7z") return "7z";
            if (ext == ".zip") return "zip";
            if (ext == ".tar") return "tar";
            return "";
        }
    }
}
