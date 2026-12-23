using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ZipMate
{
    public partial class MainForm : Form
    {
        private AppSettings _settings;
        private Location _location;
        private ArchiveListing _archiveListing;
        private string _archivePassword;
        private List<ArchiveItem> _viewItems = new List<ArchiveItem>();
        private readonly List<Location> _history = new List<Location>();
        private int _historyIndex = -1;
        private bool _syncingTree;
        private bool _navigating;
        private bool _initialized;
        private bool _startWizard;
        private string _initialPath;

        private ImageList _icons;
        private ImageList _listIcons;
        private readonly Dictionary<string, int> _iconIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly ToolTip _tips = new ToolTip();
        private int _hoverRow = -1;
        private TreeNode _hoverNode;
        private int _sortColumn = 0;
        private bool _sortAscending = true;
        private int _findPosition = -1;

        private MenuStrip _menu;
        private ToolStripMenuItem _miRecent;
        private ToolStripMenuItem _miFavorites;
        private ToolStripMenuItem _miCloseArchive;
        private ToolStripMenuItem _miAddSelected;
        private ToolStripMenuItem _miDelete;
        private ToolStripMenuItem _miUp;
        private ToolStripMenuItem _miExtractTo;
        private ToolStripMenuItem _miExtractHere;
        private ToolStripMenuItem _miTest;
        private ToolStripMenuItem _miInstallShell;
        private ToolStripMenuItem _miUninstallShell;

        private Panel _headerPanel;
        private LinkLabel _shellLink;
        private Button _btnAdd;
        private Button _btnExtractTo;
        private Button _btnExtractHere;
        private Button _btnTest;
        private Button _btnView;
        private Button _btnDelete;
        private Button _btnFind;
        private Button _btnWizard;
        private Button _btnInfo;
        private Button _btnBack;
        private Button _btnForward;
        private Button _btnUp;
        private Button _btnGo;
        private Button _btnRefreshSmall;
        private TextBox _addressBox;
        private Panel _findPanel;
        private TextBox _findBox;
        private Label _findCount;
        private Button _btnFindPrev;
        private Button _btnFindNext;
        private Button _btnFindClose;
        private TreeView _tree;
        private TreeNode _computerNode;
        private SplitContainer _split;
        private Panel _headerListPanel;
        private PictureBox _headerIcon;
        private Label _headerTitle;
        private Label _headerSub;
        private ListView _list;
        private Label _emptyLabel;
        private StatusStrip _statusStrip;
        private ToolStripStatusLabel _statusLeft;
        private ToolStripStatusLabel _statusEngine;
        private ToolStripStatusLabel _statusShell;
        private ContextMenuStrip _listMenu;
        private ToolStripMenuItem _ctxOpen;
        private ToolStripMenuItem _ctxExtract;
        private ToolStripMenuItem _ctxAdd;
        private ToolStripMenuItem _ctxLocate;
        private ToolStripMenuItem _ctxCopy;
        private ToolStripMenuItem _ctxDelete;
        private ToolStripMenuItem _ctxInfo;

        private static readonly string[] ColumnNames =
        {
            "名称", "大小", "已压缩", "压缩率", "类型", "修改日期", "CRC32", "加密"
        };
        private static readonly int[] ColumnWidths = { 300, 78, 78, 56, 110, 128, 80, 48 };

        public MainForm()
        {
            _settings = AppState.Settings ?? AppSettings.Load();
            AppState.Settings = _settings;
            Ui.Prepare(this);
            BackColor = CodexTheme.Bg;
            ForeColor = CodexTheme.Text;
            Font = CodexTheme.Body;
            Text = AppInfo.DisplayName;
            ClientSize = new Size(1320, 840);
            MinimumSize = new Size(1120, 720);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            AllowDrop = true;
            HandleCreated += delegate(object s, EventArgs e) { Native.UseDarkTitleBar(Handle); };

            BuildIcons();
            BuildMenu();
            BuildBody();
            BuildListMenu();
            WireEvents();
            UpdateShellIndicators();
        }

        public void SetInitialPath(string path)
        {
            _initialPath = path;
        }

        public void SetStartWizard(bool wizard)
        {
            _startWizard = wizard;
        }

        private static string EllipsizePath(string path, int max)
        {
            return Ui.Ellipsize(path ?? "", max);
        }

        private static string EscapeMenu(string text)
        {
            return (text ?? "").Replace("&", "&&");
        }

        private void BuildIcons()
        {
            _icons = new ImageList();
            _icons.ColorDepth = ColorDepth.Depth32Bit;
            _icons.ImageSize = new Size(20, 20);
            _listIcons = new ImageList();
            _listIcons.ColorDepth = ColorDepth.Depth32Bit;
            _listIcons.ImageSize = new Size(22, 36);
            string[] kinds =
            {
                "folder", "archive", "home", "computer", "drive", "file_text", "file_image",
                "file_audio", "file_video", "file_pdf", "file_doc", "file_sheet", "file_code",
                "file_exe", "file_generic"
            };
            foreach (string kind in kinds)
            {
                _iconIndex[kind] = _icons.Images.Count;
                _icons.Images.Add(kind, CodexIconPainter.Draw(kind, 20));
                Bitmap rowImage = new Bitmap(22, 36, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(rowImage))
                using (Bitmap mark = CodexIconPainter.Draw(kind, 20))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawImage(mark, 1, 8, 20, 20);
                }
                _listIcons.Images.Add(kind, rowImage);
            }
        }

        private int IconForFile(string name, bool isDirectory)
        {
            string key = FileTypes.IconKey(name, isDirectory);
            int index;
            if (_iconIndex.TryGetValue(key, out index)) return index;
            return _iconIndex["file_generic"];
        }

        private ToolStripMenuItem MakeMenuItem(string text, EventHandler handler, Keys shortcut)
        {
            ToolStripMenuItem m = new ToolStripMenuItem(text);
            if (shortcut != Keys.None) m.ShortcutKeys = shortcut;
            if (handler != null) m.Click += handler;
            return m;
        }

        private void BuildMenu()
        {
            _menu = new MenuStrip();
            _menu.Dock = DockStyle.Fill;
            _menu.BackColor = CodexTheme.Bg;
            _menu.ForeColor = CodexTheme.Text;
            _menu.Font = CodexTheme.Body;
            _menu.Padding = new Padding(10, 6, 0, 2);
            _menu.Renderer = CodexTheme.MenuRenderer();
            _menu.RenderMode = ToolStripRenderMode.Professional;

            ToolStripMenuItem file = new ToolStripMenuItem("文件(&F)");
            file.DropDownItems.Add(MakeMenuItem("打开压缩包…", delegate(object s, EventArgs e) { OpenArchiveDialog(); }, Keys.Control | Keys.O));
            file.DropDownItems.Add(MakeMenuItem("打开文件夹…", delegate(object s, EventArgs e) { OpenFolderDialog(); }, Keys.Control | Keys.Shift | Keys.O));
            file.DropDownItems.Add(MakeMenuItem("新建压缩包…", delegate(object s, EventArgs e) { OpenWizard(); }, Keys.Control | Keys.N));
            file.DropDownItems.Add(new ToolStripSeparator());
            _miRecent = new ToolStripMenuItem("最近打开");
            _miRecent.DropDownOpening += delegate(object s, EventArgs e) { PopulateRecentMenu(); };
            file.DropDownItems.Add(_miRecent);
            file.DropDownItems.Add(new ToolStripSeparator());
            _miCloseArchive = MakeMenuItem("关闭压缩包", delegate(object s, EventArgs e) { CloseCurrentArchive(); }, Keys.None);
            file.DropDownItems.Add(_miCloseArchive);
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(MakeMenuItem("退出", delegate(object s, EventArgs e) { Close(); }, Keys.None));

            ToolStripMenuItem edit = new ToolStripMenuItem("编辑(&E)");
            edit.DropDownItems.Add(MakeMenuItem("全选", delegate(object s, EventArgs e) { SelectAllItems(); }, Keys.None));
            edit.DropDownItems.Add(MakeMenuItem("取消选择", delegate(object s, EventArgs e) { ClearSelection(); }, Keys.None));
            edit.DropDownItems.Add(new ToolStripSeparator());
            _miAddSelected = MakeMenuItem("添加到压缩包…", delegate(object s, EventArgs e) { AddFromSelectionOrPrompt(); }, Keys.None);
            edit.DropDownItems.Add(_miAddSelected);
            _miDelete = MakeMenuItem("删除所选", delegate(object s, EventArgs e) { DeleteSelected(); }, Keys.None);
            _miDelete.ShortcutKeyDisplayString = "Delete";
            edit.DropDownItems.Add(_miDelete);

            ToolStripMenuItem view = new ToolStripMenuItem("查看(&V)");
            view.DropDownItems.Add(MakeMenuItem("刷新", delegate(object s, EventArgs e) { RefreshView(); }, Keys.F5));
            view.DropDownItems.Add(MakeMenuItem("查找文件名", delegate(object s, EventArgs e) { ShowFindPanel(); }, Keys.Control | Keys.F));
            view.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem back = MakeMenuItem("后退", delegate(object s, EventArgs e) { GoBack(); }, Keys.Alt | Keys.Left);
            back.ShortcutKeyDisplayString = "Alt+←";
            back.ShortcutKeys = Keys.None;
            view.DropDownItems.Add(back);
            ToolStripMenuItem forward = MakeMenuItem("前进", delegate(object s, EventArgs e) { GoForward(); }, Keys.None);
            forward.ShortcutKeyDisplayString = "Alt+→";
            view.DropDownItems.Add(forward);
            _miUp = MakeMenuItem("上一级", delegate(object s, EventArgs e) { GoUp(); }, Keys.None);
            _miUp.ShortcutKeyDisplayString = "Backspace";
            view.DropDownItems.Add(_miUp);
            view.DropDownItems.Add(new ToolStripSeparator());
            _miExtractTo = MakeMenuItem("解压到…", delegate(object s, EventArgs e) { BeginExtract(true, true); }, Keys.None);
            _miExtractHere = MakeMenuItem("解压到当前文件夹", delegate(object s, EventArgs e) { BeginExtract(false, true); }, Keys.None);
            _miTest = MakeMenuItem("测试压缩包", delegate(object s, EventArgs e) { TestCurrentArchive(); }, Keys.None);
            view.DropDownItems.Add(_miExtractTo);
            view.DropDownItems.Add(_miExtractHere);
            view.DropDownItems.Add(_miTest);

            ToolStripMenuItem fav = new ToolStripMenuItem("收藏夹(&A)");
            fav.DropDownItems.Add(MakeMenuItem("添加当前位置到收藏夹", delegate(object s, EventArgs e) { AddFavorite(); }, Keys.None));
            fav.DropDownItems.Add(MakeMenuItem("从收藏夹移除当前位置", delegate(object s, EventArgs e) { RemoveFavorite(); }, Keys.None));
            fav.DropDownItems.Add(new ToolStripSeparator());
            _miFavorites = new ToolStripMenuItem("收藏的位置");
            _miFavorites.DropDownOpening += delegate(object s, EventArgs e) { PopulateFavoritesMenu(); };
            fav.DropDownItems.Add(_miFavorites);

            ToolStripMenuItem tools = new ToolStripMenuItem("工具(&T)");
            _miInstallShell = MakeMenuItem("安装 / 修复右键菜单与压缩包关联", delegate(object s, EventArgs e) { InstallShell(true); }, Keys.None);
            _miUninstallShell = MakeMenuItem("卸载右键菜单与压缩包关联", delegate(object s, EventArgs e) { UninstallShell(true); }, Keys.None);
            tools.DropDownItems.Add(_miInstallShell);
            tools.DropDownItems.Add(_miUninstallShell);
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add(MakeMenuItem("设置…", delegate(object s, EventArgs e) { OpenSettings(); }, Keys.None));
            tools.DropDownItems.Add(MakeMenuItem("检查 7-Zip 引擎", delegate(object s, EventArgs e) { CheckEngine(); }, Keys.None));
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add(MakeMenuItem("打开程序目录", delegate(object s, EventArgs e) { Ui.OpenInExplorer(AppPaths.ExeDir); }, Keys.None));
            tools.DropDownItems.Add(MakeMenuItem("打开引擎目录", delegate(object s, EventArgs e) { Ui.OpenInExplorer(Path.Combine(AppPaths.ExeDir, "engine")); }, Keys.None));

            ToolStripMenuItem help = new ToolStripMenuItem("帮助(&H)");
            help.DropDownItems.Add(MakeMenuItem("使用说明", delegate(object s, EventArgs e) { OpenReadme(); }, Keys.F1));
            help.DropDownItems.Add(MakeMenuItem("7-Zip 许可", delegate(object s, EventArgs e) { OpenLicense(); }, Keys.None));
            help.DropDownItems.Add(new ToolStripSeparator());
            help.DropDownItems.Add(MakeMenuItem("关于 ZipMate", delegate(object s, EventArgs e) { AboutDialog.Show(this); }, Keys.None));

            _menu.Items.Add(file);
            _menu.Items.Add(edit);
            _menu.Items.Add(view);
            _menu.Items.Add(fav);
            _menu.Items.Add(tools);
            _menu.Items.Add(help);
            ApplyMenuForeColor(_menu.Items);
        }

        private void ApplyMenuForeColor(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                item.ForeColor = CodexTheme.Text;
                ToolStripMenuItem menuItem = item as ToolStripMenuItem;
                if (menuItem != null) ApplyMenuForeColor(menuItem.DropDownItems);
            }
        }

        private void BuildBody()
        {
            BackColor = CodexTheme.Bg;
            ForeColor = CodexTheme.Text;
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = CodexTheme.Bg;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 252F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.Controls.Add(BuildSidebar(), 0, 0);
            root.Controls.Add(BuildMainArea(), 1, 0);
            Controls.Add(root);
            MainMenuStrip = _menu;
        }

        private Control BuildSidebar()
        {
            Panel side = new Panel();
            side.Dock = DockStyle.Fill;
            side.BackColor = CodexTheme.Sidebar;
            side.Margin = new Padding(0);
            side.Padding = new Padding(0);
            side.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(CodexTheme.BorderSoft))
                    e.Graphics.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height);
            };

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.BackColor = CodexTheme.Sidebar;
            layout.ColumnCount = 1;
            layout.RowCount = 5;
            layout.Padding = new Padding(16, 16, 16, 12);
            layout.Margin = new Padding(0);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            TableLayoutPanel brand = new TableLayoutPanel();
            brand.Dock = DockStyle.Top;
            brand.AutoSize = true;
            brand.BackColor = CodexTheme.Sidebar;
            brand.ColumnCount = 2;
            brand.RowCount = 1;
            brand.Margin = new Padding(0, 3, 0, 14);
            brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38F));
            brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            PictureBox logo = new PictureBox();
            logo.Size = new Size(28, 28);
            logo.Image = CodexIconPainter.AppMark(28);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = CodexTheme.Sidebar;
            logo.Margin = new Padding(0, 2, 10, 0);
            brand.Controls.Add(logo, 0, 0);
            FlowLayoutPanel brandText = new FlowLayoutPanel();
            brandText.AutoSize = true;
            brandText.FlowDirection = FlowDirection.TopDown;
            brandText.WrapContents = false;
            brandText.BackColor = CodexTheme.Sidebar;
            brandText.Margin = new Padding(0);
            brandText.Padding = new Padding(0);
            brandText.Controls.Add(CodexTheme.Label("ZipMate", CodexTheme.Brand, CodexTheme.Text));
            Label ver = CodexTheme.Label("压缩工作台  ·  v" + AppInfo.Version, CodexTheme.Small, CodexTheme.TextMuted);
            ver.Margin = new Padding(1, 0, 0, 0);
            brandText.Controls.Add(ver);
            brand.Controls.Add(brandText, 1, 0);
            layout.Controls.Add(brand, 0, 0);

            _btnWizard = CodexTheme.Button("＋ 新建压缩任务", true);
            _btnWizard.AutoSize = false;
            _btnWizard.Height = 36;
            _btnWizard.Dock = DockStyle.Fill;
            _btnWizard.TextAlign = ContentAlignment.MiddleCenter;
            _btnWizard.Margin = new Padding(0);
            _btnWizard.Click += delegate(object s, EventArgs e) { OpenWizard(); };
            _tips.SetToolTip(_btnWizard, "压缩文件、压缩文件夹或打开压缩包");
            layout.Controls.Add(_btnWizard, 0, 1);

            Label section = CodexTheme.Label("工作区", CodexTheme.Section, CodexTheme.TextMuted);
            section.Margin = new Padding(2, 20, 0, 6);
            layout.Controls.Add(section, 0, 2);

            _tree = new TreeView();
            _tree.Dock = DockStyle.Fill;
            _tree.BorderStyle = BorderStyle.None;
            _tree.BackColor = CodexTheme.Sidebar;
            _tree.ForeColor = CodexTheme.Text;
            _tree.Font = CodexTheme.Body;
            _tree.FullRowSelect = true;
            _tree.HideSelection = false;
            _tree.ShowLines = false;
            _tree.ShowRootLines = false;
            _tree.ShowPlusMinus = false;
            _tree.ShowNodeToolTips = true;
            _tree.ItemHeight = 32;
            _tree.Indent = 14;
            _tree.ImageList = _icons;
            _tree.DrawMode = TreeViewDrawMode.OwnerDrawAll;
            _tree.DrawNode += DrawTreeNode;
            _tree.MouseMove += delegate(object s, MouseEventArgs e)
            {
                TreeNode hit = _tree.GetNodeAt(e.Location);
                if (hit != _hoverNode)
                {
                    _hoverNode = hit;
                    _tree.Invalidate();
                }
            };
            _tree.MouseLeave += delegate(object s, EventArgs e)
            {
                if (_hoverNode != null) { _hoverNode = null; _tree.Invalidate(); }
            };
            layout.Controls.Add(_tree, 0, 3);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.AutoSize = false;
            footer.Height = 35;
            footer.BackColor = CodexTheme.Sidebar;
            footer.Margin = new Padding(0);
            footer.Padding = new Padding(0, 10, 0, 0);
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(CodexTheme.BorderSoft))
                    e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
            };
            _shellLink = new LinkLabel();
            Ui.StyleLink(_shellLink, "", delegate(object s, LinkLabelLinkClickedEventArgs e) { OnShellLinkClicked(); });
            _shellLink.AutoSize = false;
            _shellLink.Dock = DockStyle.Fill;
            _shellLink.Height = 24;
            _shellLink.Font = CodexTheme.Small;
            _shellLink.LinkColor = Color.FromArgb(153, 197, 176);
            _shellLink.VisitedLinkColor = _shellLink.LinkColor;
            _shellLink.ActiveLinkColor = Color.White;
            _shellLink.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.Add(_shellLink);
            layout.Controls.Add(footer, 0, 4);

            side.Controls.Add(layout);
            return side;
        }

        private void DrawTreeNode(object sender, DrawTreeNodeEventArgs e)
        {
            e.DrawDefault = false;
            bool selected = (e.State & TreeNodeStates.Selected) == TreeNodeStates.Selected;
            Rectangle row = new Rectangle(0, e.Bounds.Top, _tree.ClientSize.Width, e.Bounds.Height);
            Color bg = selected ? CodexTheme.RowSelected : (e.Node == _hoverNode ? CodexTheme.SurfaceHover : CodexTheme.Sidebar);
            using (SolidBrush fill = new SolidBrush(bg)) e.Graphics.FillRectangle(fill, row);
            bool root = string.IsNullOrEmpty(e.Node.Tag as string);
            int ix = Math.Max(2, e.Bounds.Left + 4);
            int iy = e.Bounds.Top + Math.Max(0, (e.Bounds.Height - 20) / 2);
            if (e.Node.ImageIndex >= 0 && e.Node.ImageIndex < _icons.Images.Count)
                e.Graphics.DrawImage(_icons.Images[e.Node.ImageIndex], ix, iy, 20, 20);
            Font font = root ? CodexTheme.Section : CodexTheme.Body;
            Color color = root ? CodexTheme.TextMuted : CodexTheme.Text;
            Rectangle textRect = new Rectangle(ix + 28, e.Bounds.Top,
                Math.Max(20, _tree.ClientSize.Width - ix - 34), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Node.Text, font, textRect, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private Control BuildMainArea()
        {
            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.BackColor = CodexTheme.Bg;
            main.ColumnCount = 1;
            main.RowCount = 4;
            main.Margin = new Padding(0);
            main.Padding = new Padding(0);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            TableLayoutPanel topbar = new TableLayoutPanel();
            topbar.Dock = DockStyle.Fill;
            topbar.AutoSize = true;
            topbar.BackColor = CodexTheme.Bg;
            topbar.ColumnCount = 2;
            topbar.RowCount = 1;
            topbar.Padding = new Padding(8, 6, 18, 4);
            topbar.Margin = new Padding(0);
            topbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            topbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topbar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _menu.Dock = DockStyle.Fill;
            _menu.Margin = new Padding(0);
            topbar.Controls.Add(_menu, 0, 0);
            _btnFind = CodexTheme.SearchPill("搜索当前列表…    Ctrl F", delegate(object s, EventArgs e) { ShowFindPanel(); });
            _btnFind.Anchor = AnchorStyles.Right;
            _btnFind.Margin = new Padding(0, 3, 0, 0);
            _tips.SetToolTip(_btnFind, "在当前列表中按文件名查找  (Ctrl+F)");
            topbar.Controls.Add(_btnFind, 1, 0);
            main.Controls.Add(topbar, 0, 0);

            _findPanel = BuildFindPanel();
            main.Controls.Add(_findPanel, 0, 1);
            main.Controls.Add(BuildContent(), 0, 2);
            main.Controls.Add(BuildStatusStrip(), 0, 3);
            return main;
        }

        private Control BuildHero()
        {
            TableLayoutPanel hero = new TableLayoutPanel();
            hero.Dock = DockStyle.Top;
            hero.AutoSize = true;
            hero.BackColor = CodexTheme.Bg;
            hero.ColumnCount = 2;
            hero.RowCount = 4;
            hero.Margin = new Padding(0, 0, 0, 12);
            hero.Padding = new Padding(0);
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44F));
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 4; i++) hero.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _headerIcon = new PictureBox();
            _headerIcon.Size = new Size(34, 34);
            _headerIcon.SizeMode = PictureBoxSizeMode.Zoom;
            _headerIcon.BackColor = CodexTheme.Bg;
            _headerIcon.Margin = new Padding(0, 3, 10, 0);
            _headerIcon.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            hero.Controls.Add(_headerIcon, 0, 0);
            hero.SetRowSpan(_headerIcon, 2);

            _headerTitle = new Label();
            _headerTitle.AutoSize = false;
            _headerTitle.Dock = DockStyle.Fill;
            _headerTitle.Height = 42;
            _headerTitle.AutoEllipsis = true;
            _headerTitle.Font = CodexTheme.H1;
            _headerTitle.ForeColor = CodexTheme.Text;
            _headerTitle.BackColor = CodexTheme.Bg;
            _headerTitle.UseMnemonic = false;
            _headerTitle.TextAlign = ContentAlignment.MiddleLeft;
            _headerTitle.Margin = new Padding(0);
            hero.Controls.Add(_headerTitle, 1, 0);
            _headerSub = new Label();
            _headerSub.AutoSize = false;
            _headerSub.Dock = DockStyle.Fill;
            _headerSub.Height = 25;
            _headerSub.AutoEllipsis = true;
            _headerSub.Font = CodexTheme.Body;
            _headerSub.ForeColor = CodexTheme.TextSecondary;
            _headerSub.BackColor = CodexTheme.Bg;
            _headerSub.UseMnemonic = false;
            _headerSub.TextAlign = ContentAlignment.MiddleLeft;
            _headerSub.Margin = new Padding(0, 0, 0, 4);
            hero.Controls.Add(_headerSub, 1, 1);

            Control nav = BuildNavigationBar();
            hero.Controls.Add(nav, 0, 2);
            hero.SetColumnSpan(nav, 2);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.AutoSize = true;
            actions.WrapContents = false;
            actions.BackColor = CodexTheme.Bg;
            actions.Margin = new Padding(0, 10, 0, 0);
            actions.Padding = new Padding(0);
            _btnAdd = CodexTheme.Button("＋ 压缩…", true);
            _btnAdd.Click += delegate(object s, EventArgs e) { AddFromSelectionOrPrompt(); };
            _btnExtractTo = CodexTheme.Button("↓ 解压到…", true);
            _btnExtractTo.Click += delegate(object s, EventArgs e) { BeginExtract(true, true); };
            _btnExtractHere = CodexTheme.Button("↓ 解压到当前", false);
            _btnExtractHere.Click += delegate(object s, EventArgs e) { BeginExtract(false, true); };
            _btnTest = CodexTheme.Button("测试", false);
            _btnTest.Click += delegate(object s, EventArgs e) { TestCurrentArchive(); };
            _btnView = CodexTheme.Button("查看", false);
            _btnView.Click += delegate(object s, EventArgs e) { OpenSelected(); };
            _btnDelete = CodexTheme.Button("删除", false);
            _btnDelete.Click += delegate(object s, EventArgs e) { DeleteSelected(); };
            _btnInfo = CodexTheme.Button("信息", false);
            _btnInfo.Click += delegate(object s, EventArgs e) { ShowInfo(); };
            _tips.SetToolTip(_btnAdd, "将选中的文件或文件夹压缩为 7z、ZIP 或 TAR");
            _tips.SetToolTip(_btnExtractTo, "选择目标文件夹并解压选中项目；未选择时解压全部");
            _tips.SetToolTip(_btnExtractHere, "解压到压缩包所在的文件夹");
            _tips.SetToolTip(_btnTest, "使用 7-Zip 校验压缩包的完整性");
            _tips.SetToolTip(_btnView, "打开所选项目；压缩包内文件会先提取到临时目录");
            _tips.SetToolTip(_btnDelete, "删除所选项目（磁盘文件移到回收站）");
            _tips.SetToolTip(_btnInfo, "查看压缩包或所选项目的详细信息");
            actions.Controls.Add(_btnAdd);
            actions.Controls.Add(_btnExtractTo);
            actions.Controls.Add(_btnExtractHere);
            actions.Controls.Add(_btnTest);
            actions.Controls.Add(_btnView);
            actions.Controls.Add(_btnDelete);
            actions.Controls.Add(_btnInfo);
            hero.Controls.Add(actions, 0, 3);
            hero.SetColumnSpan(actions, 2);
            return hero;
        }

        private Button MakeNavButton(string glyph, string tip, EventHandler click)
        {
            Button b = CodexTheme.Button(glyph, false);
            b.AutoSize = false;
            b.Size = new Size(32, 31);
            b.Padding = new Padding(0);
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.Font = new Font(CodexTheme.Body.FontFamily, 11F);
            b.Margin = new Padding(0, 2, 6, 2);
            _tips.SetToolTip(b, tip);
            if (click != null) b.Click += click;
            return b;
        }

        private Control BuildNavigationBar()
        {
            TableLayoutPanel nav = new TableLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.AutoSize = true;
            nav.BackColor = CodexTheme.Bg;
            nav.ColumnCount = 5;
            nav.RowCount = 1;
            nav.Margin = new Padding(0, 9, 0, 2);
            nav.Padding = new Padding(0);
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            _btnBack = MakeNavButton("←", "后退  (Alt+←)", delegate(object s, EventArgs e) { GoBack(); });
            _btnForward = MakeNavButton("→", "前进  (Alt+→)", delegate(object s, EventArgs e) { GoForward(); });
            _btnUp = MakeNavButton("↑", "上一级  (Backspace)", delegate(object s, EventArgs e) { GoUp(); });
            _btnForward.Margin = new Padding(0, 2, 6, 2);
            _btnUp.Margin = new Padding(0, 2, 8, 2);
            nav.Controls.Add(_btnBack, 0, 0);
            nav.Controls.Add(_btnForward, 1, 0);
            nav.Controls.Add(_btnUp, 2, 0);

            Panel pathWrap = new Panel();
            pathWrap.Dock = DockStyle.Fill;
            pathWrap.BackColor = CodexTheme.SurfaceAlt;
            pathWrap.Margin = new Padding(0, 2, 8, 2);
            pathWrap.Padding = new Padding(12, 5, 10, 4);
            pathWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(CodexTheme.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, pathWrap.Width - 1, pathWrap.Height - 1);
            };
            _addressBox = new TextBox();
            _addressBox.BorderStyle = BorderStyle.None;
            _addressBox.Dock = DockStyle.Fill;
            _addressBox.BackColor = CodexTheme.SurfaceAlt;
            _addressBox.ForeColor = CodexTheme.Text;
            _addressBox.Font = CodexTheme.Body;
            _addressBox.AutoCompleteMode = AutoCompleteMode.None;
            pathWrap.Controls.Add(_addressBox);
            nav.Controls.Add(pathWrap, 3, 0);
            _btnGo = CodexTheme.SmallButton("转到");
            _btnGo.AutoSize = false;
            _btnGo.Size = new Size(64, 31);
            _btnGo.Padding = new Padding(0);
            _btnGo.TextAlign = ContentAlignment.MiddleCenter;
            _btnGo.Margin = new Padding(0, 2, 0, 2);
            _btnGo.Click += delegate(object s, EventArgs e) { NavigateFromAddress(); };
            nav.Controls.Add(_btnGo, 4, 0);
            return nav;
        }

        private Control BuildContent()
        {
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = CodexTheme.Bg;
            content.Margin = new Padding(0);
            content.Padding = new Padding(26, 8, 26, 10);

            TableLayoutPanel stack = new TableLayoutPanel();
            stack.Dock = DockStyle.Fill;
            stack.BackColor = CodexTheme.Bg;
            stack.ColumnCount = 1;
            stack.RowCount = 2;
            stack.Margin = new Padding(0);
            stack.Padding = new Padding(0);
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            stack.Controls.Add(BuildHero(), 0, 0);

            Panel listCard = new Panel();
            listCard.Dock = DockStyle.Fill;
            listCard.BackColor = CodexTheme.Surface;
            listCard.Margin = new Padding(0);
            listCard.Padding = new Padding(1);
            listCard.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(CodexTheme.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, listCard.Width - 1, listCard.Height - 1);
            };
            Panel listArea = new Panel();
            listArea.Dock = DockStyle.Fill;
            listArea.BackColor = CodexTheme.Surface;
            listArea.Margin = new Padding(0);
            listCard.Controls.Add(listArea);

            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HideSelection = false;
            _list.MultiSelect = true;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = CodexTheme.Surface;
            _list.ForeColor = CodexTheme.Text;
            _list.Font = CodexTheme.Body;
            _list.SmallImageList = _listIcons;
            _list.ShowItemToolTips = true;
            _list.Activation = ItemActivation.Standard;
            _list.LabelEdit = false;
            _list.UseCompatibleStateImageBehavior = false;
            _list.HeaderStyle = ColumnHeaderStyle.Clickable;
            _list.OwnerDraw = true;
            _list.DrawColumnHeader += DrawListColumnHeader;
            _list.DrawItem += DrawListItem;
            _list.DrawSubItem += DrawListSubItem;
            _list.MouseMove += delegate(object s, MouseEventArgs e)
            {
                ListViewItem hit = _list.GetItemAt(e.X, e.Y);
                int next = hit == null ? -1 : hit.Index;
                if (next != _hoverRow)
                {
                    int old = _hoverRow;
                    _hoverRow = next;
                    if (old >= 0 && old < _list.Items.Count) _list.Invalidate(_list.GetItemRect(old));
                    if (next >= 0) _list.Invalidate(_list.GetItemRect(next));
                }
            };
            _list.MouseLeave += delegate(object s, EventArgs e)
            {
                if (_hoverRow != -1)
                {
                    int old = _hoverRow;
                    _hoverRow = -1;
                    if (old < _list.Items.Count) _list.Invalidate(_list.GetItemRect(old));
                }
            };
            _list.Resize += delegate(object s, EventArgs e) { AdjustListColumns(); CenterEmptyLabel(); };
            for (int i = 0; i < ColumnNames.Length; i++)
                _list.Columns.Add(ColumnNames[i], ColumnWidths[i]);
            listArea.Controls.Add(_list);
            _emptyLabel = new Label();
            _emptyLabel.AutoSize = true;
            _emptyLabel.BackColor = CodexTheme.Surface;
            _emptyLabel.ForeColor = CodexTheme.TextMuted;
            _emptyLabel.Font = CodexTheme.Body;
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.Visible = false;
            listArea.Controls.Add(_emptyLabel);
            _emptyLabel.BringToFront();
            stack.Controls.Add(listCard, 0, 1);
            content.Controls.Add(stack);
            AdjustListColumns();
            return content;
        }

        private void AdjustListColumns()
        {
            if (_list == null || _list.Columns.Count < ColumnNames.Length) return;
            int other = 0;
            for (int i = 1; i < _list.Columns.Count; i++) other += _list.Columns[i].Width;
            int nameWidth = Math.Max(230, _list.ClientSize.Width - other - 6);
            if (_list.Columns[0].Width != nameWidth) _list.Columns[0].Width = nameWidth;
        }

        private void DrawListColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            e.DrawDefault = false;
            using (SolidBrush bg = new SolidBrush(CodexTheme.Surface)) e.Graphics.FillRectangle(bg, e.Bounds);
            using (Pen line = new Pen(CodexTheme.BorderSoft))
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            int left = e.ColumnIndex == 0 ? e.Bounds.Left + 44 : e.Bounds.Left + 12;
            Rectangle textRect = new Rectangle(left, e.Bounds.Top, Math.Max(10, e.Bounds.Right - left - 8), e.Bounds.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, CodexTheme.Small, textRect, CodexTheme.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private void DrawListItem(object sender, DrawListViewItemEventArgs e)
        {
            e.DrawDefault = false;
            Color bg = e.Item.Selected ? CodexTheme.RowSelected
                : (e.Item.Index == _hoverRow ? CodexTheme.RowHover : CodexTheme.Surface);
            using (SolidBrush fill = new SolidBrush(bg)) e.Graphics.FillRectangle(fill, e.Bounds);
            if (e.Item.Selected)
            {
                using (SolidBrush accent = new SolidBrush(CodexTheme.Accent))
                    e.Graphics.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top + 8, 2, Math.Max(2, e.Bounds.Height - 16));
            }
            using (Pen line = new Pen(CodexTheme.BorderSoft))
                e.Graphics.DrawLine(line, e.Bounds.Left + 12, e.Bounds.Bottom - 1, e.Bounds.Right - 12, e.Bounds.Bottom - 1);
        }

        private void DrawListSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            e.DrawDefault = false;
            if (e.ColumnIndex == 0)
            {
                if (_list.SmallImageList != null && e.Item.ImageIndex >= 0 && e.Item.ImageIndex < _list.SmallImageList.Images.Count)
                {
                    Image icon = _list.SmallImageList.Images[e.Item.ImageIndex];
                    e.Graphics.DrawImage(icon, e.Bounds.Left + 10, e.Bounds.Top + Math.Max(0, (e.Bounds.Height - icon.Height) / 2), icon.Width, icon.Height);
                }
                Rectangle nameRect = new Rectangle(e.Bounds.Left + 42, e.Bounds.Top, Math.Max(20, e.Bounds.Width - 48), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, CodexTheme.Body, nameRect, CodexTheme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return;
            }
            Font font = CodexTheme.Mono;
            Color color = CodexTheme.TextSecondary;
            if (e.ColumnIndex == 4) { font = CodexTheme.Body; color = CodexTheme.TextMuted; }
            else if (e.ColumnIndex == 7) { color = e.SubItem.Text.Length > 0 ? CodexTheme.Accent : CodexTheme.TextMuted; }
            else if (e.ColumnIndex == 5 || e.ColumnIndex == 6) font = CodexTheme.Mono;
            else if (e.ColumnIndex == 1 || e.ColumnIndex == 2 || e.ColumnIndex == 3) color = CodexTheme.TextSecondary;
            Rectangle cell = new Rectangle(e.Bounds.Left + 12, e.Bounds.Top, Math.Max(10, e.Bounds.Width - 16), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, cell, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private Panel BuildFindPanel()
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.AutoSize = true;
            panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            panel.BackColor = Color.FromArgb(18, 18, 19);
            panel.Visible = false;
            panel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(CodexTheme.BorderSoft))
                    e.Graphics.DrawLine(p, 0, panel.Height - 1, panel.Width, panel.Height - 1);
            };
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.AutoSize = true;
            flow.BackColor = Color.FromArgb(18, 18, 19);
            flow.Padding = new Padding(26, 8, 20, 8);
            flow.WrapContents = false;
            Label label = CodexTheme.Label("查找文件名", CodexTheme.Small, CodexTheme.TextSecondary);
            label.Margin = new Padding(0, 8, 10, 0);
            flow.Controls.Add(label);
            _findBox = new TextBox();
            _findBox.Width = 280;
            _findBox.BorderStyle = BorderStyle.FixedSingle;
            _findBox.BackColor = CodexTheme.Surface;
            _findBox.ForeColor = CodexTheme.Text;
            _findBox.Font = CodexTheme.Body;
            _findBox.Margin = new Padding(0, 3, 8, 0);
            flow.Controls.Add(_findBox);
            _btnFindPrev = CodexTheme.SmallButton("上一个");
            _btnFindPrev.Margin = new Padding(0, 1, 5, 0);
            _btnFindPrev.Click += delegate(object s, EventArgs e) { FindNext(false); };
            flow.Controls.Add(_btnFindPrev);
            _btnFindNext = CodexTheme.SmallButton("下一个");
            _btnFindNext.Margin = new Padding(0, 1, 8, 0);
            _btnFindNext.Click += delegate(object s, EventArgs e) { FindNext(true); };
            flow.Controls.Add(_btnFindNext);
            _findCount = CodexTheme.Label("", CodexTheme.Small, CodexTheme.TextMuted);
            _findCount.Margin = new Padding(0, 8, 4, 0);
            flow.Controls.Add(_findCount);
            _btnFindClose = CodexTheme.SmallButton("关闭");
            _btnFindClose.Margin = new Padding(0, 1, 0, 0);
            _btnFindClose.Click += delegate(object s, EventArgs e) { HideFindPanel(); };
            flow.Controls.Add(_btnFindClose);
            panel.Controls.Add(flow);
            return panel;
        }

        private Control BuildStatusStrip()
        {
            _statusStrip = new StatusStrip();
            _statusStrip.Dock = DockStyle.Fill;
            _statusStrip.SizingGrip = false;
            _statusStrip.BackColor = CodexTheme.Bg;
            _statusStrip.ForeColor = CodexTheme.TextMuted;
            _statusStrip.Font = CodexTheme.Small;
            _statusStrip.Padding = new Padding(20, 2, 18, 3);
            _statusLeft = new ToolStripStatusLabel();
            _statusLeft.Spring = true;
            _statusLeft.TextAlign = ContentAlignment.MiddleLeft;
            _statusLeft.ForeColor = CodexTheme.TextMuted;
            _statusLeft.Font = CodexTheme.Small;
            _statusEngine = new ToolStripStatusLabel("7-Zip " + AppInfo.EngineVersion + " 内核");
            _statusEngine.ForeColor = CodexTheme.TextMuted;
            _statusEngine.Padding = new Padding(8, 0, 6, 0);
            _statusShell = new ToolStripStatusLabel("菜单与关联：未启用");
            _statusShell.ForeColor = CodexTheme.TextMuted;
            _statusShell.Padding = new Padding(6, 0, 0, 0);
            _statusStrip.Items.Add(_statusLeft);
            _statusStrip.Items.Add(_statusEngine);
            _statusStrip.Items.Add(_statusShell);
            return _statusStrip;
        }

        private void BuildBodyLegacy()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 7;
            root.BackColor = UiTheme.Bg;
            root.Padding = new Padding(0);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(_menu, 0, 0);
            root.Controls.Add(BuildHeader(), 0, 1);
            root.Controls.Add(BuildToolbar(), 0, 2);
            root.Controls.Add(BuildAddressBand(), 0, 3);
            _findPanel = BuildFindPanel();
            root.Controls.Add(_findPanel, 0, 4);
            root.Controls.Add(BuildContent(), 0, 5);
            root.Controls.Add(BuildStatusStrip(), 0, 6);
            Controls.Add(root);
            MainMenuStrip = _menu;
        }

        private Control BuildHeader()
        {
            _headerPanel = new Panel();
            _headerPanel.Dock = DockStyle.Fill;
            _headerPanel.Margin = new Padding(0);
            _headerPanel.BackColor = UiTheme.HeaderTop;
            Ui.SetDoubleBuffered(_headerPanel);
            _headerPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (LinearGradientBrush b = new LinearGradientBrush(_headerPanel.ClientRectangle,
                    UiTheme.HeaderTop, UiTheme.HeaderBottom, 12F))
                    g.FillRectangle(b, _headerPanel.ClientRectangle);
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                    g.FillEllipse(glow, _headerPanel.Width - 360, -150, 480, 330);
                using (Pen p = new Pen(Color.FromArgb(35, 255, 255, 255), 1f))
                    g.DrawLine(p, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
                RectangleF pill = new RectangleF(526, 17, 150, 25);
                using (GraphicsPath path = RoundedRect(pill, 11.5f))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(44, 255, 255, 255)))
                    g.FillPath(bg, path);
                using (SolidBrush fg = new SolidBrush(Color.FromArgb(220, 237, 255)))
                using (Font pillFont = new Font(UiTheme.Body.FontFamily, 8.25F, FontStyle.Regular))
                    TextRenderer.DrawText(g, "7-Zip " + AppInfo.EngineVersion + " 引擎", pillFont,
                        Rectangle.Round(pill), fg.Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            PictureBox logo = new PictureBox();
            try
            {
                logo.Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap();
            }
            catch (Exception)
            {
            }
            logo.Size = new Size(36, 36);
            logo.Location = new Point(17, 11);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Color.Transparent;
            _headerPanel.Controls.Add(logo);

            Label brand = Ui.Label("ZipMate", UiTheme.Brand, Color.White);
            brand.Location = new Point(62, 7);
            _headerPanel.Controls.Add(brand);
            Label tagline = Ui.Label("压缩管家 · 顺手的压缩包工作台", UiTheme.Body, Color.FromArgb(214, 233, 255));
            tagline.Location = new Point(226, 15);
            _headerPanel.Controls.Add(tagline);
            Label dot = Ui.Label("·", UiTheme.BodyBold, Color.FromArgb(147, 197, 255));
            dot.Location = new Point(212, 13);
            _headerPanel.Controls.Add(dot);

            _shellLink = new LinkLabel();
            Ui.StyleLink(_shellLink, "", delegate(object s, LinkLabelLinkClickedEventArgs e) { OnShellLinkClicked(); });
            _shellLink.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _shellLink.Location = new Point(880, 19);
            _headerPanel.Controls.Add(_shellLink);
            _headerPanel.Resize += delegate(object s, EventArgs e) { PositionShellLink(); };
            return _headerPanel;
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void PositionShellLink()
        {
            if (_headerPanel == null || _shellLink == null) return;
            int x = _headerPanel.Width - _shellLink.Width - 22;
            if (x < 500) x = 500;
            _shellLink.Location = new Point(x, 19);
        }

        private Control BuildToolbar()
        {
            Panel wrap = new Panel();
            wrap.Dock = DockStyle.Fill;
            wrap.Margin = new Padding(0);
            wrap.BackColor = Color.White;
            wrap.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiTheme.BorderSoft))
                    e.Graphics.DrawLine(p, 0, wrap.Height - 1, wrap.Width, wrap.Height - 1);
            };
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Fill;
            bar.BackColor = Color.White;
            bar.Padding = new Padding(10, 3, 8, 2);
            bar.WrapContents = false;
            bar.AutoScroll = true;
            bar.FlowDirection = FlowDirection.LeftToRight;

            _btnAdd = Ui.ToolbarButton("添加", "add", delegate(object s, EventArgs e) { AddFromSelectionOrPrompt(); });
            _btnExtractTo = Ui.ToolbarButton("解压到", "extract_to", delegate(object s, EventArgs e) { BeginExtract(true, true); });
            _btnExtractHere = Ui.ToolbarButton("解压到当前", "extract_here", delegate(object s, EventArgs e) { BeginExtract(false, true); });
            _btnTest = Ui.ToolbarButton("测试", "test", delegate(object s, EventArgs e) { TestCurrentArchive(); });
            _btnView = Ui.ToolbarButton("查看", "view", delegate(object s, EventArgs e) { OpenSelected(); });
            _btnDelete = Ui.ToolbarButton("删除", "delete", delegate(object s, EventArgs e) { DeleteSelected(); });
            _btnFind = Ui.ToolbarButton("查找", "find", delegate(object s, EventArgs e) { ShowFindPanel(); });
            _btnWizard = Ui.ToolbarButton("向导", "wizard", delegate(object s, EventArgs e) { OpenWizard(); });
            _btnInfo = Ui.ToolbarButton("信息", "info", delegate(object s, EventArgs e) { ShowInfo(); });
            _tips.SetToolTip(_btnAdd, "将选中的文件或文件夹压缩为 7z、ZIP 或 TAR");
            _tips.SetToolTip(_btnExtractTo, "选择目标文件夹，解压选中项目（未选择时解压全部）");
            _tips.SetToolTip(_btnExtractHere, "解压到压缩包所在的文件夹");
            _tips.SetToolTip(_btnTest, "使用 7-Zip 校验压缩包的完整性");
            _tips.SetToolTip(_btnView, "打开所选文件；压缩包内的文件会先解压到临时目录");
            _tips.SetToolTip(_btnDelete, "删除所选项目（磁盘文件移到回收站）");
            _tips.SetToolTip(_btnFind, "在当前列表中按文件名查找  (Ctrl+F)");
            _tips.SetToolTip(_btnWizard, "快速压缩文件、压缩文件夹或打开压缩包");
            _tips.SetToolTip(_btnInfo, "查看压缩包或所选项目的详细信息");

            bar.Controls.Add(_btnAdd);
            bar.Controls.Add(_btnExtractTo);
            bar.Controls.Add(_btnExtractHere);
            bar.Controls.Add(MakeToolbarSeparator());
            bar.Controls.Add(_btnTest);
            bar.Controls.Add(_btnView);
            bar.Controls.Add(_btnDelete);
            bar.Controls.Add(_btnFind);
            bar.Controls.Add(MakeToolbarSeparator());
            bar.Controls.Add(_btnWizard);
            bar.Controls.Add(_btnInfo);
            wrap.Controls.Add(bar);
            return wrap;
        }

        private Control MakeToolbarSeparator()
        {
            Panel p = new Panel();
            p.BackColor = UiTheme.BorderSoft;
            p.Size = new Size(1, 44);
            p.Margin = new Padding(7, 12, 7, 6);
            return p;
        }

        private Control BuildAddressBand()
        {
            TableLayoutPanel band = new TableLayoutPanel();
            band.Dock = DockStyle.Fill;
            band.ColumnCount = 5;
            band.RowCount = 1;
            band.Padding = new Padding(12, 6, 12, 6);
            band.BackColor = UiTheme.Bg;
            band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            band.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _btnBack = Ui.IconButton("back", "后退  (Alt+←)", delegate(object s, EventArgs e) { GoBack(); }, 32);
            _btnForward = Ui.IconButton("forward", "前进  (Alt+→)", delegate(object s, EventArgs e) { GoForward(); }, 32);
            _btnUp = Ui.IconButton("up", "上一级  (Backspace)", delegate(object s, EventArgs e) { GoUp(); }, 32);
            _btnBack.Margin = new Padding(0, 0, 2, 0);
            _btnForward.Margin = new Padding(0, 0, 2, 0);
            _btnUp.Margin = new Padding(0, 0, 7, 0);
            band.Controls.Add(_btnBack, 0, 0);
            band.Controls.Add(_btnForward, 1, 0);
            band.Controls.Add(_btnUp, 2, 0);

            Panel pathWrap = new Panel();
            pathWrap.Dock = DockStyle.Fill;
            pathWrap.BackColor = Color.White;
            pathWrap.Margin = new Padding(0, 1, 8, 1);
            pathWrap.Padding = new Padding(8, 4, 8, 3);
            pathWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiTheme.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, pathWrap.Width - 1, pathWrap.Height - 1);
            };
            _addressBox = new TextBox();
            _addressBox.BorderStyle = BorderStyle.None;
            _addressBox.Dock = DockStyle.Fill;
            _addressBox.BackColor = Color.White;
            _addressBox.ForeColor = UiTheme.Ink;
            _addressBox.Font = new Font(UiTheme.Body.FontFamily, 10F);
            _addressBox.AutoCompleteMode = AutoCompleteMode.None;
            pathWrap.Controls.Add(_addressBox);
            band.Controls.Add(pathWrap, 3, 0);

            _btnGo = Ui.SecondaryButton("转到");
            _btnGo.AutoSize = false;
            _btnGo.Size = new Size(64, 31);
            _btnGo.Margin = new Padding(0, 1, 0, 1);
            _btnGo.Click += delegate(object s, EventArgs e) { NavigateFromAddress(); };
            band.Controls.Add(_btnGo, 4, 0);
            return band;
        }

        private Panel BuildFindPanelLegacy()
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.AutoSize = true;
            panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            panel.BackColor = Color.FromArgb(255, 249, 235);
            panel.Visible = false;
            panel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(238, 219, 178)))
                    e.Graphics.DrawLine(p, 0, panel.Height - 1, panel.Width, panel.Height - 1);
            };
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.AutoSize = true;
            flow.BackColor = Color.Transparent;
            flow.Padding = new Padding(14, 6, 12, 5);
            flow.WrapContents = false;
            Label label = Ui.Label("查找文件名", UiTheme.Body, UiTheme.Ink);
            label.Margin = new Padding(0, 6, 8, 0);
            flow.Controls.Add(label);
            _findBox = new TextBox();
            _findBox.Width = 250;
            _findBox.Font = UiTheme.Body;
            _findBox.Margin = new Padding(0, 3, 6, 0);
            flow.Controls.Add(_findBox);
            _btnFindPrev = Ui.SmallButton("上一个");
            _btnFindPrev.Margin = new Padding(0, 1, 3, 0);
            _btnFindPrev.Click += delegate(object s, EventArgs e) { FindNext(false); };
            flow.Controls.Add(_btnFindPrev);
            _btnFindNext = Ui.SmallButton("下一个");
            _btnFindNext.Margin = new Padding(0, 1, 8, 0);
            _btnFindNext.Click += delegate(object s, EventArgs e) { FindNext(true); };
            flow.Controls.Add(_btnFindNext);
            _findCount = Ui.Label("", UiTheme.Small, UiTheme.Muted);
            _findCount.Margin = new Padding(0, 7, 4, 0);
            _findCount.AutoSize = true;
            flow.Controls.Add(_findCount);
            _btnFindClose = Ui.SmallButton("关闭");
            _btnFindClose.Margin = new Padding(0, 1, 0, 0);
            _btnFindClose.Click += delegate(object s, EventArgs e) { HideFindPanel(); };
            flow.Controls.Add(_btnFindClose);
            panel.Controls.Add(flow);
            return panel;
        }

        private Control BuildContentLegacy()
        {
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.Margin = new Padding(0);
            content.Padding = new Padding(10, 7, 10, 7);
            content.BackColor = UiTheme.Bg;

            SplitContainer split = new SplitContainer();
            _split = split;
            split.Dock = DockStyle.Fill;
            split.FixedPanel = FixedPanel.Panel1;
            split.SplitterWidth = 4;
            split.BackColor = UiTheme.BorderSoft;
            split.Panel1.BackColor = Color.FromArgb(249, 251, 255);
            split.Panel2.BackColor = Color.White;
            content.Controls.Add(split);

            TableLayoutPanel nav = new TableLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.ColumnCount = 1;
            nav.RowCount = 2;
            nav.Padding = new Padding(10, 10, 4, 6);
            nav.BackColor = Color.FromArgb(249, 251, 255);
            nav.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            nav.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Label navTitle = Ui.Label("导航", UiTheme.BodyBold, UiTheme.Ink);
            navTitle.Margin = new Padding(4, 2, 0, 9);
            nav.Controls.Add(navTitle, 0, 0);
            _tree = new TreeView();
            _tree.Dock = DockStyle.Fill;
            _tree.BorderStyle = BorderStyle.None;
            _tree.BackColor = Color.FromArgb(249, 251, 255);
            _tree.ForeColor = UiTheme.Ink;
            _tree.Font = UiTheme.Body;
            _tree.FullRowSelect = true;
            _tree.HideSelection = false;
            _tree.ShowLines = false;
            _tree.ShowRootLines = true;
            _tree.ShowPlusMinus = true;
            _tree.ShowNodeToolTips = true;
            _tree.ItemHeight = 27;
            _tree.Indent = 16;
            _tree.ImageList = _icons;
            _tree.HandleCreated += delegate(object s, EventArgs e) { Ui.ApplyExplorerTheme(_tree); };
            nav.Controls.Add(_tree, 0, 1);
            split.Panel1.Controls.Add(nav);

            TableLayoutPanel listRoot = new TableLayoutPanel();
            listRoot.Dock = DockStyle.Fill;
            listRoot.ColumnCount = 1;
            listRoot.RowCount = 2;
            listRoot.BackColor = Color.White;
            listRoot.Padding = new Padding(0);
            listRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F));
            listRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            split.Panel2.Controls.Add(listRoot);

            _headerListPanel = new Panel();
            _headerListPanel.Dock = DockStyle.Fill;
            _headerListPanel.Margin = new Padding(0);
            _headerListPanel.BackColor = Color.White;
            _headerListPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiTheme.BorderSoft))
                    e.Graphics.DrawLine(p, 0, _headerListPanel.Height - 1, _headerListPanel.Width, _headerListPanel.Height - 1);
            };
            _headerIcon = new PictureBox();
            _headerIcon.Size = new Size(32, 32);
            _headerIcon.Location = new Point(16, 11);
            _headerIcon.SizeMode = PictureBoxSizeMode.Zoom;
            _headerIcon.BackColor = Color.White;
            _headerListPanel.Controls.Add(_headerIcon);
            _headerTitle = Ui.Label("", UiTheme.H2, UiTheme.Ink);
            _headerTitle.Location = new Point(58, 7);
            _headerTitle.AutoEllipsis = true;
            _headerTitle.AutoSize = false;
            _headerTitle.Height = 26;
            _headerTitle.Width = 420;
            _headerTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _headerListPanel.Controls.Add(_headerTitle);
            _headerSub = Ui.Label("", UiTheme.Body, UiTheme.Muted);
            _headerSub.Location = new Point(59, 31);
            _headerSub.AutoEllipsis = true;
            _headerSub.AutoSize = false;
            _headerSub.Height = 21;
            _headerSub.Width = 480;
            _headerSub.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _headerListPanel.Controls.Add(_headerSub);
            _btnRefreshSmall = Ui.IconButton("refresh", "刷新  (F5)", delegate(object s, EventArgs e) { RefreshView(); }, 30);
            _btnRefreshSmall.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRefreshSmall.Location = new Point(500, 10);
            _headerListPanel.Controls.Add(_btnRefreshSmall);
            _headerListPanel.Resize += delegate(object s, EventArgs e)
            {
                int right = _headerListPanel.Width - 44;
                _btnRefreshSmall.Location = new Point(Math.Max(80, right), 11);
                _headerTitle.Width = Math.Max(100, _headerListPanel.Width - 122);
                _headerSub.Width = Math.Max(100, _headerListPanel.Width - 122);
            };
            listRoot.Controls.Add(_headerListPanel, 0, 0);

            Panel listArea = new Panel();
            listArea.Dock = DockStyle.Fill;
            listArea.Margin = new Padding(0);
            listArea.BackColor = Color.White;
            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HideSelection = false;
            _list.MultiSelect = true;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Color.White;
            _list.ForeColor = UiTheme.Ink;
            _list.Font = UiTheme.Body;
            _list.SmallImageList = _icons;
            _list.ShowItemToolTips = true;
            _list.Activation = ItemActivation.Standard;
            _list.LabelEdit = false;
            _list.UseCompatibleStateImageBehavior = false;
            _list.HeaderStyle = ColumnHeaderStyle.Clickable;
            _list.HandleCreated += delegate(object s, EventArgs e) { Ui.ApplyExplorerTheme(_list); };
            for (int i = 0; i < ColumnNames.Length; i++)
                _list.Columns.Add(ColumnNames[i], ColumnWidths[i]);
            listArea.Controls.Add(_list);
            _emptyLabel = new Label();
            _emptyLabel.AutoSize = true;
            _emptyLabel.BackColor = Color.White;
            _emptyLabel.ForeColor = UiTheme.Subtle;
            _emptyLabel.Font = new Font(UiTheme.Body.FontFamily, 10F);
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.Visible = false;
            listArea.Controls.Add(_emptyLabel);
            _emptyLabel.BringToFront();
            _list.Resize += delegate(object s, EventArgs e) { CenterEmptyLabel(); };
            listRoot.Controls.Add(listArea, 0, 1);
            return content;
        }

        private void ConfigureSplit()
        {
            if (_split == null || !_split.IsHandleCreated) return;
            int width = _split.Width;
            if (width < 300) return;
            int distance = 226;
            if (distance > width - 40) distance = Math.Max(100, width / 4);
            _split.SplitterDistance = distance;
            _split.Panel1MinSize = 170;
            _split.Panel2MinSize = Math.Min(500, Math.Max(100, width - distance - _split.SplitterWidth));
        }

        private void CenterEmptyLabel()
        {
            if (_emptyLabel == null || _list == null || _emptyLabel.Parent == null) return;
            _emptyLabel.Location = new Point(
                Math.Max(8, _list.Left + (_list.Width - _emptyLabel.Width) / 2),
                Math.Max(8, _list.Top + 72));
        }

        private Control BuildStatusStripLegacy()
        {
            _statusStrip = new StatusStrip();
            _statusStrip.Dock = DockStyle.Fill;
            _statusStrip.SizingGrip = false;
            _statusStrip.BackColor = Color.FromArgb(239, 245, 253);
            _statusStrip.ForeColor = UiTheme.Muted;
            _statusStrip.Font = UiTheme.Small;
            _statusStrip.Padding = new Padding(8, 1, 8, 1);
            _statusLeft = new ToolStripStatusLabel();
            _statusLeft.Spring = true;
            _statusLeft.TextAlign = ContentAlignment.MiddleLeft;
            _statusLeft.ForeColor = UiTheme.Muted;
            _statusLeft.Font = UiTheme.Small;
            _statusEngine = new ToolStripStatusLabel("7-Zip " + AppInfo.EngineVersion + " 引擎");
            _statusEngine.BorderSides = ToolStripStatusLabelBorderSides.Left;
            _statusEngine.BorderStyle = Border3DStyle.Etched;
            _statusEngine.ForeColor = UiTheme.Muted;
            _statusEngine.Padding = new Padding(9, 0, 4, 0);
            _statusShell = new ToolStripStatusLabel("右键菜单：未启用");
            _statusShell.BorderSides = ToolStripStatusLabelBorderSides.Left;
            _statusShell.BorderStyle = Border3DStyle.Etched;
            _statusShell.ForeColor = UiTheme.Muted;
            _statusShell.Padding = new Padding(9, 0, 0, 0);
            _statusStrip.Items.Add(_statusLeft);
            _statusStrip.Items.Add(_statusEngine);
            _statusStrip.Items.Add(_statusShell);
            return _statusStrip;
        }

        private void BuildListMenu()
        {
            _listMenu = new ContextMenuStrip();
            _listMenu.Font = CodexTheme.Body;
            _listMenu.ForeColor = CodexTheme.Text;
            _listMenu.BackColor = Color.FromArgb(22, 22, 23);
            _listMenu.Renderer = CodexTheme.MenuRenderer();
            _ctxOpen = new ToolStripMenuItem("打开");
            _ctxOpen.Font = CodexTheme.BodyBold;
            _ctxOpen.Click += delegate(object s, EventArgs e) { OpenSelected(); };
            _ctxExtract = new ToolStripMenuItem("解压所选项目到…");
            _ctxExtract.Click += delegate(object s, EventArgs e) { BeginExtract(true, true); };
            _ctxAdd = new ToolStripMenuItem("添加到压缩包…");
            _ctxAdd.Click += delegate(object s, EventArgs e) { AddFromSelectionOrPrompt(); };
            _ctxLocate = new ToolStripMenuItem("在资源管理器中显示");
            _ctxLocate.Click += delegate(object s, EventArgs e) { LocateSelected(); };
            _ctxCopy = new ToolStripMenuItem("复制路径");
            _ctxCopy.Click += delegate(object s, EventArgs e) { CopySelectedPath(); };
            _ctxDelete = new ToolStripMenuItem("删除");
            _ctxDelete.Click += delegate(object s, EventArgs e) { DeleteSelected(); };
            _ctxInfo = new ToolStripMenuItem("属性 / 信息");
            _ctxInfo.Click += delegate(object s, EventArgs e) { ShowInfo(); };
            _listMenu.Items.AddRange(new ToolStripItem[]
            {
                _ctxOpen, _ctxExtract, _ctxAdd, _ctxLocate, _ctxCopy, new ToolStripSeparator(), _ctxDelete, _ctxInfo
            });
            foreach (ToolStripItem item in _listMenu.Items) item.ForeColor = CodexTheme.Text;
            _listMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                bool any = _list.SelectedItems.Count > 0;
                if (!any && _list.Focused) { e.Cancel = true; return; }
                _ctxExtract.Visible = _location != null && _location.IsArchive;
                _ctxAdd.Visible = _location != null && !_location.IsArchive;
                _ctxLocate.Visible = _location != null && !_location.IsArchive;
                _ctxAdd.Enabled = any;
                _ctxDelete.Enabled = any;
                _ctxInfo.Enabled = true;
                _ctxCopy.Enabled = any;
                _ctxLocate.Enabled = any;
            };
            _list.ContextMenuStrip = _listMenu;
        }

        private void WireEvents()
        {
            Shown += delegate(object s, EventArgs e)
            {
                if (_initialized) return;
                _initialized = true;
                BeginInvoke(new Action(delegate
                {
                    ConfigureSplit();
                    BuildTree();
                    string fallback = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if (string.IsNullOrEmpty(fallback) || !Directory.Exists(fallback))
                        fallback = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    bool opened = false;
                    if (!string.IsNullOrEmpty(_initialPath)) opened = OpenPath(_initialPath);
                    if (!opened) NavigateTo(ZipMate.Location.ForFolder(fallback), true);
                    if (_startWizard) OpenWizard();
                }));
            };

            _list.ItemActivate += delegate(object s, EventArgs e) { OpenSelected(); };
            _list.SelectedIndexChanged += delegate(object s, EventArgs e) { UpdateUiState(); };
            _list.ColumnClick += delegate(object sender, ColumnClickEventArgs e) { SortByColumn(e.Column); };
            _list.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { OpenSelected(); e.Handled = true; }
                else if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.A) { SelectAllItems(); e.Handled = true; }
            };
            _list.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right) return;
                ListViewItem hit = _list.GetItemAt(e.X, e.Y);
                if (hit != null && !hit.Selected)
                {
                    _list.SelectedItems.Clear();
                    hit.Selected = true;
                    hit.Focused = true;
                }
            };

            _tree.AfterSelect += delegate(object s, TreeViewEventArgs e)
            {
                if (_syncingTree) return;
                string path = e.Node.Tag as string;
                if (!string.IsNullOrEmpty(path) && e.Node.Name != "computer" && e.Node.Name != "quickRoot"
                    && e.Node.Name != "favRoot")
                    OpenPath(path);
            };
            _tree.BeforeExpand += delegate(object s, TreeViewCancelEventArgs e)
            {
                if (e.Node.Name == "computer") LoadDrives(e.Node);
            };

            _addressBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { NavigateFromAddress(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { UpdateAddressBar(); e.SuppressKeyPress = true; }
            };
            _findBox.TextChanged += delegate(object s, EventArgs e) { _findPosition = -1; _findCount.Text = ""; };
            _findBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { FindNext(!e.Shift); e.SuppressKeyPress = true; e.Handled = true; }
                else if (e.KeyCode == Keys.Escape) { HideFindPanel(); e.SuppressKeyPress = true; }
            };

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    if (_findPanel.Visible) HideFindPanel();
                }
                else if (e.KeyCode == Keys.Back)
                {
                    if (!(_addressBox.Focused || _findBox.Focused)) { GoUp(); e.Handled = true; }
                }
                else if (e.Alt && e.KeyCode == Keys.Left) { GoBack(); e.Handled = true; }
                else if (e.Alt && e.KeyCode == Keys.Right) { GoForward(); e.Handled = true; }
            };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                _settings.Save();
                if (_settings.CleanTempOnExit) TempFiles.CleanupViewRoot();
            };
            FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                if (_icons != null) _icons.Dispose();
                if (_listIcons != null) _listIcons.Dispose();
            };

            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths == null || paths.Length == 0) return;
                if (paths.Length == 1 && (Directory.Exists(paths[0]) || File.Exists(paths[0]) && FileTypes.IsArchiveName(paths[0])))
                    OpenPath(paths[0]);
                else
                    OpenAddDialog(paths);
            };
        }

        private void BuildTree()
        {
            _tree.BeginUpdate();
            _tree.Nodes.Clear();
            TreeNode quick = new TreeNode("快速访问");
            quick.Name = "quickRoot";
            quick.ImageIndex = _iconIndex["home"];
            quick.SelectedImageIndex = quick.ImageIndex;
            quick.NodeFont = CodexTheme.BodyBold;
            AddQuickNode(quick, "桌面", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddQuickNode(quick, "下载", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads");
            AddQuickNode(quick, "文档", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            AddQuickNode(quick, "图片", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            AddQuickNode(quick, "音乐", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
            AddQuickNode(quick, "视频", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
            _tree.Nodes.Add(quick);

            _computerNode = new TreeNode("此电脑");
            _computerNode.Name = "computer";
            _computerNode.ImageIndex = _iconIndex["computer"];
            _computerNode.SelectedImageIndex = _computerNode.ImageIndex;
            _computerNode.NodeFont = CodexTheme.BodyBold;
            _computerNode.Nodes.Add(new TreeNode("…"));
            LoadDrives(_computerNode);
            _tree.Nodes.Add(_computerNode);
            _computerNode.Expand();
            quick.Expand();
            _tree.EndUpdate();
        }

        private void AddQuickNode(TreeNode parent, string label, string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
            TreeNode n = new TreeNode(label);
            n.Tag = path;
            n.ImageIndex = _iconIndex["folder"];
            n.SelectedImageIndex = n.ImageIndex;
            n.ToolTipText = path;
            parent.Nodes.Add(n);
        }

        private void LoadDrives(TreeNode computer)
        {
            if (computer.Nodes.Count != 1 || computer.Nodes[0].Tag != null) return;
            computer.Nodes.Clear();
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady) continue;
                    string label = drive.DriveType == DriveType.Fixed ? "本地磁盘" : "驱动器";
                    if (!string.IsNullOrEmpty(drive.VolumeLabel)) label = drive.VolumeLabel;
                    TreeNode n = new TreeNode(label + " (" + drive.Name.TrimEnd('\\') + ")");
                    n.Name = "drive_" + drive.Name.TrimEnd('\\');
                    n.Tag = drive.RootDirectory.FullName;
                    n.ImageIndex = _iconIndex["drive"];
                    n.SelectedImageIndex = n.ImageIndex;
                    n.ToolTipText = drive.RootDirectory.FullName;
                    computer.Nodes.Add(n);
                }
            }
            catch (Exception ex)
            {
                AppPaths.LogException("读取驱动器", ex);
            }
            if (computer.Nodes.Count == 0)
                computer.Nodes.Add(new TreeNode("没有可用的驱动器"));
        }

        private void SyncTreeToLocation()
        {
            if (_tree == null) return;
            if (!_tree.IsHandleCreated) return;
            _syncingTree = true;
            try
            {
                string folder = _location.IsArchive
                    ? (string.IsNullOrEmpty(_location.EntryPath) ? Path.GetDirectoryName(_location.ArchiveFile) : null)
                    : _location.FsPath;
                if (folder == null) return;
                TreeNode found = FindNodeByPath(_tree.Nodes, folder);
                if (found != null) _tree.SelectedNode = found;
            }
            finally
            {
                _syncingTree = false;
            }
        }

        private TreeNode FindNodeByPath(TreeNodeCollection nodes, string path)
        {
            foreach (TreeNode n in nodes)
            {
                string tag = n.Tag as string;
                if (!string.IsNullOrEmpty(tag) && tag.TrimEnd('\\').Equals(path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return n;
                TreeNode found = FindNodeByPath(n.Nodes, path);
                if (found != null) return found;
            }
            return null;
        }

        private bool LoadArchiveListingUi(string archiveFile, out string password)
        {
            password = null;
            bool retry = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                ArchiveListing listing = SevenZipEngine.ListArchive(archiveFile, password);
                if (listing.Success)
                {
                    return true;
                }
                if (SevenZipEngine.LooksLikePasswordError(listing.AllText) && !AppState.Headless)
                {
                    string p = PasswordDialog.Ask(this, Path.GetFileName(archiveFile), retry);
                    if (p == null) return false;
                    password = p;
                    retry = true;
                    continue;
                }
                string message = "这个文件不是 ZipMate 支持的压缩包，或者文件已经损坏。";
                if (SevenZipEngine.LooksLikePasswordError(listing.AllText))
                    message = "密码不正确，或压缩包头部已加密且无法读取。";
                ErrorDialog.Show(this, "无法打开压缩包", message, listing.AllText);
                return false;
            }
            ErrorDialog.Show(this, "无法打开压缩包", "多次输入的密码都不正确。", "");
            return false;
        }

        private bool OpenPath(string rawPath)
        {
            if (string.IsNullOrEmpty(rawPath)) return false;
            string path = Environment.ExpandEnvironmentVariables(rawPath.Trim().Trim('"'));
            try
            {
                if (Directory.Exists(path))
                    return NavigateTo(ZipMate.Location.ForFolder(path), true);
                if (File.Exists(path))
                {
                    if (FileTypes.IsArchiveName(path))
                        return NavigateTo(ZipMate.Location.ForArchive(path, ""), true);
                    return false;
                }
                Location parsed = ZipMate.Location.ParseDisplayPath(path);
                if (parsed != null) return NavigateTo(parsed, true);
                if (!AppState.Headless)
                    ErrorDialog.Show(this, "找不到位置", "找不到这个文件或文件夹：\n" + path, path);
                return false;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("打开位置", ex);
                if (!AppState.Headless) ErrorDialog.Show(this, "无法打开位置", ex.Message, ex.ToString());
                return false;
            }
        }

        private bool NavigateTo(Location target, bool recordHistory)
        {
            if (target == null || _navigating) return false;
            _navigating = true;
            Cursor = Cursors.WaitCursor;
            try
            {
                ArchiveListing listing = null;
                string password = null;
                string archiveFull = null;
                if (target.IsArchive)
                {
                    archiveFull = Path.GetFullPath(target.ArchiveFile);
                    if (!File.Exists(archiveFull))
                    {
                        ErrorDialog.Show(this, "找不到压缩包", "找不到这个压缩包：\n" + archiveFull, archiveFull);
                        return false;
                    }
                    if (_archiveListing != null && _archiveListing.Success
                        && string.Equals(_archiveListing.ArchivePath, archiveFull, StringComparison.OrdinalIgnoreCase))
                    {
                        listing = _archiveListing;
                        password = _archivePassword;
                    }
                    else
                    {
                        if (!LoadArchiveListingUi(archiveFull, out password)) return false;
                        listing = SevenZipEngine.ListArchive(archiveFull, password);
                        if (!listing.Success) return false;
                    }
                    string entry = PathUtil.NormalizeEntryPath(target.EntryPath);
                    if (entry.Length > 0 && !listing.DirectoryExists(entry))
                    {
                        ErrorDialog.Show(this, "找不到压缩包内的文件夹",
                            "压缩包中不存在这个文件夹：\n" + entry, listing.AllText);
                        return false;
                    }
                    _archiveListing = listing;
                    _archivePassword = password;
                    _location = ZipMate.Location.ForArchive(archiveFull, entry);
                }
                else
                {
                    string fs = Path.GetFullPath(target.FsPath);
                    if (!Directory.Exists(fs))
                    {
                        ErrorDialog.Show(this, "找不到文件夹", "找不到这个文件夹：\n" + fs, fs);
                        return false;
                    }
                    _location = ZipMate.Location.ForFolder(fs);
                    _archiveListing = null;
                    _archivePassword = null;
                }
                if (recordHistory) AddHistory(_location);
                _settings.AddRecent(_location.DisplayPath);
                _settings.Save();
                UpdateAddressBar();
                UpdateNavButtons();
                RefreshView();
                SyncTreeToLocation();
                _statusLeft.Text = "已打开 " + _location.DisplayPath;
                return true;
            }
            catch (Exception ex)
            {
                AppPaths.LogException("导航", ex);
                if (!AppState.Headless) ErrorDialog.Show(this, "无法打开位置", ex.Message, ex.ToString());
                return false;
            }
            finally
            {
                Cursor = Cursors.Default;
                _navigating = false;
            }
        }

        private void AddHistory(Location loc)
        {
            if (loc == null) return;
            if (_historyIndex >= 0 && _historyIndex < _history.Count
                && string.Equals(_history[_historyIndex].DisplayPath, loc.DisplayPath, StringComparison.OrdinalIgnoreCase))
            {
                UpdateNavButtons();
                return;
            }
            if (_historyIndex < _history.Count - 1)
                _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
            _history.Add(loc);
            if (_history.Count > 60) _history.RemoveAt(0);
            _historyIndex = _history.Count - 1;
            UpdateNavButtons();
        }

        private void GoBack()
        {
            if (_historyIndex <= 0) return;
            Location prev = _history[_historyIndex - 1];
            if (NavigateTo(prev, false))
            {
                _historyIndex--;
                UpdateNavButtons();
            }
        }

        private void GoForward()
        {
            if (_historyIndex < 0 || _historyIndex >= _history.Count - 1) return;
            Location next = _history[_historyIndex + 1];
            if (NavigateTo(next, false))
            {
                _historyIndex++;
                UpdateNavButtons();
            }
        }

        private void GoUp()
        {
            if (_location == null) return;
            Location parent = _location.GetParent();
            if (parent != null) NavigateTo(parent, true);
        }

        private void UpdateNavButtons()
        {
            if (_btnBack == null) return;
            _btnBack.Enabled = _historyIndex > 0;
            _btnForward.Enabled = _historyIndex >= 0 && _historyIndex < _history.Count - 1;
            _btnUp.Enabled = _location != null && _location.GetParent() != null;
            if (_miUp != null) _miUp.Enabled = _btnUp.Enabled;
        }

        private void UpdateAddressBar()
        {
            if (_location == null) return;
            _addressBox.Text = _location.DisplayPath;
        }

        private void NavigateFromAddress()
        {
            string text = _addressBox.Text.Trim();
            if (text.Length == 0) return;
            if (!OpenPath(text))
            {
                UpdateAddressBar();
                System.Media.SystemSounds.Beep.Play();
            }
        }

        private void RefreshView()
        {
            if (_location == null) return;
            if (_archiveListing != null && _location.IsArchive)
            {
                _viewItems = _archiveListing.GetChildren(_location.EntryPath);
            }
            else
            {
                List<ArchiveItem> items = new List<ArchiveItem>();
                try
                {
                    DirectoryInfo dir = new DirectoryInfo(_location.FsPath);
                    foreach (FileSystemInfo info in dir.GetFileSystemInfos())
                    {
                        ArchiveItem item = new ArchiveItem();
                        item.Name = info.Name;
                        item.FullPath = info.FullName;
                        item.ParentPath = dir.FullName;
                        item.IsDirectory = (info.Attributes & FileAttributes.Directory) == FileAttributes.Directory;
                        item.FromArchive = false;
                        item.Modified = info.LastWriteTime;
                        item.Attributes = info.Attributes.ToString();
                        if (!item.IsDirectory)
                        {
                            FileInfo fi = info as FileInfo;
                            item.Size = fi != null ? fi.Length : 0;
                        }
                        items.Add(item);
                    }
                }
                catch (Exception ex)
                {
                    AppPaths.LogException("读取文件夹 " + _location.FsPath, ex);
                    if (!AppState.Headless)
                        ErrorDialog.Show(this, "无法读取文件夹", ex.Message, _location.FsPath + "\r\n\r\n" + ex);
                }
                _viewItems = items;
            }
            SortViewItems();
            PopulateListView();
            UpdateHeader();
            UpdateUiState();
            if (_findPanel.Visible) HideFindPanel();
        }

        private void SortByColumn(int column)
        {
            if (column == _sortColumn) _sortAscending = !_sortAscending;
            else { _sortColumn = column; _sortAscending = true; }
            SortViewItems();
            PopulateListView();
            UpdateUiState();
        }

        private void SortViewItems()
        {
            Comparison<ArchiveItem> comparison = delegate(ArchiveItem a, ArchiveItem b)
            {
                if (a.IsDirectory != b.IsDirectory) return a.IsDirectory ? -1 : 1;
                int result = 0;
                switch (_sortColumn)
                {
                    case 1: result = a.Size.CompareTo(b.Size); break;
                    case 2: result = a.PackedSize.CompareTo(b.PackedSize); break;
                    case 3: result = a.RatioPercent.CompareTo(b.RatioPercent); break;
                    case 4: result = StringComparer.CurrentCultureIgnoreCase.Compare(a.TypeLabel, b.TypeLabel); break;
                    case 5: result = a.Modified.CompareTo(b.Modified); break;
                    case 6: result = StringComparer.OrdinalIgnoreCase.Compare(a.Crc, b.Crc); break;
                    case 7: result = a.Encrypted.CompareTo(b.Encrypted); break;
                    default: result = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name); break;
                }
                if (!_sortAscending) result = -result;
                if (result == 0) result = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                return result;
            };
            _viewItems.Sort(comparison);
        }

        private void PopulateListView()
        {
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (ArchiveItem item in _viewItems)
                {
                    ListViewItem row = new ListViewItem(item.Name);
                    row.Tag = item;
                    row.ImageIndex = IconForFile(item.Name, item.IsDirectory);
                    row.SubItems.Add(item.IsDirectory ? "" : Ui.FormatSize(item.Size));
                    row.SubItems.Add(!item.IsDirectory && item.PackedSize >= 0 ? Ui.FormatSize(item.PackedSize) : "");
                    row.SubItems.Add(item.RatioPercent >= 0 ? Math.Round(item.RatioPercent).ToString("0") + "%" : "");
                    row.SubItems.Add(item.TypeLabel);
                    row.SubItems.Add(item.Modified == DateTime.MinValue ? "" : item.Modified.ToString("yyyy-MM-dd HH:mm"));
                    row.SubItems.Add(item.IsDirectory ? "" : item.Crc);
                    row.SubItems.Add(item.Encrypted ? "是" : "");
                    if (item.Method.Length > 0)
                        row.ToolTipText = item.FullPath + "\r\n压缩方法：" + item.Method;
                    else if (!string.IsNullOrEmpty(item.Attributes))
                        row.ToolTipText = item.FullPath + "\r\n属性：" + item.Attributes;
                    else
                        row.ToolTipText = item.FullPath;
                    _list.Items.Add(row);
                }
                for (int i = 0; i < _list.Columns.Count && i < ColumnNames.Length; i++)
                {
                    _list.Columns[i].Text = ColumnNames[i] + (i == _sortColumn ? (_sortAscending ? " ▲" : " ▼") : "");
                }
            }
            finally
            {
                _list.EndUpdate();
            }
            _emptyLabel.Visible = _viewItems.Count == 0;
            if (_emptyLabel.Visible)
            {
                _emptyLabel.Text = _location != null && _location.IsArchive
                    ? "这个压缩包文件夹是空的"
                    : "这个文件夹是空的，拖入文件即可开始压缩";
                _emptyLabel.Location = new Point(40, 78);
                CenterEmptyLabel();
            }
        }

        private void UpdateHeader()
        {
            if (_location == null) return;
            string title;
            string sub;
            string iconKind;
            long total = _viewItems.Where(delegate(ArchiveItem i) { return !i.IsDirectory; }).Sum(delegate(ArchiveItem i) { return i.Size; });
            if (_location.IsArchive)
            {
                string type = _archiveListing != null && _archiveListing.ArchiveType.Length > 0
                    ? _archiveListing.ArchiveType.ToUpperInvariant() : "压缩包";
                if (_location.EntryPath.Length == 0)
                {
                    title = Path.GetFileName(_location.ArchiveFile);
                    sub = "压缩包 · " + type + " · " + _viewItems.Count + " 个直接项目" + (total > 0 ? " · " + Ui.FormatSize(total) : "");
                    iconKind = "archive";
                }
                else
                {
                    title = PathUtil.NameOf(_location.EntryPath);
                    sub = "压缩包内文件夹 · " + Path.GetFileName(_location.ArchiveFile) + " · " + _viewItems.Count + " 个直接项目";
                    iconKind = "folder";
                }
            }
            else
            {
                title = FolderDisplayName(_location.FsPath);
                sub = "文件夹 · " + _viewItems.Count + " 个直接项目" + (total > 0 ? " · " + Ui.FormatSize(total) : "");
                iconKind = "folder";
            }
            _headerTitle.Text = title;
            _headerSub.Text = sub;
            if (_headerIcon.Image != null) _headerIcon.Image.Dispose();
            _headerIcon.Image = CodexIconPainter.Draw(iconKind, 32);
            Text = Ui.Ellipsize(title, 50) + " — " + AppInfo.DisplayName;
        }

        private static string FolderDisplayName(string path)
        {
            try
            {
                string trimmed = path.TrimEnd('\\');
                if (trimmed.Length == 2 && trimmed[1] == ':')
                {
                    DriveInfo d = new DriveInfo(trimmed.Substring(0, 1));
                    string label = d.VolumeLabel;
                    return (string.IsNullOrEmpty(label) ? "本地磁盘" : label) + " (" + trimmed + ")";
                }
                string leaf = Path.GetFileName(trimmed);
                return string.IsNullOrEmpty(leaf) ? path : leaf;
            }
            catch (Exception)
            {
                return path;
            }
        }

        private List<ArchiveItem> SelectedItems()
        {
            List<ArchiveItem> result = new List<ArchiveItem>();
            foreach (ListViewItem row in _list.SelectedItems)
            {
                ArchiveItem item = row.Tag as ArchiveItem;
                if (item != null) result.Add(item);
            }
            return result;
        }

        private void UpdateUiState()
        {
            if (_btnAdd == null || _location == null) return;
            bool inArchive = _location.IsArchive;
            List<ArchiveItem> selected = SelectedItems();
            _btnAdd.Enabled = !inArchive;
            _btnExtractTo.Enabled = inArchive;
            _btnExtractHere.Enabled = inArchive;
            _btnTest.Enabled = inArchive;
            _btnView.Enabled = selected.Count == 1;
            _btnDelete.Enabled = selected.Count > 0;
            _btnFind.Enabled = _viewItems.Count > 0;
            _btnInfo.Enabled = true;
            _btnAdd.Visible = !inArchive;
            _btnExtractTo.Visible = inArchive;
            _btnExtractHere.Visible = inArchive;
            _btnTest.Visible = inArchive;
            _btnView.Visible = selected.Count == 1;
            _btnDelete.Visible = selected.Count > 0;
            _btnFind.Visible = true;
            _btnInfo.Visible = true;
            _miCloseArchive.Enabled = inArchive;
            _miAddSelected.Enabled = !inArchive && selected.Count > 0;
            _miDelete.Enabled = selected.Count > 0;
            _miExtractTo.Enabled = inArchive;
            _miExtractHere.Enabled = inArchive;
            _miTest.Enabled = inArchive;

            int total = _viewItems.Count;
            if (selected.Count == 0)
            {
                _statusLeft.Text = total + " 个项目";
            }
            else
            {
                long size = selected.Where(delegate(ArchiveItem i) { return !i.IsDirectory; }).Sum(delegate(ArchiveItem i) { return i.Size; });
                _statusLeft.Text = "已选择 " + selected.Count + " 个项目" + (size > 0 ? "（" + Ui.FormatSize(size) + "）" : "") + "  |  共 " + total + " 个项目";
            }
        }

        private void SelectAllItems()
        {
            if (_list.Items.Count == 0) return;
            _list.BeginUpdate();
            foreach (ListViewItem row in _list.Items) row.Selected = true;
            _list.EndUpdate();
            UpdateUiState();
        }

        private void ClearSelection()
        {
            _list.SelectedItems.Clear();
            UpdateUiState();
        }

        private void ShowFindPanel()
        {
            if (_viewItems.Count == 0)
            {
                _statusLeft.Text = "当前列表为空，没有可查找的项目";
                return;
            }
            _findPanel.Visible = true;
            _findBox.Focus();
            _findBox.SelectAll();
        }

        private void HideFindPanel()
        {
            _findPanel.Visible = false;
            _findCount.Text = "";
            _findPosition = -1;
            _list.Focus();
        }

        private void FindNext(bool forward)
        {
            string query = _findBox.Text.Trim();
            if (query.Length == 0) return;
            List<int> matches = new List<int>();
            for (int i = 0; i < _list.Items.Count; i++)
            {
                if (_list.Items[i].Text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    matches.Add(i);
            }
            if (matches.Count == 0)
            {
                _findPosition = -1;
                _findCount.Text = "未找到";
                System.Media.SystemSounds.Beep.Play();
                return;
            }
            int nextPos;
            if (_findPosition < 0)
            {
                int start = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : (forward ? -1 : _list.Items.Count);
                if (forward)
                {
                    nextPos = matches.FindIndex(delegate(int n) { return n > start; });
                    if (nextPos < 0) nextPos = 0;
                }
                else
                {
                    nextPos = matches.FindLastIndex(delegate(int n) { return n < start; });
                    if (nextPos < 0) nextPos = matches.Count - 1;
                }
            }
            else
            {
                int at = matches.IndexOf(_findPosition);
                if (forward) nextPos = (at + 1) % matches.Count;
                else nextPos = (at - 1 + matches.Count) % matches.Count;
            }
            _findPosition = matches[nextPos];
            _list.SelectedItems.Clear();
            _list.Items[_findPosition].Selected = true;
            _list.Items[_findPosition].Focused = true;
            _list.EnsureVisible(_findPosition);
            _findCount.Text = "第 " + (nextPos + 1) + " / " + matches.Count + " 个";
            UpdateUiState();
        }

        private void PopulateRecentMenu()
        {
            _miRecent.DropDownItems.Clear();
            if (_settings.Recent.Count == 0)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("（暂无最近记录）");
                empty.Enabled = false;
                _miRecent.DropDownItems.Add(empty);
                return;
            }
            foreach (string path in _settings.Recent)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(EscapeMenu(EllipsizePath(path, 74)));
                item.Tag = path;
                item.ToolTipText = path;
                item.Click += delegate(object s, EventArgs e)
                {
                    string p = ((ToolStripMenuItem)s).Tag as string;
                    if (!OpenPath(p))
                    {
                        _settings.Recent.RemoveAll(delegate(string x) { return string.Equals(x, p, StringComparison.OrdinalIgnoreCase); });
                        _settings.Save();
                        ErrorDialog.Show(this, "无法打开最近位置", "这个位置已经不存在，已从最近列表中移除。\n" + p, p);
                    }
                };
                _miRecent.DropDownItems.Add(item);
            }
            _miRecent.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem clear = new ToolStripMenuItem("清除最近记录");
            clear.Click += delegate(object s, EventArgs e) { _settings.Recent.Clear(); _settings.Save(); };
            _miRecent.DropDownItems.Add(clear);
        }

        private void PopulateFavoritesMenu()
        {
            _miFavorites.DropDownItems.Clear();
            if (_settings.Favorites.Count == 0)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("（还没有收藏的位置）");
                empty.Enabled = false;
                _miFavorites.DropDownItems.Add(empty);
                return;
            }
            foreach (string path in _settings.Favorites)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(EscapeMenu(EllipsizePath(path, 74)));
                item.Tag = path;
                item.ToolTipText = path;
                item.Click += delegate(object s, EventArgs e)
                {
                    string p = ((ToolStripMenuItem)s).Tag as string;
                    if (!OpenPath(p))
                        ErrorDialog.Show(this, "无法打开收藏的位置", "这个位置已经不存在。\n" + p, p);
                };
                _miFavorites.DropDownItems.Add(item);
            }
        }

        private void AddFavorite()
        {
            if (_location == null) return;
            string path = _location.DisplayPath;
            if (!_settings.Favorites.Any(delegate(string x) { return string.Equals(x, path, StringComparison.OrdinalIgnoreCase); }))
            {
                _settings.Favorites.Add(path);
                _settings.Save();
                _statusLeft.Text = "已添加到收藏夹：" + path;
            }
            else _statusLeft.Text = "当前位置已经在收藏夹中";
        }

        private void RemoveFavorite()
        {
            if (_location == null) return;
            string path = _location.DisplayPath;
            int removed = _settings.Favorites.RemoveAll(delegate(string x) { return string.Equals(x, path, StringComparison.OrdinalIgnoreCase); });
            if (removed > 0) { _settings.Save(); _statusLeft.Text = "已从收藏夹移除"; }
            else _statusLeft.Text = "当前位置不在收藏夹中";
        }

        private void CloseCurrentArchive()
        {
            if (_location == null || !_location.IsArchive) return;
            string parent = Path.GetDirectoryName(_location.ArchiveFile);
            if (!string.IsNullOrEmpty(parent)) NavigateTo(ZipMate.Location.ForFolder(parent), true);
        }

        private void UpdateShellIndicators()
        {
            bool installed = ShellIntegration.IsInstalled();
            if (_shellLink != null)
            {
                _shellLink.Text = installed ? "菜单与文件关联已启用 ✓" : "启用菜单与文件关联 →";
                PositionShellLink();
            }
            if (_statusShell != null) _statusShell.Text = installed ? "菜单与关联：已启用" : "菜单与关联：未启用";
            if (_miUninstallShell != null) _miUninstallShell.Enabled = installed;
        }

        private string CurrentFsDirectory()
        {
            if (_location == null) return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (_location.IsArchive) return Path.GetDirectoryName(_location.ArchiveFile);
            return _location.FsPath;
        }

        private class ZipColorTable : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return UiTheme.AccentSoft; } }
            public override Color MenuItemSelectedGradientBegin { get { return UiTheme.AccentSoft; } }
            public override Color MenuItemSelectedGradientEnd { get { return UiTheme.AccentSoft; } }
            public override Color MenuItemPressedGradientBegin { get { return UiTheme.AccentSoft; } }
            public override Color MenuItemPressedGradientEnd { get { return UiTheme.AccentSoft; } }
            public override Color MenuItemBorder { get { return Color.FromArgb(205, 224, 250); } }
            public override Color MenuBorder { get { return UiTheme.Border; } }
            public override Color ToolStripDropDownBackground { get { return Color.White; } }
            public override Color ImageMarginGradientBegin { get { return UiTheme.Bg; } }
            public override Color ImageMarginGradientMiddle { get { return UiTheme.Bg; } }
            public override Color ImageMarginGradientEnd { get { return UiTheme.Bg; } }
            public override Color SeparatorDark { get { return UiTheme.BorderSoft; } }
            public override Color SeparatorLight { get { return Color.White; } }
        }
    }
}
