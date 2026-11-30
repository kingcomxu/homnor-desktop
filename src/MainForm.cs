using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

internal class ChildItem
{
    public string Id;
    public string Text;
    public override string ToString() { return Text; }
}

internal class RenderResult
{
    public List<byte[]> Pages;
    public string ChildName;
    public string ChildId;
}

internal class PageCard : Control
{
    private readonly byte[] _bytes;
    private readonly int _number;
    private readonly int _total;
    private Image _image;

    public PageCard(byte[] bytes, int number, int total)
    {
        _bytes = bytes;
        _number = number;
        _total = total;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(239, 242, 247);
        try
        {
            using (MemoryStream ms = new MemoryStream(bytes)) _image = new Bitmap(Image.FromStream(ms));
        }
        catch { _image = null; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        using (GraphicsPath cardPath = CardPaths.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 10))
        using (SolidBrush cardBrush = new SolidBrush(Color.FromArgb(232, 237, 246)))
            g.FillPath(cardBrush, cardPath);

        string caption = _number + " / " + _total;
        using (Font font = new Font("Microsoft YaHei UI", 9F))
        using (SolidBrush brush = new SolidBrush(Color.FromArgb(92, 103, 128)))
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            g.DrawString(caption, font, brush, new RectangleF(0, 2, Width, 22), sf);
            sf.Dispose();
        }

        Rectangle page = new Rectangle(8, 26, Width - 16, Height - 34);
        using (SolidBrush brush = new SolidBrush(Color.FromArgb(42, 30, 33, 48)))
            g.FillRectangle(brush, new Rectangle(page.X + 3, page.Y + 3, page.Width, page.Height));
        using (SolidBrush brush = new SolidBrush(Color.White))
            g.FillRectangle(brush, page);
        if (_image != null)
        {
            double scale = Math.Min((double)page.Width / _image.Width, (double)page.Height / _image.Height);
            int w = (int)Math.Round(_image.Width * scale);
            int h = (int)Math.Round(_image.Height * scale);
            g.DrawImage(_image, new Rectangle(page.X + (page.Width - w) / 2,
                page.Y + (page.Height - h) / 2, w, h));
        }
        using (Pen pen = new Pen(Color.FromArgb(215, 220, 232)))
            g.DrawRectangle(pen, page);
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _image != null) { _image.Dispose(); _image = null; }
        base.Dispose(disposing);
    }
}

internal class MainForm : Form
{
    private DataStore _zip;
    private string _dataRoot;
    private BackgroundWorker _worker;
    private List<byte[]> _pages;
    private string _childName = "";
    private string _currentChildId = "";
    private string _renderedChildId = "";
    private bool _busy;
    private bool _populating;
    private bool _settingTab;
    private int _currentPage;
    private int _cardStep;
    private int _tab;
    private int _initialTab = 3;
    private string _keyword = "";
    private string _selectedYear = "";
    private string _selectedDocType = "";

    private readonly List<PageCard> _cards = new List<PageCard>();
    private TableLayoutPanel _root;
    private Panel _tabHost;
    private Panel _homeView;
    private Panel _libraryView;
    private Panel _documentsView;
    private Panel _reportView;
    private FlowLayoutPanel _scroller;
    private Panel _emptyPanel;
    private Panel _emptyCard;
    private Panel _homeOverview;
    private Panel _homeCard;
    private Label _homeSummary;
    private ComboBox _childCombo;
    private Label _pageLabel;
    private Label _statusLabel;
    private Label _templateChip;
    private Label _libraryCount;
    private Label _docCount;
    private Button _btnOpen;
    private Button _btnAdd;
    private Button _btnExportTop;
    private Button _btnPrev;
    private Button _btnNext;
    private Button _btnEmptyOpen;
    private Button _btnEditChild;
    private Button _btnAddAward;
    private Button _btnAddDoc;
    private TabBar _tabBar;
    private HintTextBox _searchBox;
    private ComboBox _yearCombo;
    private bool _settingYear;
    private ComboBox _docTypeCombo;
    private bool _settingDocType;
    private FlowLayoutPanel _awardGrid;
    private FlowLayoutPanel _docGrid;

    private static readonly string[] DocumentTypes = new string[] {
        "出生医学证明", "户口本", "身份证", "护照", "医保卡", "疫苗本", "其他"
    };

    public MainForm() : this(null)
    {
    }

    public MainForm(string initialZip) : this(initialZip, 3)
    {
    }

    public MainForm(string initialZip, int initialTab)
    {
        if (initialTab >= 0 && initialTab <= 3) _initialTab = initialTab;
        Text = "家有奖状 · 入学简历";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(940, 680);
        Size = new Size(1120, 820);
        BackColor = Color.FromArgb(239, 242, 247);
        Font = new Font("Microsoft YaHei UI", 9F);
        AllowDrop = true;
        DragEnter += MainForm_DragEnter;
        DragDrop += MainForm_DragDrop;
        FormClosing += MainForm_FormClosing;

        BuildUi();
        BuildWorker();
        _dataRoot = AppPaths.PrepareDataRoot();
        SetTab(0);
        if (!String.IsNullOrEmpty(initialZip) && File.Exists(initialZip))
        {
            string captured = initialZip;
            Shown += delegate { LoadPaths(new string[] { captured }, true); };
            return;
        }
        string error = DataStore.Validate(_dataRoot);
        if (error == null)
        {
            try
            {
                DataStore store = new DataStore();
                store.LoadFolder(_dataRoot);
                _zip = store;
                PopulateChildren();
                SetTab(_initialTab);
                _statusLabel.Text = "已加载本地 data 目录 · " + _dataRoot;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "data 目录读取失败：" + ex.Message + " 请重新打开 ZIP。";
            }
        }
        else
        {
            _statusLabel.Text = "未找到有效的 data 目录，请打开小程序导出的 ZIP。";
        }
        UpdateButtons();
    }

