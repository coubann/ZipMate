using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ZipMate
{
    public delegate EngineResult EngineJob(IProgressReporter reporter);

    public interface IProgressReporter
    {
        bool CancelRequested { get; }
        void AttachProcess(Process process);
        void Report(int percent, string item, string message);
    }

    public class EngineResult
    {
        public int ExitCode = -1;
        public bool Cancelled;
        public string Output = "";
        public string ErrorText = "";
        public string ErrorMessage = "";

        public bool Success
        {
            get { return !Cancelled && ExitCode >= 0 && ExitCode <= 1 && string.IsNullOrEmpty(ErrorMessage); }
        }

        public bool HasWarnings
        {
            get { return Success && ExitCode == 1; }
        }

        public string AllText
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                if (!string.IsNullOrEmpty(Output)) sb.Append(Output);
                if (!string.IsNullOrEmpty(ErrorText))
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append(ErrorText);
                }
                if (!string.IsNullOrEmpty(ErrorMessage))
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append(ErrorMessage);
                }
                return sb.ToString();
            }
        }
    }

    public class NullProgressReporter : IProgressReporter
    {
        public bool CancelRequested
        {
            get { return false; }
        }

        public void AttachProcess(Process process) { }
        public void Report(int percent, string item, string message) { }
    }

    public static class SevenZipEngine
    {
        private static readonly Regex PercentRegex = new Regex(@"(\d{1,3})\s*%", RegexOptions.Compiled);

        public static string QuoteArg(string arg)
        {
            if (arg == null) arg = "";
            if (arg.Length == 0) return "\"\"";
            if (arg.IndexOfAny(new char[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                    backslashes = 0;
                }
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static void EnsureEngine()
        {
            if (!File.Exists(AppPaths.SevenZipExe) || !File.Exists(AppPaths.SevenZipDll))
            {
                throw new FileNotFoundException(
                    "未找到 7-Zip 引擎。请确认 engine\\7z.exe 与 engine\\7z.dll 位于 ZipMate.exe 的同级目录中。");
            }
        }

        private static ProcessStartInfo MakeStartInfo(IEnumerable<string> args, string workingDirectory)
        {
            EnsureEngine();
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = AppPaths.SevenZipExe;
            psi.Arguments = string.Join(" ", args.Select(QuoteArg).ToArray());
            psi.WorkingDirectory = string.IsNullOrEmpty(workingDirectory) ? AppPaths.ExeDir : workingDirectory;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardInput = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            return psi;
        }

        public static EngineResult RunSimple(IEnumerable<string> args, string workingDirectory)
        {
            EngineResult result = new EngineResult();
            Process p = null;
            try
            {
                ProcessStartInfo psi = MakeStartInfo(args, workingDirectory);
                p = new Process();
                p.StartInfo = psi;
                p.Start();
                try { p.StandardInput.Close(); } catch (Exception) { }
                Task<string> errTask = p.StandardError.ReadToEndAsync();
                result.Output = p.StandardOutput.ReadToEnd();
                result.ErrorText = errTask.GetAwaiter().GetResult();
                p.WaitForExit();
                result.ExitCode = p.ExitCode;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
                result.ExitCode = -1;
            }
            finally
            {
                if (p != null) p.Dispose();
            }
            return result;
        }

        public static EngineResult RunWithProgress(IList<string> args, string workingDirectory, IProgressReporter reporter)
        {
            EngineResult result = new EngineResult();
            Process p = null;
            try
            {
                ProcessStartInfo psi = MakeStartInfo(args, workingDirectory);
                p = new Process();
                p.StartInfo = psi;
                p.Start();
                if (reporter != null) reporter.AttachProcess(p);
                try { p.PriorityClass = ProcessPriorityClass.AboveNormal; }
                catch (Exception) { }
                try { p.StandardInput.Close(); } catch (Exception) { }

                StringBuilder outBuffer = new StringBuilder();
                StringBuilder errBuffer = new StringBuilder();
                Thread errThread = new Thread(delegate()
                {
                    try { errBuffer.Append(p.StandardError.ReadToEnd()); }
                    catch (Exception) { }
                });
                errThread.IsBackground = true;
                errThread.Start();

                StreamReader stdout = p.StandardOutput;
                char[] buffer = new char[2048];
                string pending = "";
                string currentItem = "";
                int lastPercent = 0;
                bool killedForCancel = false;

                while (true)
                {
                    int n = stdout.Read(buffer, 0, buffer.Length);
                    if (n <= 0) break;
                    outBuffer.Append(buffer, 0, n);
                    pending += new string(buffer, 0, n);
                    pending = ConsumeLines(pending, reporter, ref currentItem, ref lastPercent);
                    if (reporter != null && reporter.CancelRequested && !killedForCancel)
                    {
                        killedForCancel = true;
                        KillQuietly(p);
                    }
                }
                if (pending.Length > 0)
                {
                    HandleProgressLine(pending, reporter, ref currentItem, ref lastPercent);
                }
                p.WaitForExit();
                errThread.Join(3000);
                result.Output = outBuffer.ToString();
                result.ErrorText = errBuffer.ToString();
                result.ExitCode = p.ExitCode;
                if (reporter != null && reporter.CancelRequested)
                {
                    result.Cancelled = true;
                    result.ExitCode = 1223;
                }
                else if (reporter != null && result.ExitCode >= 0 && result.ExitCode <= 1)
                {
                    reporter.Report(100, currentItem, "完成");
                }
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
                if (p != null) KillQuietly(p);
                result.ExitCode = -1;
            }
            finally
            {
                if (p != null) p.Dispose();
            }
            return result;
        }

        private static string ConsumeLines(string pending, IProgressReporter reporter, ref string currentItem, ref int lastPercent)
        {
            int start = 0;
            for (int i = 0; i < pending.Length; i++)
            {
                if (pending[i] != '\r' && pending[i] != '\n') continue;
                string line = pending.Substring(start, i - start);
                HandleProgressLine(line, reporter, ref currentItem, ref lastPercent);
                start = i + 1;
            }
            return start == 0 ? pending : pending.Substring(start);
        }

        private static void HandleProgressLine(string rawLine, IProgressReporter reporter, ref string currentItem, ref int lastPercent)
        {
            if (string.IsNullOrEmpty(rawLine)) return;
            string line = rawLine.Replace("\b", "").Trim();
            if (line.Length == 0) return;

            Match m = PercentRegex.Match(line);
            if (m.Success)
            {
                int value;
                if (int.TryParse(m.Groups[1].Value, out value))
                {
                    if (value < 0) value = 0;
                    if (value > 100) value = 100;
                    lastPercent = value;
                    if (reporter != null) reporter.Report(value, currentItem, null);
                }
                return;
            }

            if (line.StartsWith("+ ", StringComparison.Ordinal) || line.StartsWith("- ", StringComparison.Ordinal))
            {
                string item = line.Substring(2).Trim();
                if (item.Length > 0 && !item.StartsWith("--", StringComparison.Ordinal))
                {
                    currentItem = item;
                    if (reporter != null) reporter.Report(lastPercent, item, null);
                }
            }
        }

        private static void KillQuietly(Process p)
        {
            try { if (p != null && !p.HasExited) p.Kill(); }
            catch (Exception) { }
        }

        public static bool LooksLikePasswordError(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string lower = text.ToLowerInvariant();
            return lower.Contains("wrong password")
                || lower.Contains("incorrect password")
                || lower.Contains("can not open encrypted archive")
                || lower.Contains("enter password");
        }

        public static bool LooksLikePasswordError(EngineResult result)
        {
            return result != null && LooksLikePasswordError(result.AllText);
        }

        public static string FriendlyError(EngineResult result)
        {
            if (result == null) return "操作失败。";
            if (LooksLikePasswordError(result)) return "密码不正确，或压缩包已经损坏。";
            if (!string.IsNullOrEmpty(result.ErrorMessage)) return result.ErrorMessage;
            if (result.ExitCode == 2) return "7-Zip 无法完成操作（退出码 2）。";
            if (result.ExitCode == 7) return "7-Zip 不接受这些参数。";
            if (result.ExitCode == 8) return "内存不足，无法完成操作。";
            if (result.ExitCode == 1223) return "操作已取消。";
            return "操作失败（退出码 " + result.ExitCode + "）。";
        }

        public static ArchiveListing ListArchive(string archivePath, string password)
        {
            List<string> args = new List<string>();
            args.Add("l");
            args.Add("-slt");
            args.Add("-y");
            args.Add("-sccUTF-8");
            if (!string.IsNullOrEmpty(password)) args.Add("-p" + password);
            args.Add(archivePath);
            EngineResult result = RunSimple(args, null);
            return ParseListing(archivePath, result);
        }

        public static ArchiveListing ParseListing(string archivePath, EngineResult result)
        {
            ArchiveListing listing = new ArchiveListing();
            listing.ArchivePath = archivePath;
            listing.Output = result.Output ?? "";
            listing.ErrorText = result.ErrorText ?? "";
            listing.ExitCode = result.ExitCode;
            if (!string.IsNullOrEmpty(result.ErrorMessage))
                listing.ErrorText = (listing.ErrorText + "\n" + result.ErrorMessage).Trim();
            try
            {
                ParseListingInto(listing);
            }
            catch (Exception ex)
            {
                listing.Items = new List<ArchiveItem>();
                listing.ErrorText = (listing.ErrorText + "\n解析清单失败：" + ex.Message).Trim();
            }
            return listing;
        }

        private static void ParseListingInto(ArchiveListing listing)
        {
            string output = listing.Output.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = output.Split('\n');
            int separator = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length >= 5 && t.All(delegate(char c) { return c == '-'; }))
                {
                    separator = i;
                    break;
                }
            }
            if (separator < 0) return;

            for (int i = 0; i < separator; i++)
            {
                int eq = lines[i].IndexOf(" = ", StringComparison.Ordinal);
                if (eq <= 0) continue;
                string key = lines[i].Substring(0, eq).Trim();
                string value = lines[i].Substring(eq + 3).Trim();
                if (key.Length > 0) listing.Header[key] = value;
            }

            Dictionary<string, string> props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = separator + 1; i <= lines.Length; i++)
            {
                string line = i < lines.Length ? lines[i] : "";
                if (line.Trim().Length == 0)
                {
                    if (props.Count > 0)
                    {
                        ArchiveItem item = ItemFromProps(props);
                        if (item != null) listing.Items.Add(item);
                        props.Clear();
                    }
                    continue;
                }
                int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                if (eq > 0)
                {
                    string key = line.Substring(0, eq).Trim();
                    props[key] = line.Substring(eq + 3);
                }
            }

            Dictionary<string, ArchiveItem> map = new Dictionary<string, ArchiveItem>(StringComparer.OrdinalIgnoreCase);
            foreach (ArchiveItem item in listing.Items)
            {
                if (!map.ContainsKey(item.FullPath)) map[item.FullPath] = item;
            }
            List<string> missing = new List<string>();
            foreach (ArchiveItem item in map.Values)
            {
                string parent = PathUtil.ParentOf(item.FullPath);
                while (parent.Length > 0 && !map.ContainsKey(parent))
                {
                    missing.Add(parent);
                    parent = PathUtil.ParentOf(parent);
                }
            }
            foreach (string parent in missing.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (map.ContainsKey(parent)) continue;
                ArchiveItem dir = new ArchiveItem();
                dir.FullPath = parent;
                dir.ParentPath = PathUtil.ParentOf(parent);
                dir.Name = PathUtil.NameOf(parent);
                dir.IsDirectory = true;
                dir.FromArchive = true;
                map[parent] = dir;
            }
            listing.Items = map.Values.OrderBy(delegate(ArchiveItem a) { return a.FullPath; }, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static ArchiveItem ItemFromProps(Dictionary<string, string> props)
        {
            string path;
            if (!props.TryGetValue("Path", out path)) return null;
            string rawPath = path;
            string full = PathUtil.NormalizeEntryPath(path);
            if (full.Length == 0) return null;

            ArchiveItem item = new ArchiveItem();
            item.FullPath = full;
            item.ParentPath = PathUtil.ParentOf(full);
            item.Name = PathUtil.NameOf(full);
            item.FromArchive = true;

            string value;
            bool folder = false;
            if (props.TryGetValue("Folder", out value) && value == "+") folder = true;
            if (props.TryGetValue("Attributes", out value))
            {
                item.Attributes = value;
                if (value.TrimStart().StartsWith("D", StringComparison.OrdinalIgnoreCase)) folder = true;
            }
            if (rawPath.EndsWith("/", StringComparison.Ordinal) || rawPath.EndsWith("\\", StringComparison.Ordinal)) folder = true;
            item.IsDirectory = folder;

            if (props.TryGetValue("Size", out value)) item.Size = PathUtil.ParseLong(value, 0);
            if (props.TryGetValue("Packed Size", out value) && !string.IsNullOrWhiteSpace(value))
                item.PackedSize = PathUtil.ParseLong(value, -1);
            if (props.TryGetValue("CRC", out value)) item.Crc = value.Trim();
            if (props.TryGetValue("Encrypted", out value)) item.Encrypted = value.Trim() == "+";
            if (props.TryGetValue("Method", out value)) item.Method = value.Trim();
            if (props.TryGetValue("Modified", out value))
            {
                DateTime dt;
                if (DateTime.TryParse(value.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out dt))
                    item.Modified = dt;
                else if (DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out dt))
                    item.Modified = dt;
            }
            return item;
        }

        public static EngineResult Extract(ExtractRequest request, IProgressReporter reporter)
        {
            List<string> args = new List<string>();
            args.Add("x");
            args.Add("-o" + request.TargetDirectory.TrimEnd('\\'));
            args.Add("-y");
            args.Add("-aoa");
            bool quiet = reporter == null || reporter is NullProgressReporter;
            args.Add(quiet ? "-bsp0" : "-bsp1");
            args.Add(quiet ? "-bb0" : "-bb1");
            if (quiet) args.Add("-bso0");
            args.Add("-sccUTF-8");
            args.Add("-spd");
            if (!string.IsNullOrEmpty(request.Password)) args.Add("-p" + request.Password);
            args.Add(request.ArchivePath);
            if (request.Entries != null)
            {
                foreach (string entry in request.Entries) args.Add(entry);
            }
            return RunWithProgress(args, null, reporter);
        }

        public static EngineResult Test(string archivePath, string password, IProgressReporter reporter)
        {
            List<string> args = new List<string>();
            args.Add("t");
            args.Add("-y");
            bool quiet = reporter == null || reporter is NullProgressReporter;
            args.Add(quiet ? "-bsp0" : "-bsp1");
            args.Add(quiet ? "-bb0" : "-bb1");
            if (quiet) args.Add("-bso0");
            args.Add("-sccUTF-8");
            if (!string.IsNullOrEmpty(password)) args.Add("-p" + password);
            args.Add(archivePath);
            return RunWithProgress(args, null, reporter);
        }

        public static EngineResult DeleteArchiveEntries(string archivePath, string password, string[] entries, IProgressReporter reporter)
        {
            List<string> args = new List<string>();
            args.Add("d");
            args.Add("-y");
            bool quiet = reporter == null || reporter is NullProgressReporter;
            args.Add(quiet ? "-bsp0" : "-bsp1");
            args.Add(quiet ? "-bb0" : "-bb1");
            if (quiet) args.Add("-bso0");
            args.Add("-sccUTF-8");
            if (!string.IsNullOrEmpty(password)) args.Add("-p" + password);
            args.Add(archivePath);
            if (entries != null) args.AddRange(entries);
            return RunWithProgress(args, null, reporter);
        }

        private static void ResolvePackSources(PackRequest request, out string workingDirectory, out List<string> relativeSources)
        {
            string[] sources = request.Sources ?? new string[0];
            if (sources.Length == 0) throw new ArgumentException("没有选择要压缩的文件或文件夹。");
            List<string> full = new List<string>();
            foreach (string s in sources)
            {
                if (string.IsNullOrEmpty(s)) continue;
                string f = Path.GetFullPath(s);
                if (!File.Exists(f) && !Directory.Exists(f)) throw new FileNotFoundException("找不到要压缩的项目：" + f);
                full.Add(f);
            }
            if (full.Count == 0) throw new ArgumentException("没有选择要压缩的文件或文件夹。");
            List<string> baseDirs = new List<string>();
            foreach (string f in full)
            {
                string trimmed = f.TrimEnd('\\');
                string d = Path.GetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(d)) baseDirs.Add(d);
            }
            if (baseDirs.Count == 0) throw new ArgumentException("无法确定压缩项目的所在目录。");
            string common = Path.GetFullPath(baseDirs[0]);
            foreach (string d in baseDirs.Skip(1))
            {
                string fullDir = Path.GetFullPath(d);
                while (!(fullDir.Equals(common, StringComparison.OrdinalIgnoreCase)
                         || fullDir.StartsWith(common.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
                {
                    string parent = Path.GetDirectoryName(common.TrimEnd('\\'));
                    if (string.IsNullOrEmpty(parent) || parent.Equals(common, StringComparison.OrdinalIgnoreCase)) break;
                    common = parent;
                }
            }
            workingDirectory = common;
            relativeSources = full.Select(delegate(string f) { return PathUtil.MakeRelative(common, f); }).ToList();
        }

        public static EngineResult Pack(PackRequest request, IProgressReporter reporter)
        {
            string workingDirectory;
            List<string> relativeSources;
            ResolvePackSources(request, out workingDirectory, out relativeSources);
            string format = (request.Format ?? "7z").ToLowerInvariant();
            if (format != "7z" && format != "zip" && format != "tar") throw new ArgumentException("不支持的压缩格式：" + format);
            string archiveFull = Path.GetFullPath(request.ArchivePath);
            string archiveParent = Path.GetDirectoryName(archiveFull);
            if (!string.IsNullOrEmpty(archiveParent)) Directory.CreateDirectory(archiveParent);

            List<string> args = new List<string>();
            args.Add("a");
            args.Add("-t" + format);
            args.Add("-mx=" + request.Level.ToString(CultureInfo.InvariantCulture));
            args.Add("-y");
            bool quiet = reporter == null || reporter is NullProgressReporter;
            args.Add(quiet ? "-bsp0" : "-bsp1");
            args.Add(quiet ? "-bb0" : "-bb1");
            if (quiet) args.Add("-bso0");
            args.Add("-sccUTF-8");
            args.Add("-spd");
            if (!string.IsNullOrEmpty(request.Password))
            {
                args.Add("-p" + request.Password);
                if (format == "zip") args.Add("-mem=AES256");
            }
            if (format == "7z")
            {
                args.Add(request.Solid ? "-ms=on" : "-ms=off");
                if (!string.IsNullOrEmpty(request.Password) && request.EncryptNames) args.Add("-mhe=on");
                if (!string.IsNullOrEmpty(request.VolumeSize)) args.Add("-v" + request.VolumeSize);
            }
            args.Add(archiveFull);
            args.AddRange(relativeSources);
            return RunWithProgress(args, workingDirectory, reporter);
        }

        public static string GetEngineSummary()
        {
            try
            {
                EngineResult r = RunSimple(new string[] { "i" }, null);
                if (!string.IsNullOrEmpty(r.Output))
                {
                    string first = r.Output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                    if (!string.IsNullOrEmpty(first)) return first.Trim();
                }
                if (!string.IsNullOrEmpty(r.ErrorText)) return r.ErrorText.Split('\n')[0].Trim();
                if (!string.IsNullOrEmpty(r.ErrorMessage)) return r.ErrorMessage;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
            return "未知版本";
        }
    }
}
