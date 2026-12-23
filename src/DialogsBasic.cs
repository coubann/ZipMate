using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ZipMate
{
    public static class ConfirmDialog
    {
        public static bool Ask(IWin32Window owner, string title, string message, string yesText, string noText, bool danger)
        {
            if (AppState.Headless) return true;
            using (Form form = new Form())
            {
                Ui.PrepareDialog(form);
                form.Text = title;
                form.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                form.ClientSize = new Size(480, 220);
                form.MinimumSize = form.Size;
                form.MaximumSize = form.Size;
                form.BackColor = Color.White;

                TableLayoutPanel root = new TableLayoutPanel();
                root.Dock = DockStyle.Fill;
                root.ColumnCount = 1;
                root.RowCount = 2;
                root.Padding = new Padding(24, 20, 24, 16);
                root.BackColor = Color.White;
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                Label msg = Ui.Label(message, UiTheme.Body, UiTheme.Ink);
                msg.MaximumSize = new Size(430, 0);
                msg.AutoSize = true;
                root.Controls.Add(msg, 0, 0);

                FlowLayoutPanel buttons = new FlowLayoutPanel();
                buttons.FlowDirection = FlowDirection.RightToLeft;
                buttons.Dock = DockStyle.Fill;
                buttons.AutoSize = true;
                buttons.BackColor = Color.White;
                Button no = Ui.SecondaryButton(noText);
                no.DialogResult = DialogResult.Cancel;
                Button yes = Ui.PrimaryButton(yesText);
                yes.DialogResult = DialogResult.OK;
                if (danger)
                {
                    yes.BackColor = UiTheme.Danger;
                    yes.MouseEnter += delegate(object s, EventArgs e) { yes.BackColor = Color.FromArgb(176, 42, 50); };
                    yes.MouseLeave += delegate(object s, EventArgs e) { yes.BackColor = UiTheme.Danger; };
                }
                buttons.Controls.Add(no);
                buttons.Controls.Add(yes);
                root.Controls.Add(buttons, 0, 1);
                form.Controls.Add(root);
                form.CancelButton = no;
                form.AcceptButton = danger ? null : yes;
                return form.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }

    public class PasswordDialog : Form
    {
        private TextBox _password;
        private CheckBox _show;
        private Label _error;
        public string Password;

        public PasswordDialog(string archiveName, bool retry)
        {
            Ui.PrepareDialog(this);
            Text = "输入密码";
            ClientSize = new Size(470, 250);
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
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = Ui.Label("此压缩包已加密", UiTheme.H2, UiTheme.Ink);
            title.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(title, 0, 0);
            Label hint = Ui.Label("请输入用于打开“" + Ui.Ellipsize(archiveName, 44) + "”的密码。", UiTheme.Body, UiTheme.Muted);
            hint.AutoSize = true;
            hint.MaximumSize = new Size(420, 0);
            hint.Margin = new Padding(0, 0, 0, 12);
            root.Controls.Add(hint, 0, 1);

            _password = new TextBox();
            _password.Dock = DockStyle.Top;
            _password.Font = new Font(UiTheme.Body.FontFamily, 11F);
            _password.UseSystemPasswordChar = true;
            _password.Margin = new Padding(0, 0, 0, 6);
            root.Controls.Add(_password, 0, 2);

            _show = new CheckBox();
            _show.Text = "显示密码";
            _show.AutoSize = true;
            _show.BackColor = Color.White;
            _show.ForeColor = UiTheme.Muted;
            _show.Margin = new Padding(0, 0, 0, 2);
            _show.CheckedChanged += delegate(object s, EventArgs e) { _password.UseSystemPasswordChar = !_show.Checked; };
            root.Controls.Add(_show, 0, 3);

            _error = Ui.Label(retry ? "密码不正确，请重试。" : "", UiTheme.Body, UiTheme.Danger);
            _error.Margin = new Padding(0, 6, 0, 0);
            root.Controls.Add(_error, 0, 4);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = Color.White;
            Button cancel = Ui.SecondaryButton("取消");
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = Ui.PrimaryButton("确定");
            ok.Click += delegate(object s, EventArgs e)
            {
                if (_password.Text.Length == 0)
                {
                    _error.Text = "请输入密码。";
                    _password.Focus();
                    return;
                }
                Password = _password.Text;
                DialogResult = DialogResult.OK;
                Close();
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            root.Controls.Add(buttons, 0, 5);
            Controls.Add(root);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate(object s, EventArgs e) { _password.Focus(); };
        }

        public static string Ask(IWin32Window owner, string archiveName, bool retry)
        {
            if (AppState.Headless) return null;
            using (PasswordDialog d = new PasswordDialog(archiveName, retry))
            {
                if (d.ShowDialog(owner) == DialogResult.OK) return d.Password;
                return null;
            }
        }
    }

    public class ResultDialog : Form
    {
        public bool PrimaryClicked;
        private Action _primaryAction;

        private ResultDialog(string title, string message, string path, bool warning, string details,
            string primaryText, Action primaryAction)
        {
            Ui.PrepareDialog(this);
            _primaryAction = primaryAction;
            Text = title;
            BackColor = Color.White;
            StartPosition = FormStartPosition.CenterParent;
            int height = 286;
            if (!string.IsNullOrEmpty(details)) height += 125;
            ClientSize = new Size(575, height);
            MinimumSize = Size;
            MaximumSize = Size;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 2;
            root.Padding = new Padding(24, 22, 24, 16);
            root.BackColor = Color.White;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            PictureBox icon = new PictureBox();
            icon.Size = new Size(60, 60);
            icon.SizeMode = PictureBoxSizeMode.Zoom;
            icon.Image = IconPainter.Draw(warning ? "warning" : "check", 60);
            icon.Margin = new Padding(0, 0, 12, 0);
            root.Controls.Add(icon, 0, 0);

            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.ColumnCount = 1;
            content.RowCount = string.IsNullOrEmpty(details) ? 4 : 5;
            content.AutoSize = true;
            content.BackColor = Color.White;
            for (int i = 0; i < content.RowCount; i++) content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label titleLabel = Ui.Label(title, UiTheme.H1, warning ? UiTheme.Warn : UiTheme.Ink);
            titleLabel.Margin = new Padding(0, 0, 0, 8);
            content.Controls.Add(titleLabel, 0, 0);
            Label msg = Ui.Label(message, UiTheme.Body, UiTheme.Ink);
            msg.AutoSize = true;
            msg.MaximumSize = new Size(430, 0);
            msg.Margin = new Padding(0, 0, 0, 10);
            content.Controls.Add(msg, 0, 1);
            if (!string.IsNullOrEmpty(path))
            {
                Label pathLabel = Ui.Label("位置", UiTheme.Small, UiTheme.Muted);
                pathLabel.Margin = new Padding(0, 0, 0, 3);
                content.Controls.Add(pathLabel, 0, 2);
                TextBox pathBox = new TextBox();
                pathBox.Text = path;
                pathBox.ReadOnly = true;
                pathBox.Dock = DockStyle.Top;
                pathBox.BackColor = UiTheme.Bg;
                pathBox.ForeColor = UiTheme.Ink;
                pathBox.BorderStyle = BorderStyle.FixedSingle;
                pathBox.TabStop = false;
                pathBox.Margin = new Padding(0, 0, 0, 8);
                content.Controls.Add(pathBox, 0, 3);
            }
            if (!string.IsNullOrEmpty(details))
            {
                TextBox detailBox = new TextBox();
                detailBox.Text = details;
                detailBox.ReadOnly = true;
                detailBox.Multiline = true;
                detailBox.ScrollBars = ScrollBars.Vertical;
                detailBox.Dock = DockStyle.Top;
                detailBox.Height = 100;
                detailBox.Font = UiTheme.Mono;
                detailBox.BackColor = UiTheme.Bg;
                detailBox.ForeColor = UiTheme.Muted;
                detailBox.BorderStyle = BorderStyle.FixedSingle;
                detailBox.TabStop = false;
                detailBox.Margin = new Padding(0, 2, 0, 0);
                content.Controls.Add(detailBox, 0, 4);
            }
            root.Controls.Add(content, 1, 0);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = Color.White;
            buttons.Margin = new Padding(0, 14, 0, 0);
            Button close = Ui.SecondaryButton("关闭");
            close.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(close);
            if (!string.IsNullOrEmpty(primaryText))
            {
                Button primary = Ui.PrimaryButton(primaryText);
                primary.Click += delegate(object s, EventArgs e)
                {
                    PrimaryClicked = true;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                buttons.Controls.Add(primary);
                AcceptButton = primary;
            }
            root.Controls.Add(buttons, 0, 1);
            root.SetColumnSpan(buttons, 2);
            Controls.Add(root);
            CancelButton = close;
        }

        public static bool Show(IWin32Window owner, string title, string message, string path, bool warning,
            string details, string primaryText, Action primaryAction)
        {
            if (AppState.Headless) return false;
            bool clicked;
            using (ResultDialog dialog = new ResultDialog(title, message, path, warning, details, primaryText, primaryAction))
            {
                dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                dialog.ShowDialog(owner);
                clicked = dialog.PrimaryClicked;
            }
            if (clicked && primaryAction != null)
            {
                try { primaryAction(); }
                catch (Exception ex) { AppPaths.LogException("结果窗口操作", ex); }
            }
            return clicked;
        }
    }

    public class ErrorDialog : Form
    {
        private ErrorDialog(string title, string message, string details)
        {
            Ui.PrepareDialog(this);
            Text = title;
            ClientSize = new Size(700, 500);
            MinimumSize = new Size(620, 420);
            BackColor = Color.White;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 2;
            root.Padding = new Padding(24, 22, 24, 16);
            root.BackColor = Color.White;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            PictureBox icon = new PictureBox();
            icon.Size = new Size(58, 58);
            icon.SizeMode = PictureBoxSizeMode.Zoom;
            icon.Image = IconPainter.Draw("error", 58);
            icon.Margin = new Padding(0, 0, 12, 0);
            root.Controls.Add(icon, 0, 0);

            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.ColumnCount = 1;
            content.RowCount = 3;
            content.BackColor = Color.White;
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Label titleLabel = Ui.Label(title, UiTheme.H2, UiTheme.Ink);
            titleLabel.Margin = new Padding(0, 0, 0, 8);
            content.Controls.Add(titleLabel, 0, 0);
            Label msg = Ui.Label(message, UiTheme.Body, UiTheme.Ink);
            msg.AutoSize = true;
            msg.MaximumSize = new Size(530, 0);
            msg.Margin = new Padding(0, 0, 0, 12);
            content.Controls.Add(msg, 0, 1);
            TextBox detailsBox = new TextBox();
            detailsBox.Text = details ?? "";
            detailsBox.ReadOnly = true;
            detailsBox.Multiline = true;
            detailsBox.ScrollBars = ScrollBars.Both;
            detailsBox.WordWrap = false;
            detailsBox.Dock = DockStyle.Fill;
            detailsBox.Font = UiTheme.Mono;
            detailsBox.BackColor = UiTheme.Bg;
            detailsBox.ForeColor = UiTheme.Muted;
            detailsBox.BorderStyle = BorderStyle.FixedSingle;
            content.Controls.Add(detailsBox, 0, 2);
            root.Controls.Add(content, 1, 0);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = Color.White;
            buttons.Margin = new Padding(0, 14, 0, 0);
            Button close = Ui.PrimaryButton("关闭");
            close.DialogResult = DialogResult.OK;
            Button copy = Ui.SecondaryButton("复制错误信息");
            copy.Click += delegate(object s, EventArgs e)
            {
                try { Clipboard.SetText(message + "\r\n\r\n" + (details ?? "")); }
                catch (Exception) { }
            };
            buttons.Controls.Add(close);
            buttons.Controls.Add(copy);
            root.Controls.Add(buttons, 0, 1);
            root.SetColumnSpan(buttons, 2);
            Controls.Add(root);
            AcceptButton = close;
            CancelButton = close;
        }

        public static void Show(IWin32Window owner, string title, string message, string details)
        {
            AppPaths.LogLine(title + ": " + message + "\r\n" + (details ?? ""));
            if (AppState.Headless) return;
            using (ErrorDialog dialog = new ErrorDialog(title, message, details))
            {
                dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                dialog.ShowDialog(owner);
            }
        }
    }

    public class InfoDialog : Form
    {
        private InfoDialog(string title, string subtitle, List<KeyValuePair<string, string>> rows)
        {
            Ui.PrepareDialog(this);
            Text = title;
            ClientSize = new Size(680, 540);
            MinimumSize = new Size(560, 400);
            BackColor = Color.White;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.Padding = new Padding(24, 20, 24, 16);
            root.BackColor = Color.White;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label titleLabel = Ui.Label(title, UiTheme.H1, UiTheme.Ink);
            titleLabel.Margin = new Padding(0, 0, 0, 4);
            root.Controls.Add(titleLabel, 0, 0);
            Label sub = Ui.Label(subtitle, UiTheme.Body, UiTheme.Muted);
            sub.Margin = new Padding(0, 0, 0, 12);
            root.Controls.Add(sub, 0, 1);

            ListView list = new ListView();
            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.BackColor = Color.White;
            list.ForeColor = UiTheme.Ink;
            list.Font = UiTheme.Body;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("属性", 155);
            list.Columns.Add("值", 460);
            list.Dock = DockStyle.Fill;
            foreach (KeyValuePair<string, string> row in rows)
            {
                ListViewItem item = new ListViewItem(row.Key);
                item.SubItems.Add(row.Value);
                item.ToolTipText = row.Value;
                list.Items.Add(item);
            }
            list.HandleCreated += delegate(object s, EventArgs e) { Ui.ApplyExplorerTheme(list); };
            root.Controls.Add(list, 0, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.Margin = new Padding(0, 12, 0, 0);
            buttons.BackColor = Color.White;
            Button close = Ui.PrimaryButton("关闭");
            close.DialogResult = DialogResult.OK;
            Button copy = Ui.SecondaryButton("复制全部");
            copy.Click += delegate(object s, EventArgs e)
            {
                try
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (KeyValuePair<string, string> row in rows) sb.AppendLine(row.Key + "：" + row.Value);
                    Clipboard.SetText(sb.ToString());
                }
                catch (Exception) { }
            };
            buttons.Controls.Add(close);
            buttons.Controls.Add(copy);
            root.Controls.Add(buttons, 0, 3);
            Controls.Add(root);
            AcceptButton = close;
            CancelButton = close;
        }

        public static void Show(IWin32Window owner, string title, string subtitle, List<KeyValuePair<string, string>> rows)
        {
            if (AppState.Headless) return;
            using (InfoDialog dialog = new InfoDialog(title, subtitle, rows))
            {
                dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                dialog.ShowDialog(owner);
            }
        }
    }

    public class SettingsDialog : Form
    {
        public bool Saved;
        private ComboBox _format;
        private ComboBox _level;
        private CheckBox _showResult;
        private CheckBox _confirmDelete;
        private CheckBox _cleanTemp;
        private AppSettings _settings;

        private SettingsDialog(AppSettings settings)
        {
            _settings = settings;
            Ui.PrepareDialog(this);
            Text = "ZipMate 设置";
            ClientSize = new Size(550, 420);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Color.White;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 8;
            root.Padding = new Padding(26, 22, 26, 16);
            root.BackColor = Color.White;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 7; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Label heading = Ui.Label("默认操作", UiTheme.H2, UiTheme.Ink);
            heading.Margin = new Padding(0, 0, 0, 14);
            root.Controls.Add(heading, 0, 0);
            root.SetColumnSpan(heading, 2);

            root.Controls.Add(Ui.Label("默认压缩格式", UiTheme.Body, UiTheme.Ink), 0, 1);
            _format = new ComboBox();
            _format.DropDownStyle = ComboBoxStyle.DropDownList;
            _format.Items.AddRange(new object[] { "7z — 高压缩率、功能完整", "ZIP — 兼容性最好", "TAR — 仅打包，不压缩" });
            _format.Dock = DockStyle.Top;
            _format.SelectedIndex = settings.DefaultFormat == "zip" ? 1 : settings.DefaultFormat == "tar" ? 2 : 0;
            root.Controls.Add(_format, 1, 1);

            root.Controls.Add(Ui.Label("默认压缩级别", UiTheme.Body, UiTheme.Ink), 0, 2);
            _level = new ComboBox();
            _level.DropDownStyle = ComboBoxStyle.DropDownList;
            _level.Items.AddRange(new object[] { "仅存储 (0)", "最快 (1)", "较快 (3)", "标准 (5)", "较大 (7)", "极限 (9)" });
            int[] levels = { 0, 1, 3, 5, 7, 9 };
            _level.SelectedIndex = Array.IndexOf(levels, AppSettings.ClampLevel(settings.DefaultLevel));
            if (_level.SelectedIndex < 0) _level.SelectedIndex = 3;
            _level.Dock = DockStyle.Top;
            _level.Margin = new Padding(3, 6, 3, 8);
            _format.Margin = new Padding(3, 6, 3, 8);
            root.Controls.Add(_level, 1, 2);

            _showResult = new CheckBox();
            _showResult.Text = "解压或测试完成后显示结果窗口";
            _showResult.Checked = settings.ShowResult;
            _showResult.AutoSize = true;
            _showResult.BackColor = Color.White;
            _showResult.Margin = new Padding(0, 14, 0, 4);
            root.Controls.Add(_showResult, 0, 3);
            root.SetColumnSpan(_showResult, 2);

            _confirmDelete = new CheckBox();
            _confirmDelete.Text = "删除压缩包内项目前询问确认（文件系统删除始终确认）";
            _confirmDelete.Checked = settings.ConfirmDelete;
            _confirmDelete.AutoSize = true;
            _confirmDelete.BackColor = Color.White;
            _confirmDelete.Margin = new Padding(0, 4, 0, 4);
            root.Controls.Add(_confirmDelete, 0, 4);
            root.SetColumnSpan(_confirmDelete, 2);

            _cleanTemp = new CheckBox();
            _cleanTemp.Text = "退出时清理“查看”功能产生的临时文件";
            _cleanTemp.Checked = settings.CleanTempOnExit;
            _cleanTemp.AutoSize = true;
            _cleanTemp.BackColor = Color.White;
            _cleanTemp.Margin = new Padding(0, 4, 0, 4);
            root.Controls.Add(_cleanTemp, 0, 5);
            root.SetColumnSpan(_cleanTemp, 2);

            Label note = Ui.Label("设置保存在 " + AppPaths.SettingsFile + "\r\nZIP 加密使用 AES-256；7z 支持加密文件名。", UiTheme.Small, UiTheme.Muted);
            note.MaximumSize = new Size(490, 0);
            note.Margin = new Padding(0, 18, 0, 0);
            root.Controls.Add(note, 0, 6);
            root.SetColumnSpan(note, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.AutoSize = true;
            buttons.BackColor = Color.White;
            Button cancel = Ui.SecondaryButton("取消");
            cancel.DialogResult = DialogResult.Cancel;
            Button save = Ui.PrimaryButton("保存设置");
            save.Click += delegate(object s, EventArgs e)
            {
                _settings.DefaultFormat = _format.SelectedIndex == 1 ? "zip" : _format.SelectedIndex == 2 ? "tar" : "7z";
                _settings.DefaultLevel = levels[Math.Max(0, _level.SelectedIndex)];
                _settings.ShowResult = _showResult.Checked;
                _settings.ConfirmDelete = _confirmDelete.Checked;
                _settings.CleanTempOnExit = _cleanTemp.Checked;
                _settings.Save();
                Saved = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(save);
            root.Controls.Add(buttons, 0, 7);
            root.SetColumnSpan(buttons, 2);
            Controls.Add(root);
            AcceptButton = save;
            CancelButton = cancel;
        }

        public static bool Edit(IWin32Window owner, AppSettings settings)
        {
            if (AppState.Headless) return false;
            using (SettingsDialog dialog = new SettingsDialog(settings))
            {
                dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                dialog.ShowDialog(owner);
                return dialog.Saved;
            }
        }
    }

    public class AboutDialog : Form
    {
        private AboutDialog()
        {
            Ui.PrepareDialog(this);
            Text = "关于 ZipMate";
            ClientSize = new Size(640, 560);
            MinimumSize = Size;
            MaximumSize = Size;
            BackColor = Color.White;
            StartPosition = FormStartPosition.CenterParent;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 108;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush b = new LinearGradientBrush(header.ClientRectangle,
                    UiTheme.HeaderTop, UiTheme.HeaderBottom, 15F))
                    e.Graphics.FillRectangle(b, header.ClientRectangle);
            };
            try
            {
                PictureBox logo = new PictureBox();
                logo.Image = Icon.ExtractAssociatedIcon(AppPaths.ExePath).ToBitmap();
                logo.Size = new Size(58, 58);
                logo.Location = new Point(24, 25);
                logo.SizeMode = PictureBoxSizeMode.Zoom;
                logo.BackColor = Color.Transparent;
                header.Controls.Add(logo);
            }
            catch (Exception) { }
            Label name = Ui.Label("ZipMate 压缩管家", UiTheme.H1, Color.White);
            name.Location = new Point(98, 22);
            header.Controls.Add(name);
            Label ver = Ui.Label("版本 " + AppInfo.Version + "  ·  7-Zip " + AppInfo.EngineVersion + " 完整内核", UiTheme.Body, Color.FromArgb(216, 234, 255));
            ver.Location = new Point(100, 58);
            header.Controls.Add(ver);

            Label intro = Ui.Label("把 7-Zip 的强劲压缩与解压能力，装进一个更顺手、更完整的桌面体验。", UiTheme.Body, UiTheme.Ink);
            intro.Location = new Point(28, 131);
            intro.AutoSize = true;
            Controls.Add(intro);

            string[] features =
            {
                "7-Zip 26.06 内核：支持 7z、ZIP、RAR/RAR5、TAR 等 30+ 格式",
                "WinRAR 风格工作流：工具栏、地址栏、目录树、压缩包内浏览",
                "右键菜单与打开关联：解压、测试、查看信息、RAR/7z/ZIP 快捷打开",
                "7z AES-256 加密（可加密文件名）、分卷与固实压缩",
                "原生桌面程序，绿色免安装，无需 .NET 或 Python 运行时"
            };
            int yy = 170;
            foreach (string feature in features)
            {
                Label dot = Ui.Label("●", new Font(UiTheme.Body.FontFamily, 7F), UiTheme.Teal);
                dot.Location = new Point(30, yy + 2);
                Controls.Add(dot);
                Label line = Ui.Label(feature, UiTheme.Body, UiTheme.Ink);
                Size measured = TextRenderer.MeasureText(feature, UiTheme.Body, new Size(555, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                line.AutoSize = false;
                line.Size = new Size(555, Math.Max(22, measured.Height + 2));
                line.Location = new Point(50, yy);
                Controls.Add(line);
                yy += line.Height + 6;
            }

            Label note = Ui.Label(
                "本软件使用 7-Zip 引擎与原创界面，与 RARLAB / WinRAR 或 7-Zip 官方没有隶属关系。\r\n" +
                "未使用 WinRAR 的专有代码、图标或商标素材；7-Zip 引擎遵循其随附的开源许可。",
                UiTheme.Small, UiTheme.Muted);
            Size noteSize = TextRenderer.MeasureText(note.Text, UiTheme.Small, new Size(580, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            note.AutoSize = false;
            note.Size = new Size(580, Math.Max(36, noteSize.Height + 2));
            note.Location = new Point(28, yy + 10);
            Controls.Add(note);
            int belowNote = note.Bottom + 8;

            LinkLabel site = new LinkLabel();
            site.Text = "访问 7-Zip 项目主页";
            site.AutoSize = true;
            site.Location = new Point(28, belowNote);
            site.Font = UiTheme.Body;
            site.LinkColor = UiTheme.Accent;
            site.LinkClicked += delegate(object s, LinkLabelLinkClickedEventArgs e)
            {
                try { Process.Start(new ProcessStartInfo(AppInfo.Website) { UseShellExecute = true }); }
                catch (Exception) { }
            };
            Controls.Add(site);

            int buttonsY = Math.Max(510, site.Bottom + 12);
            Button license = Ui.SecondaryButton("查看 7-Zip 许可");
            license.Location = new Point(29, buttonsY);
            license.Click += delegate(object s, EventArgs e)
            {
                try
                {
                    if (File.Exists(AppPaths.LicenseFile)) Ui.StartFile(AppPaths.LicenseFile);
                    else ErrorDialog.Show(this, "找不到许可文件", "许可文件应位于 LICENSES\\7-Zip-License.txt。", AppPaths.LicenseFile);
                }
                catch (Exception ex) { ErrorDialog.Show(this, "无法打开许可文件", ex.Message, ex.ToString()); }
            };
            Controls.Add(license);
            Button close = Ui.PrimaryButton("关闭");
            close.Location = new Point(524, buttonsY);
            close.DialogResult = DialogResult.OK;
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
        }

        public static new void Show(IWin32Window owner)
        {
            if (AppState.Headless) return;
            using (AboutDialog dialog = new AboutDialog())
            {
                dialog.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                dialog.ShowDialog(owner);
            }
        }
    }
}