    private static Color Primary { get { return Color.FromArgb(44, 62, 107); } }
    private static Color Gold { get { return Color.FromArgb(201, 162, 75); } }
    private static Color PageBg { get { return Color.FromArgb(239, 242, 247); } }
    private static Color SoftBg { get { return Color.FromArgb(247, 249, 252); } }
    private static Color Secondary { get { return Color.FromArgb(92, 103, 128); } }

    private void BuildUi()
    {
        _root = new TableLayoutPanel();
        _root.Dock = DockStyle.Fill;
        _root.ColumnCount = 1;
        _root.RowCount = 5;
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        _root.Margin = new Padding(0);
        _root.Padding = new Padding(0);
        Controls.Add(_root);

        BuildTopBar();
        BuildSubBar();
        BuildTabHost();
        BuildStatusStrip();
        BuildTabBar();
    }

    private void BuildTopBar()
    {
        Panel top = new Panel();
        top.Dock = DockStyle.Fill;
        top.BackColor = PageBg;
        top.Paint += delegate(object sender, PaintEventArgs e) {
            using (Pen pen = new Pen(Color.FromArgb(215, 220, 232)))
                e.Graphics.DrawLine(pen, 0, top.Height - 1, top.Width, top.Height - 1);
        };
        Label title = new Label();
        title.Text = "家有奖状 · 入学简历";
        title.Dock = DockStyle.Fill;
        title.TextAlign = ContentAlignment.MiddleCenter;
        title.ForeColor = Color.FromArgb(34, 48, 90);
        title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        title.Padding = new Padding(280, 0, 280, 0);
        top.Controls.Add(title);

        _btnOpen = MakeButton("打开数据 ZIP", false);
        _btnOpen.Location = new Point(16, 13);
        _btnOpen.Click += delegate { OpenZips(true); };
        top.Controls.Add(_btnOpen);
        _btnAdd = MakeButton("添加分包", false);
        _btnAdd.Location = new Point(146, 13);
        _btnAdd.Click += delegate { OpenZips(false); };
        top.Controls.Add(_btnAdd);
        _btnExportTop = MakeButton("导出 PDF", true);
        _btnExportTop.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnExportTop.Location = new Point(Size.Width - 126, 13);
        _btnExportTop.Click += delegate { ExportPdf(); };
        top.Controls.Add(_btnExportTop);
        _btnOpen.BringToFront();
        _btnAdd.BringToFront();
        _btnExportTop.BringToFront();
        _root.Controls.Add(top, 0, 0);
    }

    private void BuildSubBar()
    {
        Panel sub = new Panel();
        sub.Dock = DockStyle.Fill;
        sub.BackColor = SoftBg;

        Label childLabel = new Label();
        childLabel.Text = "孩子";
        childLabel.Location = new Point(20, 13);
        childLabel.Size = new Size(38, 22);
        childLabel.ForeColor = Secondary;
        sub.Controls.Add(childLabel);

        _childCombo = new ComboBox();
        _childCombo.Location = new Point(62, 9);
        _childCombo.Size = new Size(240, 28);
        _childCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _childCombo.SelectedIndexChanged += ChildCombo_SelectedIndexChanged;
        sub.Controls.Add(_childCombo);

        _btnEditChild = MakeButton("编辑档案", false);
        _btnEditChild.Size = new Size(76, 28);
        _btnEditChild.Location = new Point(310, 9);
        _btnEditChild.Click += EditChild_Click;
        sub.Controls.Add(_btnEditChild);

        _templateChip = new Label();
        _templateChip.Text = "  标准模板  ";
        _templateChip.Location = new Point(396, 8);
        _templateChip.Size = new Size(112, 30);
        _templateChip.BackColor = Primary;
        _templateChip.ForeColor = Color.White;
        _templateChip.TextAlign = ContentAlignment.MiddleCenter;
        sub.Controls.Add(_templateChip);

        _searchBox = new HintTextBox("搜索奖项、单位或奖状里的文字");
        _searchBox.Location = new Point(396, 9);
        _searchBox.Size = new Size(320, 28);
        _searchBox.TextChanged += delegate {
            _keyword = _searchBox.RealText;
            if (_tab == 1) RefreshLibrary();
        };
        sub.Controls.Add(_searchBox);

        _yearCombo = new ComboBox();
        _yearCombo.Location = new Point(726, 9);
        _yearCombo.Size = new Size(110, 28);
        _yearCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _yearCombo.Items.Add("全部年份");
        _yearCombo.SelectedIndex = 0;
        _yearCombo.SelectedIndexChanged += delegate {
            if (_settingYear) return;
            _selectedYear = _yearCombo.SelectedIndex <= 0 ? "" : J.Str(_yearCombo.SelectedItem);
            RefreshLibrary();
        };
        sub.Controls.Add(_yearCombo);

        _btnAddAward = MakeButton("添加奖状", true);
        _btnAddAward.Size = new Size(96, 28);
        _btnAddAward.Location = new Point(850, 9);
        _btnAddAward.Click += AddAward_Click;
        sub.Controls.Add(_btnAddAward);

        _docTypeCombo = new ComboBox();
        _docTypeCombo.Location = new Point(396, 9);
        _docTypeCombo.Size = new Size(200, 28);
        _docTypeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _docTypeCombo.Items.Add("全部类型");
        _docTypeCombo.SelectedIndex = 0;
        _docTypeCombo.SelectedIndexChanged += delegate {
            if (_settingDocType) return;
            _selectedDocType = _docTypeCombo.SelectedIndex <= 0 ? "" : J.Str(_docTypeCombo.SelectedItem);
            RefreshDocuments();
        };
        sub.Controls.Add(_docTypeCombo);

        _btnAddDoc = MakeButton("添加证件", true);
        _btnAddDoc.Size = new Size(96, 28);
        _btnAddDoc.Location = new Point(850, 9);
        _btnAddDoc.Click += AddDoc_Click;
        sub.Controls.Add(_btnAddDoc);

        _btnPrev = MakeButton("上一页", false);
        _btnPrev.Size = new Size(58, 28);
        _btnPrev.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnPrev.Location = new Point(Size.Width - 130, 9);
        _btnPrev.Click += delegate { GoToPage(_currentPage - 1); };
        sub.Controls.Add(_btnPrev);
        _btnNext = MakeButton("下一页", false);
        _btnNext.Size = new Size(58, 28);
        _btnNext.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnNext.Location = new Point(Size.Width - 68, 9);
        _btnNext.Click += delegate { GoToPage(_currentPage + 1); };
        sub.Controls.Add(_btnNext);

        _pageLabel = new Label();
        _pageLabel.Text = "第 0 / 0 页";
        _pageLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _pageLabel.Location = new Point(Size.Width - 350, 13);
        _pageLabel.Size = new Size(210, 22);
        _pageLabel.TextAlign = ContentAlignment.MiddleRight;
        _pageLabel.ForeColor = Secondary;
        sub.Controls.Add(_pageLabel);

        _root.Controls.Add(sub, 0, 1);
    }

