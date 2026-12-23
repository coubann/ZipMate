using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace ZipMate
{
    public partial class MainForm
    {
        private void OpenArchiveDialog()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "打开压缩包";
                dlg.CheckFileExists = true;
                dlg.InitialDirectory = CurrentFsDirectory();
                dlg.Filter = "所有支持的压缩包|*.7z;*.zip;*.zipx;*.rar;*.tar;*.gz;*.tgz;*.bz2;*.tbz2;*.xz;*.txz;*.lzma;*.cab;*.iso;*.wim;*.swm;*.esd;*.arj;*.lzh;*.lha;*.001|7z 压缩包 (*.7z)|*.7z|ZIP 压缩包 (*.zip)|*.zip;*.zipx|RAR 压缩包 (*.rar)|*.rar|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK) OpenPath(dlg.FileName);
            }
        }

        private void OpenFolderDialog()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "打开文件夹";
                dlg.ShowNewFolderButton = false;
                string start = CurrentFsDirectory();
                if (Directory.Exists(start)) dlg.SelectedPath = start;
                if (dlg.ShowDialog(this) == DialogResult.OK) OpenPath(dlg.SelectedPath);
            }
        }

        private void OpenWizard()
        {
            using (WizardDialog dlg = new WizardDialog(CurrentFsDirectory()))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!string.IsNullOrEmpty(dlg.SelectedArchive))
                {
                    OpenPath(dlg.SelectedArchive);
                }
                else if (dlg.SelectedSources != null && dlg.SelectedSources.Length > 0)
                {
                    OpenAddDialog(dlg.SelectedSources);
                }
            }
        }

        private void OpenAddDialog(string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            try
            {
                using (AddArchiveDialog dlg = new AddArchiveDialog(paths))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        ShowPackResult(dlg.CreatedArchivePath, dlg.CreatedResult);
                }
            }
            catch (Exception ex)
            {
                AppPaths.LogException("打开压缩对话框", ex);
                ErrorDialog.Show(this, "无法创建压缩包", ex.Message, ex.ToString());
            }
        }

        private void AddFromSelectionOrPrompt()
        {
            if (_location == null) return;
            if (_location.IsArchive)
            {
                _statusLeft.Text = "请先回到磁盘文件夹，再选择要压缩的项目";
                return;
            }
            List<ArchiveItem> selected = SelectedItems();
            if (selected.Count == 0)
            {
                OpenWizard();
                return;
            }
            string[] paths = selected.Select(delegate(ArchiveItem i) { return i.FullPath; }).ToArray();
            OpenAddDialog(paths);
        }

        private void ShowPackResult(string archivePath, EngineResult result)
        {
            if (result == null) return;
            if (!File.Exists(archivePath) && File.Exists(archivePath + ".001"))
                archivePath = archivePath + ".001";
            long size = 0;
            try { FileInfo fi = new FileInfo(archivePath); if (fi.Exists) size = fi.Length; }
            catch (Exception) { }
            string message = "已创建压缩包" + (size > 0 ? "（" + Ui.FormatSize(size) + "）。" : "。");
            if (result.HasWarnings)
                message = "压缩包已经创建，但 7-Zip 报告了一些警告。部分文件可能没有完整处理，请查看详细信息。";
            _statusLeft.Text = result.HasWarnings ? "压缩完成，但有一些警告：" + archivePath : "压缩完成：" + archivePath;
            if (!_settings.ShowResult) return;
            ResultDialog.Show(this, result.HasWarnings ? "压缩完成（有警告）" : "压缩完成",
                message, archivePath, result.HasWarnings, result.HasWarnings ? result.AllText : null,
                "在 ZipMate 中查看", delegate { OpenPath(archivePath); });
        }

        private bool EnsurePasswordForItems(IEnumerable<ArchiveItem> items, string archivePath, bool retry)
        {
            if (_archivePassword != null) return true;
            if (items == null || !items.Any(delegate(ArchiveItem i) { return i.Encrypted; })) return true;
            string p = PasswordDialog.Ask(this, Path.GetFileName(archivePath), retry);
            if (p == null) return false;
            _archivePassword = p;
            return true;
        }

        private EngineResult RunExtractionWithRetry(ExtractRequest request, string title, string initial, long totalBytes)
        {
            EngineResult result = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                request.Password = _archivePassword;
                result = ProgressDialog.Execute(this, title, initial,
                    delegate(IProgressReporter reporter) { return SevenZipEngine.Extract(request, reporter); }, totalBytes);
                if (result.Success) return result;
                if (result.Cancelled) return result;
                if (SevenZipEngine.LooksLikePasswordError(result) && !AppState.Headless)
                {
                    string p = PasswordDialog.Ask(this, Path.GetFileName(request.ArchivePath), true);
                    if (p == null) return new EngineResult() { Cancelled = true, ExitCode = 1223 };
                    _archivePassword = p;
                    continue;
                }
                return result;
            }
            return result ?? new EngineResult() { ExitCode = -1, ErrorMessage = "密码校验失败。" };
        }

        private void BeginExtract(bool chooseTarget, bool useSelected)
        {
            if (_location == null || !_location.IsArchive || _archiveListing == null)
            {
                _statusLeft.Text = "请先打开一个压缩包，再使用解压功能";
                return;
            }
            List<ArchiveItem> selected = SelectedItems();
            string[] roots = null;
            if (useSelected && selected.Count > 0)
                roots = selected.Select(delegate(ArchiveItem i) { return i.FullPath; }).ToArray();
            List<ArchiveItem> subtree = roots == null
                ? new List<ArchiveItem>(_archiveListing.Items)
                : _archiveListing.GetSubtree(roots);
            int fileCount = subtree.Count(delegate(ArchiveItem i) { return !i.IsDirectory; });
            long totalBytes = subtree.Where(delegate(ArchiveItem i) { return !i.IsDirectory; })
                .Sum(delegate(ArchiveItem i) { return i.Size; });
            string archivePath = _location.ArchiveFile;
            string archiveDir = Path.GetDirectoryName(archivePath);
            string baseName = FileTypes.GetArchiveBaseName(archivePath);
            string target;
            if (chooseTarget)
            {
                string defaultTarget = Path.Combine(archiveDir, baseName);
                target = ExtractTargetDialog.Ask(this, defaultTarget);
                if (string.IsNullOrEmpty(target)) return;
            }
            else
            {
                target = archiveDir;
            }
            try { target = Path.GetFullPath(target); }
            catch (Exception ex)
            {
                ErrorDialog.Show(this, "目标路径无效", ex.Message, target);
                return;
            }
            if (File.Exists(target))
            {
                ErrorDialog.Show(this, "目标路径无效", "目标路径是一个文件，请选择一个文件夹。", target);
                return;
            }
            int collisions = 0;
            if (Directory.Exists(target))
                collisions = subtree.Count(delegate(ArchiveItem i)
                {
                    if (i.IsDirectory) return false;
                    try { return File.Exists(Path.Combine(target, i.FullPath)); }
                    catch (Exception) { return false; }
                });
            if (collisions > 0)
            {
                bool go = ConfirmDialog.Ask(this, "目标位置已有同名文件",
                    "目标位置已有 " + collisions + " 个同名文件。\n\n继续会覆盖这些文件，是否继续？",
                    "覆盖并继续", "取消", true);
                if (!go) return;
            }
            if (!EnsurePasswordForItems(subtree, archivePath, false)) return;
            ExtractRequest request = new ExtractRequest();
            request.ArchivePath = archivePath;
            request.TargetDirectory = target;
            request.Password = _archivePassword;
            request.Entries = roots;
            string initial = "正在解压到：" + target;
            EngineResult result = RunExtractionWithRetry(request, "正在解压", initial, totalBytes);
            if (result.Success)
            {
                ShowExtractResult(target, fileCount, totalBytes, result);
            }
            else if (!result.Cancelled)
            {
                ErrorDialog.Show(this, "解压失败", SevenZipEngine.FriendlyError(result), result.AllText);
            }
        }

        private void ShowExtractResult(string target, int fileCount, long totalBytes, EngineResult result)
        {
            string message = "已成功解压 " + fileCount + " 个文件"
                + (totalBytes > 0 ? "（" + Ui.FormatSize(totalBytes) + "）" : "") + "到目标文件夹。";
            if (result.HasWarnings)
                message = "解压已完成，但 7-Zip 报告了一些警告。部分项目可能未完全处理，请查看详细信息。";
            _statusLeft.Text = result.HasWarnings ? "解压完成，但有一些警告：" + target : "已解压 " + fileCount + " 个文件到：" + target;
            if (!_settings.ShowResult) return;
            ResultDialog.Show(this, result.HasWarnings ? "解压完成（有警告）" : "解压完成",
                message, target, result.HasWarnings, result.HasWarnings ? result.AllText : null,
                "打开目标文件夹", delegate { Ui.OpenInExplorer(target); });
        }

        private void TestCurrentArchive()
        {
            if (_location == null || !_location.IsArchive || _archiveListing == null) return;
            string archivePath = _location.ArchiveFile;
            if (!EnsurePasswordForItems(_archiveListing.Items, archivePath, false)) return;
            EngineResult result = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                string password = _archivePassword;
                result = ProgressDialog.Execute(this, "正在测试压缩包",
                    "正在校验：" + Path.GetFileName(archivePath),
                    delegate(IProgressReporter reporter) { return SevenZipEngine.Test(archivePath, password, reporter); }, _archiveListing.TotalSize);
                if (result.Success) break;
                if (result.Cancelled) return;
                if (SevenZipEngine.LooksLikePasswordError(result) && !AppState.Headless)
                {
                    string p = PasswordDialog.Ask(this, Path.GetFileName(archivePath), true);
                    if (p == null) return;
                    _archivePassword = p;
                    continue;
                }
                ErrorDialog.Show(this, "测试失败", SevenZipEngine.FriendlyError(result), result.AllText);
                return;
            }
            if (result == null) return;
            if (result.Success)
            {
                _statusLeft.Text = result.HasWarnings ? "测试完成，但有警告：" + archivePath : "测试完成：压缩包完整无损";
                if (_settings.ShowResult)
                {
                    ResultDialog.Show(this, result.HasWarnings ? "测试完成（有警告）" : "测试完成",
                        result.HasWarnings
                            ? "7-Zip 完成校验，但报告了一些警告。请查看详细信息。"
                            : "压缩包完整无损，未发现错误。",
                        archivePath, result.HasWarnings, result.HasWarnings ? result.AllText : null, "", null);
                }
            }
        }

        private void OpenSelected()
        {
            List<ArchiveItem> selected = SelectedItems();
            if (selected.Count != 1) return;
            ArchiveItem item = selected[0];
            if (item.IsDirectory)
            {
                if (_location.IsArchive)
                    NavigateTo(ZipMate.Location.ForArchive(_location.ArchiveFile, item.FullPath), true);
                else
                    NavigateTo(ZipMate.Location.ForFolder(item.FullPath), true);
                return;
            }
            if (!_location.IsArchive)
            {
                if (item.IsArchiveFile) OpenPath(item.FullPath);
                else StartDiskFile(item.FullPath);
                return;
            }
            ViewArchiveEntry(item);
        }

        private void StartDiskFile(string path)
        {
            try
            {
                Ui.StartFile(path);
                _statusLeft.Text = "已打开：" + Path.GetFileName(path);
            }
            catch (Exception ex)
            {
                AppPaths.LogException("打开文件", ex);
                ErrorDialog.Show(this, "无法打开文件", ex.Message, path + "\r\n\r\n" + ex);
            }
        }

        private void ViewArchiveEntry(ArchiveItem item)
        {
            if (_location == null || !_location.IsArchive) return;
            if (FileTypes.IsExecutableName(item.Name))
            {
                bool go = ConfirmDialog.Ask(this, "打开可执行文件",
                    "“" + item.Name + "”是可执行文件或脚本。\n\n确定要从压缩包中解压并用关联程序打开它吗？",
                    "打开", "取消", false);
                if (!go) return;
            }
            if (!EnsurePasswordForItems(new ArchiveItem[] { item }, _location.ArchiveFile, false)) return;
            EngineResult result = null;
            string extractedPath = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                string dir = TempFiles.NewViewDirectory();
                ExtractRequest request = new ExtractRequest();
                request.ArchivePath = _location.ArchiveFile;
                request.TargetDirectory = dir;
                request.Password = _archivePassword;
                request.Entries = new string[] { item.FullPath };
                result = ProgressDialog.Execute(this, "正在准备查看", "正在提取：" + item.Name,
                    delegate(IProgressReporter reporter) { return SevenZipEngine.Extract(request, reporter); }, item.Size);
                if (result.Success)
                {
                    extractedPath = Path.Combine(dir, item.FullPath);
                    break;
                }
                if (result.Cancelled) return;
                if (SevenZipEngine.LooksLikePasswordError(result) && !AppState.Headless)
                {
                    string p = PasswordDialog.Ask(this, Path.GetFileName(_location.ArchiveFile), true);
                    if (p == null) return;
                    _archivePassword = p;
                    continue;
                }
                ErrorDialog.Show(this, "无法查看这个项目", SevenZipEngine.FriendlyError(result), result.AllText);
                return;
            }
            if (result == null || !result.Success) return;
            if (string.IsNullOrEmpty(extractedPath) || !File.Exists(extractedPath))
            {
                ErrorDialog.Show(this, "无法查看这个项目", "7-Zip 报告解压成功，但没有找到预期的文件。", extractedPath);
                return;
            }
            StartDiskFile(extractedPath);
        }

        private void DeleteSelected()
        {
            List<ArchiveItem> selected = SelectedItems();
            if (selected.Count == 0 || _location == null) return;
            if (_location.IsArchive) DeleteArchiveItems(selected);
            else DeleteDiskItems(selected);
        }

        private void DeleteDiskItems(List<ArchiveItem> selected)
        {
            StringBuilder names = new StringBuilder();
            for (int i = 0; i < selected.Count && i < 6; i++)
                names.AppendLine("  " + selected[i].Name);
            if (selected.Count > 6) names.AppendLine("  … 等共 " + selected.Count + " 项");
            bool go = ConfirmDialog.Ask(this, "移到回收站",
                "将把所选的 " + selected.Count + " 个项目移到回收站：\n\n" + names.ToString()
                + "\n需要时可以从回收站还原。",
                "移到回收站", "取消", true);
            if (!go) return;
            int done = 0;
            Exception failure = null;
            foreach (ArchiveItem item in selected)
            {
                try
                {
                    if (item.IsDirectory)
                        FileSystem.DeleteDirectory(item.FullPath, UIOption.OnlyErrorDialogs,
                            RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    else
                        FileSystem.DeleteFile(item.FullPath, UIOption.OnlyErrorDialogs,
                            RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    done++;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    failure = ex;
                    break;
                }
            }
            RefreshView();
            if (failure != null)
                ErrorDialog.Show(this, "删除未完全成功",
                    "已把 " + done + " 个项目移到回收站，之后的操作没有完成。", failure.ToString());
            else
                _statusLeft.Text = "已将 " + done + " 个项目移到回收站";
        }

        private void DeleteArchiveItems(List<ArchiveItem> selected)
        {
            if (_archiveListing == null) return;
            if (_archiveListing.ArchiveType.StartsWith("Rar", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetExtension(_location.ArchiveFile), ".rar", StringComparison.OrdinalIgnoreCase))
            {
                if (!AppState.Headless)
                    MessageBox.Show(this,
                        "RAR 是只读格式。ZipMate 使用的 7-Zip 引擎无法向 RAR 压缩包写入或删除内容。\n\n可以先解压，再重新打包为 7z。",
                        "RAR 压缩包为只读", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string[] roots = selected.Select(delegate(ArchiveItem i) { return i.FullPath; }).ToArray();
            string[] entries = _archiveListing.GetSubtree(roots)
                .Select(delegate(ArchiveItem i) { return i.FullPath; }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (_settings.ConfirmDelete)
            {
                bool go = ConfirmDialog.Ask(this, "删除压缩包内的项目",
                    "要从压缩包中删除所选的 " + selected.Count + " 个项目吗？\n\n此操作会直接修改原压缩包，删除后无法从回收站恢复。",
                    "删除", "取消", true);
                if (!go) return;
            }
            if (!EnsurePasswordForItems(_archiveListing.Items, _location.ArchiveFile, false)) return;
            string archivePath = _location.ArchiveFile;
            EngineResult result = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                string password = _archivePassword;
                result = ProgressDialog.Execute(this, "正在删除压缩包内项目",
                    "正在更新：" + Path.GetFileName(archivePath),
                    delegate(IProgressReporter reporter)
                    {
                        return SevenZipEngine.DeleteArchiveEntries(archivePath, password, entries, reporter);
                    });
                if (result.Success) break;
                if (result.Cancelled) return;
                if (SevenZipEngine.LooksLikePasswordError(result) && !AppState.Headless)
                {
                    string p = PasswordDialog.Ask(this, Path.GetFileName(archivePath), true);
                    if (p == null) return;
                    _archivePassword = p;
                    continue;
                }
                ErrorDialog.Show(this, "无法删除压缩包内的项目", SevenZipEngine.FriendlyError(result), result.AllText);
                return;
            }
            if (result == null || !result.Success) return;
            string entryPath = _location.EntryPath;
            int slash = entryPath.LastIndexOf('\\');
            string parentEntry = slash < 0 ? "" : entryPath.Substring(0, slash);
            _archiveListing = null;
            _archivePassword = null;
            NavigateTo(ZipMate.Location.ForArchive(archivePath, parentEntry), true);
            _statusLeft.Text = "已从压缩包中删除 " + selected.Count + " 个项目";
        }

        private void LocateSelected()
        {
            if (_location == null) return;
            if (_location.IsArchive)
            {
                Ui.SelectInExplorer(_location.ArchiveFile);
                return;
            }
            List<ArchiveItem> selected = SelectedItems();
            if (selected.Count == 1) Ui.SelectInExplorer(selected[0].FullPath);
            else Ui.OpenInExplorer(_location.FsPath);
        }

        private void CopySelectedPath()
        {
            List<string> lines = new List<string>();
            if (_location != null)
            {
                foreach (ArchiveItem item in SelectedItems())
                {
                    if (_location.IsArchive) lines.Add(_location.ArchiveFile + "\\" + item.FullPath);
                    else lines.Add(item.FullPath);
                }
                if (lines.Count == 0) lines.Add(_location.DisplayPath);
            }
            if (lines.Count == 0) return;
            try
            {
                Clipboard.SetText(string.Join("\r\n", lines.ToArray()));
                _statusLeft.Text = "已复制 " + lines.Count + " 个路径";
            }
            catch (Exception ex)
            {
                AppPaths.LogException("复制路径", ex);
            }
        }

        private void ShowInfo()
        {
            if (_location == null) return;
            List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
            string title;
            string subtitle;
            if (_location.IsArchive && _archiveListing != null)
            {
                ArchiveListing l = _archiveListing;
                title = "压缩包信息";
                subtitle = "由 7-Zip 读取的压缩包元数据";
                long total = l.TotalSize;
                double ratio = total > 0 && l.PhysicalSize > 0 ? (1.0 - (double)l.PhysicalSize / total) * 100.0 : -1;
                rows.Add(Row("压缩包", Path.GetFileName(l.ArchivePath)));
                rows.Add(Row("完整路径", l.ArchivePath));
                rows.Add(Row("格式", (l.ArchiveType.Length > 0 ? l.ArchiveType.ToUpperInvariant() : "未知")));
                rows.Add(Row("物理大小", Ui.FormatSize(l.PhysicalSize)));
                rows.Add(Row("未压缩大小", Ui.FormatSize(total)));
                rows.Add(Row("项目数量", l.FileCount + " 个文件，" + l.FolderCount + " 个文件夹"));
                rows.Add(Row("总体压缩率", ratio >= 0 ? ratio.ToString("0.0") + "%" : "—"));
                rows.Add(Row("固实压缩", l.GetHeader("Solid", "") == "+" ? "是" : l.GetHeader("Solid", "") == "-" ? "否" : "—"));
                rows.Add(Row("压缩方法", l.GetHeader("Method", "—")));
                rows.Add(Row("加密项目", l.AnyEncrypted ? l.Items.Count(delegate(ArchiveItem i) { return i.Encrypted; }) + " 个" : "无"));
                rows.Add(Row("数据块 / 分卷", l.GetHeader("Blocks", "—")));
                string comment = l.GetHeader("Comment", "");
                if (!string.IsNullOrEmpty(comment)) rows.Add(Row("注释", comment));
            }
            else
            {
                List<ArchiveItem> selected = SelectedItems();
                if (selected.Count == 1)
                {
                    ArchiveItem item = selected[0];
                    title = "属性";
                    subtitle = item.TypeLabel;
                    rows.Add(Row("名称", item.Name));
                    rows.Add(Row("路径", item.FullPath));
                    rows.Add(Row("类型", item.TypeLabel));
                    rows.Add(Row("大小", item.IsDirectory ? "—" : Ui.FormatSize(item.Size) + "（" + item.Size.ToString("N0") + " 字节）"));
                    rows.Add(Row("修改时间", item.Modified == DateTime.MinValue ? "—" : item.Modified.ToString("yyyy-MM-dd HH:mm:ss")));
                    rows.Add(Row("属性", string.IsNullOrEmpty(item.Attributes) ? "—" : item.Attributes));
                    if (item.IsArchiveFile) rows.Add(Row("提示", "双击可将其作为压缩包打开"));
                }
                else if (selected.Count > 1)
                {
                    title = "所选项目信息";
                    subtitle = "已选择 " + selected.Count + " 个项目";
                    rows.Add(Row("位置", _location.FsPath));
                    rows.Add(Row("项目数量", selected.Count.ToString()));
                    rows.Add(Row("文件数量", selected.Count(delegate(ArchiveItem i) { return !i.IsDirectory; }).ToString()));
                    rows.Add(Row("合计大小", Ui.FormatSize(selected.Where(delegate(ArchiveItem i) { return !i.IsDirectory; }).Sum(delegate(ArchiveItem i) { return i.Size; }))));
                    rows.Add(Row("名称", string.Join("、", selected.Take(12).Select(delegate(ArchiveItem i) { return i.Name; }).ToArray())));
                }
                else
                {
                    title = "文件夹信息";
                    subtitle = FolderDisplayName(_location.FsPath);
                    rows.Add(Row("名称", FolderDisplayName(_location.FsPath)));
                    rows.Add(Row("完整路径", _location.FsPath));
                    rows.Add(Row("当前目录项目", _viewItems.Count + " 项"));
                    long total = _viewItems.Where(delegate(ArchiveItem i) { return !i.IsDirectory; }).Sum(delegate(ArchiveItem i) { return i.Size; });
                    rows.Add(Row("当前目录文件总大小", Ui.FormatSize(total)));
                    try
                    {
                        DirectoryInfo di = new DirectoryInfo(_location.FsPath);
                        rows.Add(Row("创建时间", di.CreationTime.ToString("yyyy-MM-dd HH:mm:ss")));
                        rows.Add(Row("修改时间", di.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")));
                    }
                    catch (Exception) { }
                }
            }
            InfoDialog.Show(this, title, subtitle, rows);
        }

        private static KeyValuePair<string, string> Row(string key, string value)
        {
            return new KeyValuePair<string, string>(key, value);
        }

        private void OpenSettings()
        {
            if (SettingsDialog.Edit(this, _settings))
            {
                _statusLeft.Text = "设置已保存";
                UpdateShellIndicators();
            }
        }

        private void CheckEngine()
        {
            if (!File.Exists(AppPaths.SevenZipExe) || !File.Exists(AppPaths.SevenZipDll))
            {
                ErrorDialog.Show(this, "找不到 7-Zip 引擎",
                    "ZipMate 需要 engine\\7z.exe 和 engine\\7z.dll 才能工作。\r\n请重新完整解压绿色版压缩包，或把这两个文件放回 engine 目录。",
                    "7z.exe: " + AppPaths.SevenZipExe + "\r\n7z.dll: " + AppPaths.SevenZipDll);
                return;
            }
            string summary = SevenZipEngine.GetEngineSummary();
            if (string.IsNullOrEmpty(summary) || !summary.StartsWith("7-Zip", StringComparison.OrdinalIgnoreCase))
            {
                ErrorDialog.Show(this, "7-Zip 引擎无法启动", "引擎没有返回预期的版本信息。请重新解压 ZipMate 绿色版。", summary);
                return;
            }
            List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
            rows.Add(Row("状态", "工作正常"));
            rows.Add(Row("版本信息", summary));
            rows.Add(Row("可执行文件", AppPaths.SevenZipExe));
            rows.Add(Row("动态库", AppPaths.SevenZipDll));
            rows.Add(Row("常见支持格式", "7z、ZIP、RAR / RAR5、TAR、GZ、BZ2、XZ、CAB、ISO、WIM 等（读取）"));
            rows.Add(Row("创建格式", "7z、ZIP、TAR（RAR 为专有格式，7-Zip 只能读取）"));
            InfoDialog.Show(this, "7-Zip 引擎", "引擎检查结果", rows);
        }

        private void OpenReadme()
        {
            if (File.Exists(AppPaths.ReadmeFile)) Ui.StartFile(AppPaths.ReadmeFile);
            else ErrorDialog.Show(this, "找不到使用说明", "使用说明文件应位于程序目录下。", AppPaths.ReadmeFile);
        }

        private void OpenLicense()
        {
            if (File.Exists(AppPaths.LicenseFile)) Ui.StartFile(AppPaths.LicenseFile);
            else ErrorDialog.Show(this, "找不到许可文件", "许可文件应位于 LICENSES\\7-Zip-License.txt。", AppPaths.LicenseFile);
        }

        private void OnShellLinkClicked()
        {
            if (ShellIntegration.IsInstalled())
            {
                _statusLeft.Text = "右键菜单与压缩包关联已启用；可在“工具”菜单重新安装或卸载";
                return;
            }
            InstallShell(true);
        }

        private void InstallShell(bool showPrompt)
        {
            ShellInstallResult result = ShellIntegration.Install();
            UpdateShellIndicators();
            if (!showPrompt) return;
            if (result.Success)
            {
                MessageBox.Show(this,
                    result.Message + "\r\n\r\nWindows 11 用户：请在右键菜单的“显示更多选项”中查看 ZipMate。",
                    "ZipMate 菜单与关联", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _statusLeft.Text = "资源管理器右键菜单与压缩包关联已启用";
            }
            else
            {
                ErrorDialog.Show(this, "安装右键菜单与关联失败", result.Message, result.Detail ?? "");
            }
        }

        private void UninstallShell(bool showPrompt)
        {
            if (showPrompt)
            {
                bool go = ConfirmDialog.Ask(this, "卸载右键菜单与压缩包关联",
                    "将移除 ZipMate 添加的资源管理器右键菜单、打开方式和当前用户层压缩包关联。\r\n不会删除程序、压缩包或任何个人文件，也不会改动其他程序的关联。",
                    "卸载", "取消", false);
                if (!go) return;
            }
            ShellInstallResult result = ShellIntegration.Uninstall();
            UpdateShellIndicators();
            if (!showPrompt) return;
            if (result.Success)
            {
                MessageBox.Show(this, result.Message, "ZipMate 菜单与关联", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _statusLeft.Text = "资源管理器右键菜单与压缩包关联已卸载";
            }
            else ErrorDialog.Show(this, "卸载右键菜单失败", result.Message, result.Detail ?? "");
        }
    }
}
