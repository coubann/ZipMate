using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZipMate
{
    /// <summary>Dark, responsive progress window with live throughput and remaining-time estimate.</summary>
    public class ProgressDialog : Form
    {
        private readonly EngineJob _job;
        private readonly ReporterImpl _reporter;
        private readonly long _totalBytes;
        private readonly AccentProgressBar _bar;
        private readonly Label _statusLabel;
        private readonly Label _itemLabel;
        private readonly Label _statsLabel;
        private readonly Label _percentLabel;
        private readonly Button _cancelButton;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly Stopwatch _clock = new Stopwatch();
        private EngineResult _result;
        private bool _finished;
        private bool _started;
        private int _pendingPercent;
        private int _appliedPercent;
        private string _pendingItem = "";
        private int _uiUpdateQueued;

        private ProgressDialog(string title, string initial, EngineJob job, long totalBytes)
        {
            _job = job;
            _totalBytes = totalBytes;
            _reporter = new ReporterImpl(this);
            Ui.PrepareDialog(this);
            BackColor = CodexTheme.Bg;
            ForeColor = CodexTheme.Text;
            Text = title;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 318);
            MinimumSize = new Size(620, 318);
            HandleCreated += delegate(object s, EventArgs e) { Native.UseDarkTitleBar(Handle); };

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = CodexTheme.Bg;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.Padding = new Padding(26, 22, 26, 18);
            root.Margin = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 4; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label heading = CodexTheme.Label(title, CodexTheme.H2, CodexTheme.Text);
            heading.Margin = new Padding(0, 0, 0, 7);
            root.Controls.Add(heading, 0, 0);

            _statusLabel = new Label();
            _statusLabel.Text = initial ?? "";
            _statusLabel.AutoSize = true;
            _statusLabel.MaximumSize = new Size(562, 0);
            _statusLabel.Font = CodexTheme.Body;
            _statusLabel.ForeColor = CodexTheme.TextSecondary;
            _statusLabel.BackColor = CodexTheme.Bg;
            _statusLabel.UseMnemonic = false;
            _statusLabel.Margin = new Padding(0, 0, 0, 7);
            root.Controls.Add(_statusLabel, 0, 1);

            TableLayoutPanel meter = new TableLayoutPanel();
            meter.Dock = DockStyle.Fill;
            meter.AutoSize = true;
            meter.BackColor = CodexTheme.Bg;
            meter.ColumnCount = 1;
            meter.RowCount = 3;
            meter.Margin = new Padding(0);
            meter.Padding = new Padding(0);
            meter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            meter.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            meter.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            meter.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _itemLabel = new Label();
            _itemLabel.Text = "";
            _itemLabel.AutoSize = true;
            _itemLabel.MaximumSize = new Size(562, 0);
            _itemLabel.Font = CodexTheme.Body;
            _itemLabel.ForeColor = CodexTheme.TextMuted;
            _itemLabel.BackColor = CodexTheme.Bg;
            _itemLabel.UseMnemonic = false;
            _itemLabel.Margin = new Padding(0, 0, 0, 3);
            meter.Controls.Add(_itemLabel, 0, 0);
            _bar = new AccentProgressBar();
            _bar.Dock = DockStyle.Fill;
            _bar.Height = 22;
            _bar.Margin = new Padding(0, 3, 0, 9);
            meter.Controls.Add(_bar, 0, 1);
            TableLayoutPanel readout = new TableLayoutPanel();
            readout.Dock = DockStyle.Fill;
            readout.AutoSize = true;
            readout.BackColor = CodexTheme.Bg;
            readout.ColumnCount = 2;
            readout.RowCount = 1;
            readout.Margin = new Padding(0);
            readout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            readout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statsLabel = new Label();
            _statsLabel.Text = "正在计算速度…";
            _statsLabel.AutoSize = true;
            _statsLabel.Font = CodexTheme.Small;
            _statsLabel.ForeColor = CodexTheme.TextMuted;
            _statsLabel.BackColor = CodexTheme.Bg;
            _statsLabel.Margin = new Padding(0, 5, 8, 0);
            readout.Controls.Add(_statsLabel, 0, 0);
            _percentLabel = new Label();
            _percentLabel.Text = "0%";
            _percentLabel.AutoSize = true;
            _percentLabel.Font = CodexTheme.H2;
            _percentLabel.ForeColor = CodexTheme.Accent;
            _percentLabel.BackColor = CodexTheme.Bg;
            _percentLabel.Anchor = AnchorStyles.Right;
            _percentLabel.Margin = new Padding(0, 0, 0, 0);
            readout.Controls.Add(_percentLabel, 1, 0);
            meter.Controls.Add(readout, 0, 2);
            root.Controls.Add(meter, 0, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = CodexTheme.Bg;
            buttons.Margin = new Padding(0, 8, 0, 0);
            buttons.Padding = new Padding(0);
            _cancelButton = CodexTheme.Button("取消", false);
            _cancelButton.AutoSize = false;
            _cancelButton.Size = new Size(94, 35);
            _cancelButton.Padding = new Padding(0);
            _cancelButton.TextAlign = ContentAlignment.MiddleCenter;
            _cancelButton.Margin = new Padding(0);
            _cancelButton.Click += delegate(object s, EventArgs e)
            {
                _statusLabel.Text = "正在取消…";
                _cancelButton.Enabled = false;
                _reporter.CancelJob();
            };
            buttons.Controls.Add(_cancelButton);
            root.Controls.Add(buttons, 0, 5);
            Controls.Add(root);
            AcceptButton = _cancelButton;
            CancelButton = _cancelButton;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 250;
            _timer.Tick += delegate(object s, EventArgs e) { UpdateStats(); };
            Shown += delegate(object s, EventArgs e) { _clock.Start(); _timer.Start(); StartWorker(); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_finished)
                {
                    _reporter.CancelJob();
                    if (_result == null) _result = new EngineResult() { Cancelled = true, ExitCode = 1223 };
                    _finished = true;
                }
            };
            FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                _timer.Stop();
                _timer.Dispose();
                _clock.Stop();
            };
        }

        private void StartWorker()
        {
            if (_started) return;
            _started = true;
            UpdateStats();
            Thread thread = new Thread(delegate()
            {
                EngineResult r;
                try
                {
                    r = _job(_reporter);
                    if (r == null) r = new EngineResult() { ExitCode = -1, ErrorMessage = "操作没有返回结果。" };
                }
                catch (Exception ex)
                {
                    r = new EngineResult() { ExitCode = -1, ErrorMessage = ex.Message, ErrorText = ex.ToString() };
                }
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        _result = r;
                        _finished = true;
                        _timer.Stop();
                        if (r.Success)
                        {
                            _appliedPercent = 100;
                            _bar.Value = 100;
                            _percentLabel.Text = "100%";
                        }
                        DialogResult = r.Success ? DialogResult.OK : DialogResult.Cancel;
                        Close();
                    }));
                }
                catch (Exception) { }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void PostProgress(int percent, string item)
        {
            if (IsDisposed || !IsHandleCreated) return;
            _pendingPercent = percent;
            if (!string.IsNullOrEmpty(item)) _pendingItem = item;
            if (Interlocked.Exchange(ref _uiUpdateQueued, 1) != 0) return;
            try { BeginInvoke(new Action(FlushProgressUi)); }
            catch (Exception) { Interlocked.Exchange(ref _uiUpdateQueued, 0); }
        }

        private void FlushProgressUi()
        {
            Interlocked.Exchange(ref _uiUpdateQueued, 0);
            if (IsDisposed) return;
            _appliedPercent = _pendingPercent;
            _bar.Value = _appliedPercent;
            _percentLabel.Text = _appliedPercent + "%";
            if (!string.IsNullOrEmpty(_pendingItem))
                _itemLabel.Text = "当前：" + _pendingItem;
            UpdateStats();
        }

        private void UpdateStats()
        {
            if (IsDisposed) return;
            double elapsed = Math.Max(0.0, _clock.Elapsed.TotalSeconds);
            if (_totalBytes > 0 && _appliedPercent > 0 && elapsed > 0.35)
            {
                double done = _totalBytes * (_appliedPercent / 100.0);
                double speed = done / elapsed;
                double remaining = speed > 0 ? Math.Max(0, _totalBytes - done) / speed : 0;
                _statsLabel.Text = "速度约 " + (speed / (1024.0 * 1024.0)).ToString("0.0") + " MB/s"
                    + "  ·  已处理 " + Ui.FormatSize((long)done) + " / " + Ui.FormatSize(_totalBytes)
                    + "  ·  剩余约 " + FormatDuration(remaining);
            }
            else if (_totalBytes > 0)
            {
                _statsLabel.Text = "正在计算速度…  ·  已用时 " + FormatDuration(elapsed);
            }
            else
            {
                _statsLabel.Text = "已用时 " + FormatDuration(elapsed) + "  ·  进度由 7-Zip 报告";
            }
        }

        private static string FormatDuration(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
            int total = (int)Math.Ceiling(seconds);
            if (total >= 3600) return (total / 3600) + ":" + ((total % 3600) / 60).ToString("00") + ":" + (total % 60).ToString("00");
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        public static EngineResult Execute(IWin32Window owner, string title, string initial, EngineJob job)
        {
            return Execute(owner, title, initial, job, 0);
        }

        public static EngineResult Execute(IWin32Window owner, string title, string initial, EngineJob job, long totalBytes)
        {
            if (AppState.Headless) return ExecuteSilent(job);
            using (ProgressDialog d = new ProgressDialog(title, initial, job, totalBytes))
            {
                d.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                d.ShowDialog(owner);
                return d._result ?? new EngineResult() { Cancelled = true, ExitCode = 1223 };
            }
        }

        public static EngineResult ExecuteSilent(EngineJob job)
        {
            try
            {
                EngineResult r = job(new NullProgressReporter());
                if (r == null) r = new EngineResult() { ExitCode = -1, ErrorMessage = "操作没有返回结果。" };
                return r;
            }
            catch (Exception ex)
            {
                return new EngineResult() { ExitCode = -1, ErrorMessage = ex.Message, ErrorText = ex.ToString() };
            }
        }

        private class ReporterImpl : IProgressReporter
        {
            private readonly ProgressDialog _owner;
            private readonly object _gate = new object();
            private Process _process;
            private volatile bool _cancel;
            private int _lastPercent = -1;
            private string _lastItem;

            public ReporterImpl(ProgressDialog owner) { _owner = owner; }
            public bool CancelRequested { get { return _cancel; } }
            public void AttachProcess(Process process)
            {
                lock (_gate)
                {
                    _process = process;
                    if (_cancel && process != null) { try { process.Kill(); } catch (Exception) { } }
                }
            }
            public void CancelJob()
            {
                _cancel = true;
                lock (_gate)
                {
                    try { if (_process != null && !_process.HasExited) _process.Kill(); }
                    catch (Exception) { }
                }
            }
            public void Report(int percent, string item, string message)
            {
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                string normalized = item ?? "";
                if (percent == _lastPercent && normalized == (_lastItem ?? "")) return;
                _lastPercent = percent;
                _lastItem = item;
                _owner.PostProgress(percent, item);
            }
        }
    }

    public class ProgressDialogLegacy : Form
    {
        private readonly EngineJob _job;
        private readonly ReporterImpl _reporter;
        private readonly string _initial;
        private readonly AccentProgressBar _bar;
        private readonly Label _statusLabel;
        private readonly Label _itemLabel;
        private readonly Label _percentLabel;
        private readonly Button _cancelButton;
        private EngineResult _result;
        private bool _finished;
        private bool _started;
        private int _pendingPercent;
        private string _pendingItem = "";
        private int _uiUpdateQueued;

        private ProgressDialogLegacy(string title, string initial, EngineJob job)
        {
            _job = job;
            _initial = initial ?? "";
            _reporter = new ReporterImpl(this);
            Ui.PrepareDialog(this);
            Text = title;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(500, 218);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Color.White;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.Padding = new Padding(26, 22, 26, 18);
            root.BackColor = Color.White;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label heading = Ui.Label(title, UiTheme.H2, UiTheme.Ink);
            heading.Margin = new Padding(0, 0, 0, 6);
            root.Controls.Add(heading, 0, 0);
            _statusLabel = Ui.Label(_initial, UiTheme.Body, UiTheme.Muted);
            _statusLabel.AutoEllipsis = true;
            _statusLabel.AutoSize = false;
            _statusLabel.Height = 23;
            _statusLabel.Dock = DockStyle.Top;
            _statusLabel.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(_statusLabel, 0, 1);

            _bar = new AccentProgressBar();
            _bar.Dock = DockStyle.Top;
            _bar.Height = 20;
            _bar.Margin = new Padding(0, 0, 0, 6);
            root.Controls.Add(_bar, 0, 2);

            _percentLabel = Ui.Label("0%", UiTheme.BodyBold, UiTheme.Accent);
            _percentLabel.AutoSize = true;
            _percentLabel.Anchor = AnchorStyles.Right;
            _percentLabel.Margin = new Padding(0, 0, 0, 4);
            root.Controls.Add(_percentLabel, 0, 3);

            _itemLabel = Ui.Label("", UiTheme.Small, UiTheme.Subtle);
            _itemLabel.AutoEllipsis = true;
            _itemLabel.AutoSize = false;
            _itemLabel.Dock = DockStyle.Top;
            _itemLabel.Height = 34;
            _itemLabel.Margin = new Padding(0, 0, 0, 4);
            root.Controls.Add(_itemLabel, 0, 4);

            _cancelButton = Ui.SecondaryButton("取消");
            _cancelButton.Anchor = AnchorStyles.Right;
            _cancelButton.Click += delegate(object s, EventArgs e)
            {
                _statusLabel.Text = "正在取消…";
                _cancelButton.Enabled = false;
                _reporter.CancelJob();
            };
            root.Controls.Add(_cancelButton, 0, 5);
            Controls.Add(root);
            CancelButton = _cancelButton;
            Shown += delegate(object s, EventArgs e) { StartWorker(); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_finished)
                {
                    _reporter.CancelJob();
                    if (_result == null) _result = new EngineResult() { Cancelled = true, ExitCode = 1223 };
                    _finished = true;
                }
            };
        }

        private void StartWorker()
        {
            if (_started) return;
            _started = true;
            Thread thread = new Thread(delegate()
            {
                EngineResult r;
                try
                {
                    r = _job(_reporter);
                    if (r == null) r = new EngineResult() { ExitCode = -1, ErrorMessage = "操作没有返回结果。" };
                }
                catch (Exception ex)
                {
                    r = new EngineResult() { ExitCode = -1, ErrorMessage = ex.Message, ErrorText = ex.ToString() };
                }
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        _result = r;
                        _finished = true;
                        if (r.Success) _bar.Value = 100;
                        DialogResult = r.Success ? DialogResult.OK : DialogResult.Cancel;
                        Close();
                    }));
                }
                catch (Exception)
                {
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void PostProgress(int percent, string item)
        {
            if (IsDisposed || !IsHandleCreated) return;
            _pendingPercent = percent;
            if (!string.IsNullOrEmpty(item)) _pendingItem = item;
            if (Interlocked.Exchange(ref _uiUpdateQueued, 1) != 0) return;
            try
            {
                BeginInvoke(new Action(FlushProgressUi));
            }
            catch (Exception)
            {
                Interlocked.Exchange(ref _uiUpdateQueued, 0);
            }
        }

        private void FlushProgressUi()
        {
            Interlocked.Exchange(ref _uiUpdateQueued, 0);
            if (IsDisposed) return;
            int percent = _pendingPercent;
            string item = _pendingItem;
            _bar.Value = percent;
            _percentLabel.Text = percent + "%";
            if (!string.IsNullOrEmpty(item)) _itemLabel.Text = Ui.Ellipsize(item, 68);
        }

        public static EngineResult Execute(IWin32Window owner, string title, string initial, EngineJob job)
        {
            if (AppState.Headless) return ExecuteSilent(job);
            using (ProgressDialogLegacy d = new ProgressDialogLegacy(title, initial, job))
            {
                d.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                d.ShowDialog(owner);
                return d._result ?? new EngineResult() { Cancelled = true, ExitCode = 1223 };
            }
        }

        public static EngineResult ExecuteSilent(EngineJob job)
        {
            try
            {
                EngineResult r = job(new NullProgressReporter());
                if (r == null) r = new EngineResult() { ExitCode = -1, ErrorMessage = "操作没有返回结果。" };
                return r;
            }
            catch (Exception ex)
            {
                return new EngineResult() { ExitCode = -1, ErrorMessage = ex.Message, ErrorText = ex.ToString() };
            }
        }

        private class ReporterImpl : IProgressReporter
        {
            private readonly ProgressDialogLegacy _owner;
            private readonly object _gate = new object();
            private Process _process;
            private volatile bool _cancel;
            private int _lastPercent = -1;
            private string _lastItem;

            public ReporterImpl(ProgressDialogLegacy owner)
            {
                _owner = owner;
            }

            public bool CancelRequested
            {
                get { return _cancel; }
            }

            public void AttachProcess(Process process)
            {
                lock (_gate)
                {
                    _process = process;
                    if (_cancel && process != null)
                    {
                        try { process.Kill(); }
                        catch (Exception) { }
                    }
                }
            }

            public void CancelJob()
            {
                _cancel = true;
                lock (_gate)
                {
                    try { if (_process != null && !_process.HasExited) _process.Kill(); }
                    catch (Exception) { }
                }
            }

            public void Report(int percent, string item, string message)
            {
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                string normalized = item ?? "";
                if (percent == _lastPercent && normalized == (_lastItem ?? "")) return;
                _lastPercent = percent;
                _lastItem = item;
                _owner.PostProgress(percent, item);
            }
        }
    }

    public class AddArchiveDialog : Form
    {
        private readonly string[] _sources;
        private string _format = "7z";
        private string _folder;
        private bool _loading = true;

        private TextBox _nameBox;
        private Label _folderLabel;
        private Label _sourceSummary;
        private Label _existsLabel;
        private Label _formatHint;
        private Label _securityNote;
        private ComboBox _formatBox;
        private ComboBox _levelBox;
        private ComboBox _volumeBox;
        private TextBox _passwordBox;
        private TextBox _password2Box;
        private CheckBox _showPassword;
        private CheckBox _encryptNames;
        private CheckBox _solid;
        private Button _browseButton;
        private Button _okButton;
        private Button _cancelButton;

        public string CreatedArchivePath;
        public EngineResult CreatedResult;

        private static readonly int[] Levels = { 0, 1, 3, 5, 7, 9 };
        private static readonly string[] LevelLabels =
        {
            "仅存储 (0) — 不压缩，最快", "最快 (1)", "较快 (3)", "标准 (5) — 推荐",
            "较大 (7)", "极限 (9) — 最慢"
        };

        public AddArchiveDialog(string[] sources)
        {
            if (sources == null) sources = new string[0];
            _sources = sources.Where(delegate(string p) { return !string.IsNullOrEmpty(p); })
                .Select(delegate(string p) { return Path.GetFullPath(p); }).ToArray();
            if (_sources.Length == 0) throw new ArgumentException("没有选择要压缩的项目。");
            string first = _sources[0].TrimEnd('\\');
            _folder = Path.GetDirectoryName(first);
            if (string.IsNullOrEmpty(_folder)) _folder = Environment.CurrentDirectory;
            _format = AppState.Settings != null ? AppState.Settings.DefaultFormat : "7z";
            BuildUi();
            InitializeValues();
        }

        private void BuildUi()
        {
            Ui.PrepareDialog(this);
            Text = "添加到压缩包";
            ClientSize = new Size(650, 735);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = UiTheme.Bg;
            StartPosition = FormStartPosition.CenterParent;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 7;
            root.Padding = new Padding(24, 19, 24, 17);
            root.BackColor = UiTheme.Bg;
            for (int i = 0; i < 7; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            TableLayoutPanel header = new TableLayoutPanel();
            header.ColumnCount = 1;
            header.AutoSize = true;
            header.Dock = DockStyle.Top;
            header.BackColor = UiTheme.Bg;
            Label title = Ui.Label("添加到压缩包", UiTheme.H1, UiTheme.Ink);
            title.Margin = new Padding(0, 0, 0, 2);
            header.Controls.Add(title, 0, 0);
            Label hint = Ui.Label("选择格式、压缩级别与安全选项，然后开始压缩。", UiTheme.Body, UiTheme.Muted);
            hint.Margin = new Padding(0, 0, 0, 8);
            header.Controls.Add(hint, 0, 1);
            root.Controls.Add(header, 0, 0);

            _sourceSummary = new Label();
            _sourceSummary.AutoSize = false;
            _sourceSummary.Height = 40;
            _sourceSummary.Dock = DockStyle.Top;
            _sourceSummary.BackColor = UiTheme.AccentTint;
            _sourceSummary.ForeColor = UiTheme.Ink;
            _sourceSummary.Padding = new Padding(10, 6, 10, 4);
            _sourceSummary.Font = UiTheme.Body;
            _sourceSummary.AutoEllipsis = true;
            _sourceSummary.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(_sourceSummary, 0, 1);

            GroupBox archiveGroup = NewGroup("压缩包", 105);
            archiveGroup.Dock = DockStyle.Top;
            archiveGroup.Margin = new Padding(0, 0, 0, 9);
            Label nameLabel = Ui.Label("文件名", UiTheme.Body, UiTheme.Ink);
            nameLabel.Location = new Point(16, 30);
            archiveGroup.Controls.Add(nameLabel);
            _nameBox = new TextBox();
            _nameBox.Location = new Point(92, 26);
            _nameBox.Size = new Size(400, 27);
            _nameBox.Font = UiTheme.Body;
            _nameBox.TextChanged += delegate(object s, EventArgs e)
            {
                UpdateSourceSummary();
                UpdateExistsLabel();
            };
            archiveGroup.Controls.Add(_nameBox);
            _browseButton = Ui.SecondaryButton("浏览…");
            _browseButton.Location = new Point(500, 24);
            _browseButton.Size = new Size(76, 31);
            _browseButton.AutoSize = false;
            _browseButton.Click += delegate(object s, EventArgs e) { BrowseArchive(); };
            archiveGroup.Controls.Add(_browseButton);
            Label folderTitle = Ui.Label("保存位置", UiTheme.Body, UiTheme.Ink);
            folderTitle.Location = new Point(16, 65);
            archiveGroup.Controls.Add(folderTitle);
            _folderLabel = new Label();
            _folderLabel.AutoEllipsis = true;
            _folderLabel.AutoSize = false;
            _folderLabel.Location = new Point(92, 65);
            _folderLabel.Size = new Size(486, 24);
            _folderLabel.ForeColor = UiTheme.Muted;
            _folderLabel.Font = UiTheme.Body;
            archiveGroup.Controls.Add(_folderLabel);
            root.Controls.Add(archiveGroup, 0, 2);

            GroupBox optionsGroup = NewGroup("压缩选项", 166);
            optionsGroup.Dock = DockStyle.Top;
            optionsGroup.Margin = new Padding(0, 0, 0, 9);
            Label formatLabel = Ui.Label("压缩格式", UiTheme.Body, UiTheme.Ink);
            formatLabel.Location = new Point(16, 30);
            optionsGroup.Controls.Add(formatLabel);
            _formatBox = new ComboBox();
            _formatBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _formatBox.Items.AddRange(new object[]
            {
                "7z — 高压缩率、功能完整", "ZIP — 兼容性最好", "TAR — 仅打包，不压缩"
            });
            _formatBox.Location = new Point(92, 26);
            _formatBox.Size = new Size(270, 27);
            _formatBox.SelectedIndexChanged += delegate(object s, EventArgs e) { OnFormatChanged(); };
            optionsGroup.Controls.Add(_formatBox);
            _formatHint = Ui.Label("", UiTheme.Small, UiTheme.Muted);
            _formatHint.Location = new Point(374, 31);
            _formatHint.AutoSize = false;
            _formatHint.Size = new Size(195, 38);
            _formatHint.TextAlign = ContentAlignment.MiddleLeft;
            optionsGroup.Controls.Add(_formatHint);

            Label levelLabel = Ui.Label("压缩级别", UiTheme.Body, UiTheme.Ink);
            levelLabel.Location = new Point(16, 67);
            optionsGroup.Controls.Add(levelLabel);
            _levelBox = new ComboBox();
            _levelBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _levelBox.Items.AddRange(LevelLabels.Cast<object>().ToArray());
            _levelBox.Location = new Point(92, 63);
            _levelBox.Size = new Size(270, 27);
            optionsGroup.Controls.Add(_levelBox);

            _solid = new CheckBox();
            _solid.Text = "固实压缩（提高压缩率）";
            _solid.Location = new Point(378, 66);
            _solid.AutoSize = true;
            _solid.BackColor = Color.White;
            _solid.ForeColor = UiTheme.Ink;
            _solid.Checked = true;
            optionsGroup.Controls.Add(_solid);

            Label volumeLabel = Ui.Label("分卷大小", UiTheme.Body, UiTheme.Ink);
            volumeLabel.Location = new Point(16, 104);
            optionsGroup.Controls.Add(volumeLabel);
            _volumeBox = new ComboBox();
            _volumeBox.Items.AddRange(new object[] { "不分卷", "16 MB", "64 MB", "256 MB", "700 MB", "1 GB", "2 GB", "4 GB" });
            _volumeBox.Text = "不分卷";
            _volumeBox.Location = new Point(92, 100);
            _volumeBox.Size = new Size(150, 27);
            optionsGroup.Controls.Add(_volumeBox);
            Label volumeHint = Ui.Label("仅 7z 支持。可输入自定义大小，例如 32 MB。", UiTheme.Small, UiTheme.Muted);
            volumeHint.Location = new Point(254, 104);
            volumeHint.AutoSize = true;
            optionsGroup.Controls.Add(volumeHint);

            Label optionsNote = Ui.Label("7z 支持分卷、固实压缩和加密文件名；ZIP 兼容性最好；TAR 不压缩也不加密。", UiTheme.Small, UiTheme.Muted);
            optionsNote.Location = new Point(16, 135);
            optionsNote.AutoSize = true;
            optionsGroup.Controls.Add(optionsNote);
            root.Controls.Add(optionsGroup, 0, 3);

            GroupBox securityGroup = NewGroup("密码与加密", 174);
            securityGroup.Dock = DockStyle.Top;
            securityGroup.Margin = new Padding(0, 0, 0, 7);
            Label passLabel = Ui.Label("密码", UiTheme.Body, UiTheme.Ink);
            passLabel.Location = new Point(16, 30);
            securityGroup.Controls.Add(passLabel);
            _passwordBox = new TextBox();
            _passwordBox.Location = new Point(92, 26);
            _passwordBox.Size = new Size(260, 27);
            _passwordBox.UseSystemPasswordChar = true;
            _passwordBox.TextChanged += delegate(object s, EventArgs e) { OnPasswordChanged(); };
            securityGroup.Controls.Add(_passwordBox);
            _showPassword = new CheckBox();
            _showPassword.Text = "显示密码";
            _showPassword.Location = new Point(364, 29);
            _showPassword.AutoSize = true;
            _showPassword.BackColor = Color.White;
            _showPassword.CheckedChanged += delegate(object s, EventArgs e)
            {
                _passwordBox.UseSystemPasswordChar = !_showPassword.Checked;
                _password2Box.UseSystemPasswordChar = !_showPassword.Checked;
            };
            securityGroup.Controls.Add(_showPassword);
            Label pass2Label = Ui.Label("确认密码", UiTheme.Body, UiTheme.Ink);
            pass2Label.Location = new Point(16, 67);
            securityGroup.Controls.Add(pass2Label);
            _password2Box = new TextBox();
            _password2Box.Location = new Point(92, 63);
            _password2Box.Size = new Size(260, 27);
            _password2Box.UseSystemPasswordChar = true;
            securityGroup.Controls.Add(_password2Box);

            _encryptNames = new CheckBox();
            _encryptNames.Text = "同时加密文件名（仅 7z）";
            _encryptNames.Location = new Point(92, 99);
            _encryptNames.AutoSize = true;
            _encryptNames.BackColor = Color.White;
            securityGroup.Controls.Add(_encryptNames);

            _securityNote = Ui.Label("", UiTheme.Small, UiTheme.Muted);
            _securityNote.Location = new Point(16, 132);
            _securityNote.AutoSize = false;
            _securityNote.Size = new Size(560, 36);
            securityGroup.Controls.Add(_securityNote);
            root.Controls.Add(securityGroup, 0, 4);

            _existsLabel = Ui.Label("", UiTheme.Small, UiTheme.Warn);
            _existsLabel.AutoSize = false;
            _existsLabel.Dock = DockStyle.Top;
            _existsLabel.Height = 21;
            _existsLabel.Margin = new Padding(0, 0, 0, 3);
            root.Controls.Add(_existsLabel, 0, 5);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = UiTheme.Bg;
            buttons.Margin = new Padding(0, 6, 0, 0);
            _cancelButton = Ui.SecondaryButton("取消");
            _cancelButton.DialogResult = DialogResult.Cancel;
            _okButton = Ui.PrimaryButton("开始压缩");
            _okButton.Click += delegate(object s, EventArgs e) { StartPack(); };
            buttons.Controls.Add(_cancelButton);
            buttons.Controls.Add(_okButton);
            root.Controls.Add(buttons, 0, 6);
            Controls.Add(root);
            AcceptButton = _okButton;
            CancelButton = _cancelButton;
        }

        private GroupBox NewGroup(string title, int height)
        {
            GroupBox g = new GroupBox();
            g.Text = title;
            g.Font = UiTheme.BodyBold;
            g.ForeColor = UiTheme.Ink;
            g.BackColor = Color.White;
            g.Size = new Size(602, height);
            return g;
        }

        private void InitializeValues()
        {
            _loading = true;
            int formatIndex = _format == "zip" ? 1 : _format == "tar" ? 2 : 0;
            _formatBox.SelectedIndex = formatIndex;
            _format = formatIndex == 1 ? "zip" : formatIndex == 2 ? "tar" : "7z";
            int level = AppSettings.ClampLevel(AppState.Settings != null ? AppState.Settings.DefaultLevel : 5);
            int idx = Array.IndexOf(Levels, level);
            _levelBox.SelectedIndex = idx < 0 ? 3 : idx;
            _folderLabel.Text = _folder;
            _sourceSummary.Text = BuildSourceSummary();
            _nameBox.Text = SuggestName() + FileTypes.ExtensionForFormat(_format);
            _loading = false;
            UpdateFormatUi(true);
            UpdateExistsLabel();
        }

        private string SuggestName()
        {
            string baseName;
            if (_sources.Length == 1)
            {
                string p = _sources[0].TrimEnd('\\');
                if (Directory.Exists(p)) baseName = Path.GetFileName(p);
                else baseName = FileTypes.GetArchiveBaseName(p);
            }
            else
            {
                string parent = Path.GetDirectoryName(_sources[0].TrimEnd('\\'));
                baseName = string.IsNullOrEmpty(parent) ? "压缩包" : Path.GetFileName(parent.TrimEnd('\\'));
                if (string.IsNullOrEmpty(baseName)) baseName = "压缩包";
                baseName += "_打包";
            }
            return SanitizeFileName(baseName);
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "压缩包";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            foreach (char c in name) sb.Append(invalid.Contains(c) ? '_' : c);
            string s = sb.ToString().Trim().TrimEnd('.');
            return s.Length == 0 ? "压缩包" : s;
        }

        private string BuildSourceSummary()
        {
            string[] names = _sources.Select(delegate(string p)
            {
                string t = p.TrimEnd('\\');
                return Path.GetFileName(t) ?? t;
            }).ToArray();
            string list = string.Join("、", names.Take(4).ToArray());
            if (names.Length > 4) list += " 等 " + names.Length + " 项";
            if (names.Length == 1 && names[0].Length < 50)
                return "将「" + names[0] + "」压缩到新压缩包：" + Path.Combine(_folder, _nameBox.Text);
            return "将 " + names.Length + " 个项目（" + list + "）压缩到：" + Path.Combine(_folder, _nameBox.Text);
        }

        private void BrowseArchive()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "选择压缩包的保存位置";
                dlg.InitialDirectory = _folder;
                dlg.FileName = _nameBox.Text;
                dlg.Filter = FormatFilter();
                dlg.OverwritePrompt = false;
                dlg.CheckPathExists = true;
                dlg.AddExtension = false;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _folder = Path.GetDirectoryName(dlg.FileName);
                _folderLabel.Text = _folder;
                _nameBox.Text = Path.GetFileName(dlg.FileName);
                UpdateSourceSummary();
                UpdateExistsLabel();
            }
        }

        private string FormatFilter()
        {
            if (_format == "zip") return "ZIP 压缩包 (*.zip)|*.zip|所有文件 (*.*)|*.*";
            if (_format == "tar") return "TAR 归档 (*.tar)|*.tar|所有文件 (*.*)|*.*";
            return "7z 压缩包 (*.7z)|*.7z|所有文件 (*.*)|*.*";
        }

        private void OnFormatChanged()
        {
            if (_loading) return;
            string oldFormat = _format;
            _format = _formatBox.SelectedIndex == 1 ? "zip" : _formatBox.SelectedIndex == 2 ? "tar" : "7z";
            if (oldFormat != _format)
            {
                string name = _nameBox.Text;
                string ext = Path.GetExtension(name).ToLowerInvariant();
                if (ext == ".7z" || ext == ".zip" || ext == ".tar")
                    name = name.Substring(0, name.Length - ext.Length);
                _nameBox.Text = name + FileTypes.ExtensionForFormat(_format);
            }
            UpdateFormatUi(false);
            UpdateExistsLabel();
        }

        private void UpdateFormatUi(bool initial)
        {
            bool is7z = _format == "7z";
            bool isZip = _format == "zip";
            bool isTar = _format == "tar";
            _formatHint.Text = is7z ? "压缩率高、功能最全" : isZip ? "任何设备几乎都能打开" : "只打包，不压缩";
            _levelBox.Enabled = !isTar;
            _solid.Enabled = is7z;
            _volumeBox.Enabled = is7z;
            if (!is7z) _volumeBox.Text = "不分卷";
            _passwordBox.Enabled = !isTar;
            _password2Box.Enabled = !isTar;
            _showPassword.Enabled = !isTar;
            OnPasswordChanged();
            if (!isZip && !is7z)
            {
                _securityNote.Text = "TAR 只负责打包，不支持密码或加密。";
            }
            else if (isZip)
            {
                _securityNote.Text = "ZIP 加密采用 AES-256，需要较新的解压工具。ZIP 不支持加密文件名。";
            }
            else
            {
                _securityNote.Text = "7z 默认使用 AES-256 加密。勾选“加密文件名”后，没有密码连目录也会被隐藏。";
            }
            UpdateSourceSummary();
        }

        private void OnPasswordChanged()
        {
            bool hasPassword = _passwordBox != null && _passwordBox.Text.Length > 0;
            if (_encryptNames == null) return;
            _encryptNames.Enabled = _format == "7z" && hasPassword;
            if (!_encryptNames.Enabled) _encryptNames.Checked = false;
        }

        private void UpdateSourceSummary()
        {
            if (_sourceSummary != null && _nameBox != null)
                _sourceSummary.Text = BuildSourceSummary();
        }

        private string BuildArchiveFullPath()
        {
            string name = _nameBox.Text.Trim();
            if (name.Length == 0) return null;
            string full;
            if (Path.IsPathRooted(name))
            {
                full = name;
            }
            else
            {
                if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    ShowInputError("文件名中包含不允许的字符。", _nameBox);
                    return null;
                }
                full = Path.Combine(_folder, name);
            }
            full = Path.GetFullPath(full);
            string ext = Path.GetExtension(full).ToLowerInvariant();
            if (ext.Length == 0)
            {
                full += FileTypes.ExtensionForFormat(_format);
                ext = FileTypes.ExtensionForFormat(_format);
            }
            string wanted = FileTypes.ExtensionForFormat(_format);
            if ((ext == ".7z" || ext == ".zip" || ext == ".tar") && ext != wanted)
            {
                ShowInputError("文件名扩展名与所选压缩格式不一致。请修改扩展名或切换格式。", _nameBox);
                return null;
            }
            return full;
        }

        private void UpdateExistsLabel()
        {
            if (_existsLabel == null || _nameBox == null || _folderLabel == null) return;
            string name = _nameBox.Text.Trim();
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                _existsLabel.Text = "";
                return;
            }
            string full;
            try
            {
                full = Path.IsPathRooted(name) ? name : Path.Combine(_folder, name);
                if (Path.GetExtension(full).Length == 0) full += FileTypes.ExtensionForFormat(_format);
                full = Path.GetFullPath(full);
            }
            catch (Exception)
            {
                _existsLabel.Text = "";
                return;
            }
            _existsLabel.Text = File.Exists(full)
                ? "该压缩包已存在：继续会向其中添加/更新本次项目，不会清空它。"
                : "";
        }

        private void ShowInputError(string message, Control focus)
        {
            if (AppState.Headless) { AppPaths.LogLine(message); return; }
            MessageBox.Show(this, message, "ZipMate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (focus != null) focus.Focus();
        }

        private void StartPack()
        {
            string full = BuildArchiveFullPath();
            if (full == null) return;
            string password = _passwordBox.Enabled ? _passwordBox.Text : "";
            if (password.Length > 0 && password != _password2Box.Text)
            {
                ShowInputError("两次输入的密码不一致。", _password2Box);
                return;
            }
            bool encryptNames = _format == "7z" && _encryptNames.Checked && password.Length > 0;
            string volumeText = _volumeBox.Enabled ? _volumeBox.Text.Trim() : "不分卷";
            string volumeSwitch = null;
            if (_format == "7z" && volumeText.Length > 0 && volumeText != "不分卷")
            {
                volumeSwitch = PathUtil.MakeVolumeSwitch(volumeText);
                if (volumeSwitch == null)
                {
                    ShowInputError("分卷大小格式不正确。请输入例如 64 MB、700 MB、1 GB，或选择“不分卷”。", _volumeBox);
                    return;
                }
            }
            string parent = Path.GetDirectoryName(full);
            try { Directory.CreateDirectory(parent); }
            catch (Exception ex)
            {
                ErrorDialog.Show(this, "无法创建保存位置", ex.Message, ex.ToString());
                return;
            }
            if (File.Exists(full))
            {
                bool go = ConfirmDialog.Ask(this, "压缩包已存在",
                    "同名压缩包已经存在。\n\n继续会向其中添加或更新本次选择的项目，而不是清空旧压缩包。",
                    "添加/更新", "取消", false);
                if (!go) return;
            }
            PackRequest request = new PackRequest();
            request.ArchivePath = full;
            request.Format = _format;
            request.Level = Levels[Math.Max(0, _levelBox.SelectedIndex)];
            request.Password = password.Length > 0 ? password : null;
            request.EncryptNames = encryptNames;
            request.Solid = _solid.Checked;
            request.VolumeSize = volumeSwitch;
            request.Sources = _sources;

            if (AppState.Settings != null)
            {
                AppState.Settings.DefaultFormat = _format;
                AppState.Settings.DefaultLevel = request.Level;
                AppState.Settings.Save();
            }
            _okButton.Enabled = false;
            _cancelButton.Enabled = false;
            Cursor = Cursors.WaitCursor;
            EngineResult result = ProgressDialog.Execute(this, "正在创建压缩包", "目标：" + full,
                delegate(IProgressReporter reporter) { return SevenZipEngine.Pack(request, reporter); });
            Cursor = Cursors.Default;
            _okButton.Enabled = true;
            _cancelButton.Enabled = true;
            if (result.Success)
            {
                CreatedArchivePath = full;
                CreatedResult = result;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            if (result.Cancelled) return;
            ErrorDialog.Show(this, "压缩失败", SevenZipEngine.FriendlyError(result), result.AllText);
        }
    }

    public class WizardDialog : Form
    {
        public string[] SelectedSources;
        public string SelectedArchive;
        private readonly string _initialDir;

        public WizardDialog(string initialDirectory)
        {
            _initialDir = Directory.Exists(initialDirectory) ? initialDirectory : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            Ui.PrepareDialog(this);
            Text = "ZipMate 快速向导";
            ClientSize = new Size(640, 476);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Color.White;
            ShowInTaskbar = true;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 100;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush b = new LinearGradientBrush(header.ClientRectangle, UiTheme.HeaderTop, UiTheme.HeaderBottom, 15F))
                    e.Graphics.FillRectangle(b, header.ClientRectangle);
            };
            PictureBox wand = new PictureBox();
            wand.Image = IconPainter.Draw("wizard", 50);
            wand.Size = new Size(50, 50);
            wand.Location = new Point(25, 25);
            wand.BackColor = Color.Transparent;
            header.Controls.Add(wand);
            Label title = Ui.Label("需要 ZipMate 帮你做什么？", UiTheme.H1, Color.White);
            title.Location = new Point(90, 22);
            header.Controls.Add(title);
            Label sub = Ui.Label("选择一个起点，几步就能完成。", UiTheme.Body, Color.FromArgb(210, 232, 255));
            sub.Location = new Point(92, 57);
            header.Controls.Add(sub);
            Controls.Add(header);

            FlowLayoutPanel body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.Location = new Point(25, 120);
            body.Size = new Size(590, 276);
            body.BackColor = Color.White;
            body.Controls.Add(MakeCard("add", "压缩文件…", "选择一个或多个文件，创建 7z / ZIP / TAR 压缩包", 0));
            body.Controls.Add(MakeCard("folder", "压缩文件夹…", "把整个文件夹打包成压缩包，也可以随后添加密码", 1));
            body.Controls.Add(MakeCard("archive", "打开压缩包…", "浏览 7z、ZIP、RAR 等压缩包，按需解压其中的项目", 2));
            Controls.Add(body);

            Label tip = Ui.Label("提示：把文件或文件夹拖到主窗口，也可以直接开始压缩。", UiTheme.Small, UiTheme.Muted);
            tip.Location = new Point(30, 402);
            Controls.Add(tip);
            Button cancel = Ui.SecondaryButton("取消");
            cancel.Location = new Point(524, 426);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            CancelButton = cancel;
        }

        private Button MakeCard(string iconKind, string title, string description, int index)
        {
            Button card = new Button();
            card.Text = title + "\r\n" + description;
            card.Image = IconPainter.Draw(iconKind, 46);
            card.ImageAlign = ContentAlignment.MiddleLeft;
            card.TextAlign = ContentAlignment.MiddleLeft;
            card.TextImageRelation = TextImageRelation.ImageBeforeText;
            card.Padding = new Padding(22, 8, 18, 8);
            card.Size = new Size(572, 80);
            card.Margin = new Padding(0, 0, 0, 9);
            card.FlatStyle = FlatStyle.Flat;
            card.FlatAppearance.BorderSize = 1;
            card.FlatAppearance.BorderColor = UiTheme.Border;
            card.FlatAppearance.MouseOverBackColor = UiTheme.AccentSoft;
            card.FlatAppearance.MouseDownBackColor = Color.FromArgb(211, 230, 255);
            card.BackColor = Color.White;
            card.ForeColor = UiTheme.Ink;
            card.Font = new Font(UiTheme.Body.FontFamily, 9.5F);
            card.Cursor = Cursors.Hand;
            card.UseVisualStyleBackColor = false;
            card.Click += delegate(object s, EventArgs e) { Choose(index); };
            return card;
        }

        private void Choose(int index)
        {
            if (index == 0)
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = "选择要压缩的文件";
                    dlg.Multiselect = true;
                    dlg.CheckFileExists = true;
                    dlg.InitialDirectory = _initialDir;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    SelectedSources = dlg.FileNames;
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            else if (index == 1)
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "选择要压缩的文件夹";
                    dlg.ShowNewFolderButton = false;
                    dlg.SelectedPath = _initialDir;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    SelectedSources = new string[] { dlg.SelectedPath };
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            else
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = "打开压缩包";
                    dlg.CheckFileExists = true;
                    dlg.InitialDirectory = _initialDir;
                    dlg.Filter = "所有支持的压缩包|*.7z;*.zip;*.zipx;*.rar;*.tar;*.gz;*.tgz;*.bz2;*.tbz2;*.xz;*.txz;*.cab;*.iso;*.wim;*.001|所有文件 (*.*)|*.*";
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    SelectedArchive = dlg.FileName;
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
        }
    }

    public class ExtractTargetDialog : Form
    {
        private TextBox _pathBox;
        private Label _error;
        public string TargetPath;

        private ExtractTargetDialog(string defaultPath)
        {
            Ui.PrepareDialog(this);
            Text = "解压到指定文件夹";
            ClientSize = new Size(560, 238);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Color.White;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.Padding = new Padding(24, 20, 24, 16);
            root.BackColor = Color.White;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label heading = Ui.Label("选择解压目标", UiTheme.H2, UiTheme.Ink);
            heading.Margin = new Padding(0, 0, 0, 6);
            root.Controls.Add(heading, 0, 0);
            Label hint = Ui.Label("压缩包内的文件会解压到这个文件夹。不存在的文件夹会自动创建。", UiTheme.Body, UiTheme.Muted);
            hint.MaximumSize = new Size(500, 0);
            hint.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(hint, 0, 1);
            TableLayoutPanel pathRow = new TableLayoutPanel();
            pathRow.ColumnCount = 2;
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.Dock = DockStyle.Top;
            pathRow.AutoSize = true;
            pathRow.BackColor = Color.White;
            _pathBox = new TextBox();
            _pathBox.Dock = DockStyle.Fill;
            _pathBox.Font = UiTheme.Body;
            _pathBox.Text = defaultPath;
            _pathBox.Margin = new Padding(0, 3, 8, 3);
            pathRow.Controls.Add(_pathBox, 0, 0);
            Button browse = Ui.SecondaryButton("浏览…");
            browse.AutoSize = false;
            browse.Size = new Size(76, 31);
            browse.Margin = new Padding(0, 0, 0, 0);
            browse.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "选择解压目标文件夹";
                    dlg.ShowNewFolderButton = true;
                    if (Directory.Exists(_pathBox.Text)) dlg.SelectedPath = _pathBox.Text;
                    if (dlg.ShowDialog(this) == DialogResult.OK) _pathBox.Text = dlg.SelectedPath;
                }
            };
            pathRow.Controls.Add(browse, 1, 0);
            root.Controls.Add(pathRow, 0, 2);
            _error = Ui.Label("", UiTheme.Small, UiTheme.Danger);
            _error.Margin = new Padding(0, 8, 0, 0);
            root.Controls.Add(_error, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = Color.White;
            Button cancel = Ui.SecondaryButton("取消");
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = Ui.PrimaryButton("开始解压");
            ok.Click += delegate(object s, EventArgs e)
            {
                string text = Environment.ExpandEnvironmentVariables(_pathBox.Text.Trim().Trim('"'));
                if (text.Length == 0)
                {
                    _error.Text = "请输入目标文件夹。";
                    return;
                }
                try
                {
                    text = Path.GetFullPath(text);
                }
                catch (Exception)
                {
                    _error.Text = "路径格式不正确。";
                    return;
                }
                if (File.Exists(text))
                {
                    _error.Text = "这个路径是一个文件，不是文件夹。";
                    return;
                }
                TargetPath = text;
                DialogResult = DialogResult.OK;
                Close();
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            root.Controls.Add(buttons, 0, 5);
            Controls.Add(root);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        public static string Ask(IWin32Window owner, string defaultPath)
        {
            if (AppState.Headless) return null;
            using (ExtractTargetDialog dialog = new ExtractTargetDialog(defaultPath))
            {
                dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.TargetPath : null;
            }
        }
    }
}