    private void BuildTabHost()
    {
        _tabHost = new Panel();
        _tabHost.Dock = DockStyle.Fill;
        _root.Controls.Add(_tabHost, 0, 2);

        _homeView = new Panel();
        _homeView.Dock = DockStyle.Fill;
        BuildHomeView();
        _tabHost.Controls.Add(_homeView);

        _libraryView = new Panel();
        _libraryView.Dock = DockStyle.Fill;
        _libraryView.BackColor = PageBg;
        _libraryCount = new Label();
        _libraryCount.Dock = DockStyle.Top;
        _libraryCount.Height = 36;
        _libraryCount.Padding = new Padding(22, 8, 22, 0);
        _libraryCount.ForeColor = Secondary;
        _libraryView.Controls.Add(_libraryCount);
        _awardGrid = new FlowLayoutPanel();
        _awardGrid.Dock = DockStyle.Fill;
        _awardGrid.AutoScroll = true;
        _awardGrid.WrapContents = true;
        _awardGrid.FlowDirection = FlowDirection.LeftToRight;
        _awardGrid.BackColor = PageBg;
        _awardGrid.Padding = new Padding(20, 4, 20, 20);
        _awardGrid.Resize += delegate { LayoutCatalogGrids(); };
        _libraryView.Controls.Add(_awardGrid);
        _awardGrid.BringToFront();
        _tabHost.Controls.Add(_libraryView);

        _documentsView = new Panel();
        _documentsView.Dock = DockStyle.Fill;
        _documentsView.BackColor = PageBg;
        _docCount = new Label();
        _docCount.Dock = DockStyle.Top;
        _docCount.Height = 36;
        _docCount.Padding = new Padding(22, 8, 22, 0);
        _docCount.ForeColor = Secondary;
        _documentsView.Controls.Add(_docCount);
        _docGrid = new FlowLayoutPanel();
        _docGrid.Dock = DockStyle.Fill;
        _docGrid.AutoScroll = true;
        _docGrid.WrapContents = true;
        _docGrid.FlowDirection = FlowDirection.LeftToRight;
        _docGrid.BackColor = PageBg;
        _docGrid.Padding = new Padding(20, 4, 20, 20);
        _docGrid.Resize += delegate { LayoutCatalogGrids(); };
        _documentsView.Controls.Add(_docGrid);
        _docGrid.BringToFront();
        _tabHost.Controls.Add(_documentsView);

        _reportView = new Panel();
        _reportView.Dock = DockStyle.Fill;
        _scroller = new FlowLayoutPanel();
        _scroller.Dock = DockStyle.Fill;
        _scroller.BackColor = PageBg;
        _scroller.FlowDirection = FlowDirection.TopDown;
        _scroller.WrapContents = false;
        _scroller.AutoScroll = true;
        _scroller.Padding = new Padding(20, 14, 20, 14);
        _scroller.Resize += delegate { LayoutCards(); };
        _scroller.Scroll += delegate { UpdatePageFromScroll(); };
        _reportView.Controls.Add(_scroller);
        _tabHost.Controls.Add(_reportView);
    }

    private void BuildHomeView()
    {
        _emptyPanel = new Panel();
        _emptyPanel.Dock = DockStyle.Fill;
        _emptyPanel.BackColor = PageBg;
        BuildEmptyCard();
        _emptyPanel.Controls.Add(_emptyCard);
        _emptyPanel.Resize += delegate { CenterEmptyCard(); };
        _homeView.Controls.Add(_emptyPanel);

        _homeOverview = new Panel();
        _homeOverview.Dock = DockStyle.Fill;
        _homeOverview.BackColor = PageBg;
        _homeCard = new Panel();
        _homeCard.Size = new Size(660, 360);
        _homeCard.BackColor = Color.White;
        Label title = new Label();
        title.Text = "数据已就绪";
        title.Location = new Point(34, 30);
        title.Size = new Size(580, 40);
        title.Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold);
        title.ForeColor = Primary;
        _homeCard.Controls.Add(title);
        Label sub = new Label();
        sub.Text = "家有奖状 · 离线数据导出包";
        sub.Location = new Point(36, 76);
        sub.Size = new Size(580, 24);
        sub.ForeColor = Gold;
        _homeCard.Controls.Add(sub);
        _homeSummary = new Label();
        _homeSummary.Location = new Point(36, 124);
        _homeSummary.Size = new Size(580, 80);
        _homeSummary.ForeColor = Secondary;
        _homeSummary.Font = new Font("Microsoft YaHei UI", 10F);
        _homeCard.Controls.Add(_homeSummary);
        Button awards = MakeButton("查看奖状库", true);
        awards.Size = new Size(180, 42);
        awards.Location = new Point(36, 240);
        awards.Click += delegate { SetTab(1); };
        _homeCard.Controls.Add(awards);
        Button docs = MakeButton("查看常用证件", false);
        docs.Size = new Size(180, 42);
        docs.Location = new Point(238, 240);
        docs.Click += delegate { SetTab(2); };
        _homeCard.Controls.Add(docs);
        Button report = MakeButton("预览简历", false);
        report.Size = new Size(180, 42);
        report.Location = new Point(440, 240);
        report.Click += delegate { SetTab(3); };
        _homeCard.Controls.Add(report);
        _homeOverview.Controls.Add(_homeCard);
        _homeOverview.Resize += delegate { CenterHomeCard(); };
        _homeView.Controls.Add(_homeOverview);
        _homeOverview.BringToFront();
    }

    private void BuildEmptyCard()
    {
        _emptyCard = new Panel();
        _emptyCard.Size = new Size(620, 350);
        _emptyCard.BackColor = Color.White;
        Label title = new Label();
        title.Text = "离线查看入学简历";
        title.Location = new Point(40, 34);
        title.Size = new Size(540, 40);
        title.Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold);
        title.ForeColor = Primary;
        _emptyCard.Controls.Add(title);
        Label subtitle = new Label();
        subtitle.Text = "家有奖状 · 数据导出包";
        subtitle.Location = new Point(42, 80);
        subtitle.Size = new Size(540, 28);
        subtitle.Font = new Font("Microsoft YaHei UI", 11F);
        subtitle.ForeColor = Gold;
        _emptyCard.Controls.Add(subtitle);
        Label hint = new Label();
        hint.Text = "打开小程序导出的 ZIP（可一次选择多个分包）\n" +
                    "自动读取 data.json、奖状、常用证件与简历草稿\n" +
                    "无需联网；保留奖状库、常用证件、简历预览和 PDF 导出";
        hint.Location = new Point(42, 126);
        hint.Size = new Size(540, 86);
        hint.ForeColor = Secondary;
        hint.Font = new Font("Microsoft YaHei UI", 10F);
        _emptyCard.Controls.Add(hint);
        _btnEmptyOpen = MakeButton("打开数据 ZIP", true);
        _btnEmptyOpen.Size = new Size(190, 42);
        _btnEmptyOpen.Location = new Point(42, 238);
        _btnEmptyOpen.Click += delegate { OpenZips(true); };
        _emptyCard.Controls.Add(_btnEmptyOpen);
        Label drag = new Label();
        drag.Text = "也可以把 ZIP 直接拖进窗口";
        drag.Location = new Point(254, 250);
        drag.Size = new Size(320, 24);
        drag.ForeColor = Secondary;
        _emptyCard.Controls.Add(drag);
    }

    private void BuildStatusStrip()
    {
        Panel strip = new Panel();
        strip.Dock = DockStyle.Fill;
        strip.BackColor = SoftBg;
        _statusLabel = new Label();
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.Text = "打开小程序导出的 ZIP 即可离线查看";
        _statusLabel.TextAlign = ContentAlignment.MiddleCenter;
        _statusLabel.ForeColor = Secondary;
        strip.Controls.Add(_statusLabel);
        _root.Controls.Add(strip, 0, 3);
    }

    private void BuildTabBar()
    {
        _tabBar = new TabBar();
        _tabBar.Dock = DockStyle.Fill;
        _tabBar.SelectionChanged += delegate {
            if (!_settingTab) SetTab(_tabBar.SelectedIndex);
        };
        _root.Controls.Add(_tabBar, 0, 4);
    }

    private void CenterEmptyCard()
    {
        if (_emptyCard == null || _emptyPanel == null) return;
        _emptyCard.Left = Math.Max(0, (_emptyPanel.ClientSize.Width - _emptyCard.Width) / 2);
        _emptyCard.Top = Math.Max(0, (_emptyPanel.ClientSize.Height - _emptyCard.Height) / 2 - 10);
    }

    private void CenterHomeCard()
    {
        if (_homeCard == null || _homeOverview == null) return;
        _homeCard.Left = Math.Max(0, (_homeOverview.ClientSize.Width - _homeCard.Width) / 2);
        _homeCard.Top = Math.Max(0, (_homeOverview.ClientSize.Height - _homeCard.Height) / 2 - 10);
    }

    private Button MakeButton(string text, bool primary)
    {
        Button button = new Button();
        button.Text = text;
        button.Size = new Size(120, 34);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.Cursor = Cursors.Hand;
        if (primary)
        {
            button.BackColor = Primary;
            button.ForeColor = Color.White;
        }
        else
        {
            button.BackColor = Color.FromArgb(226, 232, 243);
            button.ForeColor = Primary;
        }
        button.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
        return button;
    }

    private void BuildWorker()
    {
        _worker = new BackgroundWorker();
        _worker.WorkerReportsProgress = true;
        _worker.WorkerSupportsCancellation = true;
        _worker.DoWork += Worker_DoWork;
        _worker.ProgressChanged += Worker_ProgressChanged;
        _worker.RunWorkerCompleted += Worker_Completed;
    }

    private void SetTab(int index)
    {
        if (_zip == null && index != 0)
        {
            _statusLabel.Text = "请先打开小程序导出的 ZIP。";
            index = 0;
        }
        _settingTab = true;
        _tabBar.SelectedIndex = index;
        _settingTab = false;
        _tab = index;
        _homeView.Visible = index == 0;
        _libraryView.Visible = index == 1;
        _documentsView.Visible = index == 2;
        _reportView.Visible = index == 3;
        bool hasData = _zip != null;
        _btnEditChild.Visible = hasData;
        _btnAddAward.Visible = hasData && index == 1;
        _btnAddDoc.Visible = hasData && index == 2;
        _templateChip.Visible = hasData && index == 3;
        _searchBox.Visible = hasData && index == 1;
        _yearCombo.Visible = hasData && index == 1;
        _docTypeCombo.Visible = hasData && index == 2;
        _pageLabel.Visible = hasData && index == 3;
        _btnPrev.Visible = hasData && index == 3;
        _btnNext.Visible = hasData && index == 3;
        RefreshCurrentTab();
        UpdateButtons();
    }

    private void RefreshCurrentTab()
    {
        if (_zip == null)
        {
            RefreshHome();
            return;
        }
        if (_tab == 0) RefreshHome();
        else if (_tab == 1) RefreshLibrary();
        else if (_tab == 2) RefreshDocuments();
        else
        {
            if (_renderedChildId != _currentChildId || _pages == null) RenderChild(_currentChildId);
            else UpdatePageLabel();
        }
    }

    private void RefreshHome()
    {
        bool hasData = _zip != null;
        _emptyPanel.Visible = !hasData;
        _homeOverview.Visible = hasData;
        if (!hasData) { CenterEmptyCard(); return; }
        CenterHomeCard();
        _homeSummary.Text = "孩子档案：" + _zip.Children.Length + " 个\n" +
            "奖状记录：" + _zip.Awards.Length + " 张\n" +
            "常用证件：" + _zip.Documents.Length + " 张\n" +
            "简历草稿：" + _zip.Resumes.Length + " 份";
    }

    private void UpdateButtons()
    {
        bool hasData = _zip != null && _zip.Children.Length > 0;
        _btnOpen.Enabled = !_busy;
        _btnAdd.Enabled = !_busy && hasData;
        _btnEmptyOpen.Enabled = !_busy;
        _btnEditChild.Enabled = !_busy && hasData;
        _btnAddAward.Enabled = !_busy && hasData;
        _btnAddDoc.Enabled = !_busy && hasData;
        _btnExportTop.Enabled = !_busy && _pages != null && _pages.Count > 0;
        _btnPrev.Enabled = !_busy && _tab == 3 && _pages != null && _currentPage > 0;
        _btnNext.Enabled = !_busy && _tab == 3 && _pages != null && _currentPage < _pages.Count - 1;
        _childCombo.Enabled = !_busy && hasData;
        _searchBox.Enabled = !_busy;
        _yearCombo.Enabled = !_busy;
        _docTypeCombo.Enabled = !_busy;
    }

    private void MainForm_DragEnter(object sender, DragEventArgs e)
    {
        if (_busy) { e.Effect = DragDropEffects.None; return; }
        e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void MainForm_DragDrop(object sender, DragEventArgs e)
    {
        if (_busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
        List<string> zips = new List<string>();
        foreach (string file in files)
            if (String.Equals(Path.GetExtension(file), ".zip", StringComparison.OrdinalIgnoreCase)) zips.Add(file);
        if (zips.Count == 0) { MessageBox.Show("请拖入小程序导出的 ZIP 文件。", "提示"); return; }
        LoadPaths(zips.ToArray(), true);
    }

    private void OpenZips(bool replace)
    {
        if (_busy) return;
        OpenFileDialog dialog = new OpenFileDialog();
        dialog.Title = replace ? "打开数据 ZIP" : "添加数据分包";
        dialog.Filter = "数据导出包 (*.zip)|*.zip|所有文件 (*.*)|*.*";
        dialog.Multiselect = true;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        LoadPaths(dialog.FileNames, true);
    }

    private void LoadPaths(string[] paths, bool replace)
    {
        if (_zip != null && MessageBox.Show(this,
            "导入会重建 data 目录，原来的数据会备份为 data.bak。是否继续？",
            "确认导入", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Cursor previous = Cursor;
        Cursor = Cursors.WaitCursor;
        _statusLabel.Text = "正在导入 ZIP 到 data 目录…";
        Application.DoEvents();
        try
        {
            DataStore.ImportZips(paths, _dataRoot, true);
            DataStore store = new DataStore();
            store.LoadFolder(_dataRoot);
            _zip = store;
            PopulateChildren();
            _statusLabel.Text = "已导入 " + _zip.Children.Length + " 个孩子档案 · " +
                _zip.Awards.Length + " 张奖状 · " + _zip.Documents.Length + " 张证件 · " +
                _zip.Resumes.Length + " 份简历草稿 · 数据目录：" + _dataRoot;
            SetTab(_initialTab);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERR " + ex.GetType().Name + ": " + ex.Message);
            MessageBox.Show(this, "导入失败：" + ex.Message, "无法打开数据", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = "导入失败，请检查 ZIP 是否来自小程序的“数据导出”。";
        }
        finally
        {
            Cursor = previous;
            UpdateButtons();
        }
    }

    private void PopulateChildren()
    {
        _populating = true;
        _childCombo.Items.Clear();
        foreach (object raw in _zip.Children)
        {
            Dictionary<string, object> child = J.Obj(raw);
            string name = J.Str(J.Get(child, "name"));
            if (name.Length == 0) name = J.Str(J.Get(child, "nickname"));
            if (name.Length == 0) name = "未命名孩子";
            _childCombo.Items.Add(new ChildItem {
                Id = J.Str(J.Get(child, "_id")), Text = name
            });
        }
        _populating = false;
        if (_childCombo.Items.Count > 0)
        {
            _childCombo.SelectedIndex = 0;
            ChildItem first = (ChildItem)_childCombo.SelectedItem;
            _currentChildId = first.Id;
        }
        _keyword = "";
        _selectedYear = "";
        _selectedDocType = "";
        _renderedChildId = "";
        _pages = null;
    }

    private void ChildCombo_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (_populating || _childCombo.SelectedIndex < 0) return;
        ChildItem item = _childCombo.SelectedItem as ChildItem;
        if (item == null || item.Id == _currentChildId) return;
        _currentChildId = item.Id;
        _keyword = "";
        _selectedYear = "";
        _selectedDocType = "";
        _renderedChildId = "";
        _pages = null;
        RefreshCurrentTab();
    }

    private Dictionary<string, object> CurrentChild()
    {
        foreach (object raw in _zip.Children)
        {
            Dictionary<string, object> child = J.Obj(raw);
            if (J.Str(J.Get(child, "_id")) == _currentChildId) return child;
        }
        return null;
    }

    private void RefreshChildComboText()
    {
        foreach (object raw in _childCombo.Items)
        {
            ChildItem item = raw as ChildItem;
            if (item == null || item.Id != _currentChildId) continue;
            item.Text = _zip.GetChildName(_currentChildId);
            _childCombo.Refresh();
            return;
        }
    }

    private void EditChild_Click(object sender, EventArgs e)
    {
        if (_zip == null || _currentChildId.Length == 0) return;
        Dictionary<string, object> child = CurrentChild();
        if (child == null) return;
        ChildEditForm form = new ChildEditForm(child);
        if (form.ShowDialog(this) != DialogResult.OK || form.Values == null) return;
        try
        {
            _zip.UpdateChild(form.Values, form.AvatarPath);
            RefreshChildComboText();
            _renderedChildId = "";
            _pages = null;
            RefreshCurrentTab();
            _statusLabel.Text = "孩子档案已保存到 " + _dataRoot;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "保存失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AddAward_Click(object sender, EventArgs e)
    {
        if (_zip == null || _currentChildId.Length == 0) return;
        AwardEditForm form = new AwardEditForm();
        if (form.ShowDialog(this) != DialogResult.OK || form.Values == null) return;
        try
        {
            form.Values["child_id"] = _currentChildId;
            _zip.AddAward(form.Values, form.ImagePath);
            _renderedChildId = "";
            _pages = null;
            RefreshLibrary();
            _statusLabel.Text = "奖状已添加到 " + _dataRoot;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "添加失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AddDoc_Click(object sender, EventArgs e)
    {
        if (_zip == null || _currentChildId.Length == 0) return;
        List<string> names = new List<string>();
        foreach (Dictionary<string, object> row in RowsForCurrentChild(_zip.Documents))
        {
            string name = J.Str(J.Get(row, "title"));
            if (name.Length == 0) name = J.Str(J.Get(row, "name"));
            if (name.Length == 0) name = J.Str(J.Get(row, "doc_type"));
            if (name.Length == 0) name = J.Str(J.Get(row, "type"));
            if (name.Length > 0) names.Add(name);
        }
        DocumentEditForm form = new DocumentEditForm(names);
        if (form.ShowDialog(this) != DialogResult.OK || form.Values == null) return;
        try
        {
            form.Values["child_id"] = _currentChildId;
            _zip.AddDocument(form.Values, form.ImagePath);
            RefreshDocuments();
            _statusLabel.Text = "证件已添加到 " + _dataRoot;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "添加失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private List<Dictionary<string, object>> RowsForCurrentChild(object[] rows)
    {
        List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
        foreach (object raw in rows)
        {
            Dictionary<string, object> row = J.Obj(raw);
            string childId = J.Str(J.Get(row, "child_id"));
            if (childId.Length == 0 || childId == _currentChildId) result.Add(row);
        }
        return result;
    }

    private string PickFile(params string[] ids)
    {
        foreach (string id in ids)
        {
            if (!String.IsNullOrEmpty(id) && _zip.HasFile(id)) return id;
        }
        return ids.Length > 0 ? ids[0] : "";
    }

    private Button MakeChip(string text, bool active, EventHandler click)
    {
        Button chip = new Button();
        chip.Text = text;
        chip.FlatStyle = FlatStyle.Flat;
        chip.FlatAppearance.BorderSize = 0;
        chip.Cursor = Cursors.Hand;
        chip.Font = new Font("Microsoft YaHei UI", 9F, active ? FontStyle.Bold : FontStyle.Regular);
        chip.BackColor = active ? Primary : Color.FromArgb(238, 241, 247);
        chip.ForeColor = active ? Color.White : Secondary;
        chip.AutoSize = true;
        chip.MinimumSize = new Size(52, 28);
        chip.Padding = new Padding(10, 2, 10, 2);
        chip.Margin = new Padding(0, 0, 10, 0);
        chip.Region = new Region(CardPaths.Rounded(new Rectangle(0, 0, 100, 28), 14));
        chip.Click += click;
        return chip;
    }

    private void RefreshLibrary()
    {
        if (_zip == null) return;
        List<Dictionary<string, object>> all = RowsForCurrentChild(_zip.Awards);
        all.Sort(delegate(Dictionary<string, object> a, Dictionary<string, object> b) {
            return String.CompareOrdinal(J.Str(J.Get(b, "award_date")), J.Str(J.Get(a, "award_date")));
        });

        List<string> years = new List<string>();
        foreach (Dictionary<string, object> award in all)
        {
            string year = J.Str(J.Get(award, "year"));
            if (year.Length == 0)
            {
                string date = J.Str(J.Get(award, "award_date"));
                if (date.Length >= 4) year = date.Substring(0, 4);
            }
            if (year.Length == 4 && !years.Contains(year)) years.Add(year);
        }
        years.Sort(delegate(string a, string b) { return String.CompareOrdinal(b, a); });
        if (_selectedYear.Length > 0 && !years.Contains(_selectedYear)) _selectedYear = "";

        _settingYear = true;
        _yearCombo.Items.Clear();
        _yearCombo.Items.Add("全部年份");
        foreach (string year in years) _yearCombo.Items.Add(year);
        int yearIndex = _selectedYear.Length > 0 ? _yearCombo.Items.IndexOf(_selectedYear) : 0;
        if (yearIndex < 0) { yearIndex = 0; _selectedYear = ""; }
        _yearCombo.SelectedIndex = yearIndex;
        _settingYear = false;

        List<Dictionary<string, object>> filtered = new List<Dictionary<string, object>>();
        string kw = _keyword.Trim().ToLowerInvariant();
        foreach (Dictionary<string, object> award in all)
        {
            if (_selectedYear.Length > 0)
            {
                string date = J.Str(J.Get(award, "award_date"));
                string year = J.Str(J.Get(award, "year"));
                if (year.Length == 0 && date.Length >= 4) year = date.Substring(0, 4);
                if (year != _selectedYear) continue;
            }
            if (kw.Length > 0)
            {
                string hay = (J.Str(J.Get(award, "title")) + " " + J.Str(J.Get(award, "issuer")) + " " +
                    J.Str(J.Get(award, "raw_text"))).ToLowerInvariant();
                if (hay.IndexOf(kw, StringComparison.Ordinal) < 0) continue;
            }
            filtered.Add(award);
        }
        _libraryCount.Text = "共 " + filtered.Count + " 张 · 已按时间倒序" +
            (_selectedYear.Length > 0 ? " · " + _selectedYear + " 年" : "") +
            (_keyword.Length > 0 ? " · 搜索「" + _keyword + "」" : "");
        FillCatalog(_awardGrid, filtered, true);
    }

    private void RefreshDocuments()
    {
        if (_zip == null) return;
        List<Dictionary<string, object>> all = RowsForCurrentChild(_zip.Documents);
        List<string> present = new List<string>();
        foreach (Dictionary<string, object> doc in all)
        {
            string type = J.Str(J.Get(doc, "type"));
            if (type.Length > 0 && !present.Contains(type)) present.Add(type);
        }
        if (_selectedDocType.Length > 0 && !present.Contains(_selectedDocType)) _selectedDocType = "";

        _settingDocType = true;
        _docTypeCombo.Items.Clear();
        _docTypeCombo.Items.Add("全部类型");
        foreach (string type in DocumentTypes)
        {
            if (present.Contains(type)) _docTypeCombo.Items.Add(type);
        }
        foreach (string type in present)
        {
            if (Array.IndexOf(DocumentTypes, type) < 0) _docTypeCombo.Items.Add(type);
        }
        int typeIndex = _selectedDocType.Length > 0 ? _docTypeCombo.Items.IndexOf(_selectedDocType) : 0;
        if (typeIndex < 0) { typeIndex = 0; _selectedDocType = ""; }
        _docTypeCombo.SelectedIndex = typeIndex;
        _settingDocType = false;

        List<Dictionary<string, object>> filtered = new List<Dictionary<string, object>>();
        foreach (Dictionary<string, object> doc in all)
        {
            if (_selectedDocType.Length == 0 || J.Str(J.Get(doc, "type")) == _selectedDocType) filtered.Add(doc);
        }
        _docCount.Text = filtered.Count + " 张证件" +
            (_selectedDocType.Length > 0 ? " · " + _selectedDocType : "") +
            " · 点击可查看大图并另存为图片";
        FillCatalog(_docGrid, filtered, false);
    }

    private void FillCatalog(FlowLayoutPanel panel, List<Dictionary<string, object>> rows, bool awards)
    {
        foreach (Control control in panel.Controls) control.Dispose();
        panel.Controls.Clear();
        foreach (Dictionary<string, object> row in rows)
        {
            if (awards)
            {
                string fileId = PickFile(J.Str(J.Get(row, "thumb_fileid")), J.Str(J.Get(row, "image_fileid")));
                AwardCard card = new AwardCard(_zip, row, fileId);
                Dictionary<string, object> captured = row;
                card.Open += delegate { ShowAwardDetail(captured); };
                panel.Controls.Add(card);
            }
            else
            {
                string fileId = PickFile(J.Str(J.Get(row, "file_id")));
                DocumentCard card = new DocumentCard(_zip, row, fileId);
                Dictionary<string, object> captured = row;
                card.Open += delegate { ShowDocumentDetail(captured); };
                panel.Controls.Add(card);
            }
        }
        LayoutCatalogGrids();
    }

    private void LayoutCatalogGrids()
    {
        LayoutGrid(_awardGrid, 226);
        LayoutGrid(_docGrid, 216);
    }

    private void LayoutGrid(FlowLayoutPanel panel, int height)
    {
        if (panel == null || panel.Controls.Count == 0) return;
        int available = Math.Max(260, panel.ClientSize.Width - panel.Padding.Left - panel.Padding.Right);
        int width = Math.Max(220, Math.Min(340, (available - 16) / 2));
        foreach (Control control in panel.Controls)
        {
            control.Size = new Size(width, height);
            control.Margin = new Padding(8, 8, 8, 8);
        }
    }

    private void ShowAwardDetail(Dictionary<string, object> award)
    {
        string fileId = PickFile(J.Str(J.Get(award, "image_fileid")), J.Str(J.Get(award, "thumb_fileid")));
        byte[] bytes = _zip.GetBytes(fileId);
        List<string> lines = new List<string>();
        string title = J.Str(J.Get(award, "title"));
        lines.Add(title.Length > 0 ? title : "未命名奖状");
        string meta = CatalogText.AwardMeta(award);
        string issuer = J.Str(J.Get(award, "issuer")).Trim();
        if (issuer.Length > 0) meta += (meta.Length > 0 ? " · " : "") + issuer;
        string category = J.Str(J.Get(award, "category")).Trim();
        if (category.Length > 0) meta += (meta.Length > 0 ? " · " : "") + category;
        if (meta.Length > 0) lines.Add(meta);
        string remark = J.Str(J.Get(award, "remark")).Trim();
        if (remark.Length > 0) lines.Add("备注：" + remark);
        string ocr = J.Str(J.Get(award, "raw_text"));
        if (ocr.Trim().Length == 0) ocr = null;
        byte[] original = null;
        string originalId = J.Str(J.Get(award, "original_fileid"));
        if (!String.IsNullOrEmpty(originalId) && originalId != fileId)
            original = _zip.GetBytes(originalId);
        ImageViewerForm viewer = new ImageViewerForm("奖状详情", "奖状库", lines.ToArray(), bytes,
            SafeFileName(title) + ".jpg", ocr, original, SafeFileName(title) + "_原图.jpg");
        viewer.ShowDialog(this);
    }

    private void ShowDocumentDetail(Dictionary<string, object> doc)
    {
        string fileId = PickFile(J.Str(J.Get(doc, "file_id")));
        byte[] bytes = _zip.GetBytes(fileId);
        string type = J.Str(J.Get(doc, "type"));
        string note = J.Str(J.Get(doc, "note"));
        if (note.Length == 0) note = "暂无备注";
        ImageViewerForm viewer = new ImageViewerForm("常用证件", "常用证件",
            new string[] { "证件类型：" + type, note }, bytes, SafeFileName(type) + ".jpg");
        viewer.ShowDialog(this);
    }

    private void RenderChild(string childId)
    {
        if (_busy || _zip == null) return;
        _busy = true;
        _pages = null;
        ClearCards();
        _statusLabel.Text = "正在排版…";
        UpdateButtons();
        _worker.RunWorkerAsync(childId);
    }

    private void Worker_DoWork(object sender, DoWorkEventArgs e)
    {
        BackgroundWorker worker = (BackgroundWorker)sender;
        string childId = (string)e.Argument;
        string name;
        Dictionary<string, object> doc = ResumeBuilder.Build(_zip, childId, out name);
        object[] pages = J.Arr(J.Get(doc, "pages"));
        int maxPages = J.Int(J.Get(J.Obj(J.Get(doc, "meta")), "maxPages"), 20);
        if (pages.Length > maxPages) throw new InvalidOperationException("简历页数超过 " + maxPages + " 页。");
        List<byte[]> rendered = new List<byte[]>();
        for (int i = 0; i < pages.Length; i++)
        {
            if (worker.CancellationPending) { e.Cancel = true; return; }
            rendered.Add(Renderer.RenderPage(doc, _zip, i));
            worker.ReportProgress((i + 1) * 100 / Math.Max(1, pages.Length),
                "正在排版 " + (i + 1) + "/" + pages.Length + " 页…");
        }
        RenderResult result = new RenderResult();
        result.Pages = rendered;
        result.ChildName = name;
        result.ChildId = childId;
        e.Result = result;
    }

    private void Worker_ProgressChanged(object sender, ProgressChangedEventArgs e)
    {
        _statusLabel.Text = J.Str(e.UserState);
    }

    private void Worker_Completed(object sender, RunWorkerCompletedEventArgs e)
    {
        _busy = false;
        if (e.Cancelled)
        {
            _statusLabel.Text = "已取消排版。";
        }
        else if (e.Error != null)
        {
            MessageBox.Show(this, "排版失败：" + e.Error.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = "排版失败。";
        }
        else
        {
            RenderResult result = (RenderResult)e.Result;
            _pages = result.Pages;
            _childName = result.ChildName;
            _renderedChildId = result.ChildId;
            DisplayPages();
            _statusLabel.Text = "已完成 · 共 " + _pages.Count + " 页 · A4 标准模板";
            if (_renderedChildId != _currentChildId) RenderChild(_currentChildId);
        }
        UpdateButtons();
    }

    private void ClearCards()
    {
        foreach (PageCard card in _cards) card.Dispose();
        _cards.Clear();
        _scroller.Controls.Clear();
    }

    private void DisplayPages()
    {
        ClearCards();
        if (_pages == null) return;
        for (int i = 0; i < _pages.Count; i++)
        {
            PageCard card = new PageCard(_pages[i], i + 1, _pages.Count);
            _cards.Add(card);
            _scroller.Controls.Add(card);
        }
        _currentPage = 0;
        LayoutCards();
        UpdatePageLabel();
    }

    private void LayoutCards()
    {
        if (_cards.Count == 0) return;
        int contentWidth = Math.Max(320, _scroller.ClientSize.Width - 40);
        int cardWidth = Math.Min(620, Math.Max(320, contentWidth - 12));
        int cardHeight = (int)Math.Round(cardWidth * 1754.0 / 1240.0) + 34;
        int margin = Math.Max(0, (contentWidth - cardWidth) / 2);
        foreach (PageCard card in _cards)
        {
            card.Size = new Size(cardWidth, cardHeight);
            card.Margin = new Padding(margin, 6, margin, 12);
        }
        _cardStep = cardHeight + 18;
    }

    private void UpdatePageFromScroll()
    {
        if (_cards.Count == 0) return;
        int y = -_scroller.AutoScrollPosition.Y;
        int index = Math.Max(0, Math.Min(_cards.Count - 1, (y + 20) / Math.Max(1, _cardStep)));
        if (index != _currentPage)
        {
            _currentPage = index;
            UpdatePageLabel();
            UpdateButtons();
        }
    }

    private void UpdatePageLabel()
    {
        int total = _pages == null ? 0 : _pages.Count;
        _pageLabel.Text = total == 0 ? "第 0 / 0 页" :
            "第 " + (_currentPage + 1) + " / " + total + " 页 · 上下滚动浏览";
    }

    private void GoToPage(int index)
    {
        if (_pages == null || _cards.Count == 0) return;
        index = Math.Max(0, Math.Min(_pages.Count - 1, index));
        _scroller.AutoScrollPosition = new Point(0, index * _cardStep);
        _currentPage = index;
        UpdatePageLabel();
        UpdateButtons();
    }

    private void ExportPdf()
    {
        if (_busy || _pages == null || _pages.Count == 0) return;
        SaveFileDialog dialog = new SaveFileDialog();
        dialog.Filter = "PDF 文件 (*.pdf)|*.pdf";
        string name = _childName.Length > 0 ? _childName : "孩子";
        dialog.FileName = SafeFileName(name + "入学简历.pdf");
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            PdfWriter.Write(dialog.FileName, _pages, 1240, 1754);
            _statusLabel.Text = "PDF 已导出：" + dialog.FileName;
            if (MessageBox.Show(this, "PDF 已导出，是否现在打开？\n" + dialog.FileName,
                "导出成功", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string SafeFileName(string name)
    {
        foreach (char ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch, '_');
        if (name.Length == 0) name = "图片";
        return name;
    }

    private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (_busy && _worker != null)
        {
            _worker.CancelAsync();
            e.Cancel = true;
        }
    }
}
