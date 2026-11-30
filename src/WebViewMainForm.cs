using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal class WebViewMainForm : Form
{
    private WebView2 _web;
    private DataStore _store = new DataStore();
    private string _dataRoot;
    private int _tab;
    private string _currentChildId = "";
    private string _keyword = "";
    private string _selectedYear = "";
    private string _selectedDocType = "";
    private List<byte[]> _pages = new List<byte[]>();
    private string _childName = "";
    private string _renderedChildId = "";
    private int _currentPage;
    private int _pageVersion;
    private string _status = "";
    private BackgroundWorker _worker;
    private bool _busy;
    private string _initialZip;
    private int _initialTab;
    private string _pagesRoot;
    private System.IO.Stream _iconStream;

    public WebViewMainForm(string initialZip = null, int initialTab = 0)
    {
        _initialZip = initialZip;
        _initialTab = initialTab;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "家有奖状 · 入学简历";
        MinimumSize = new Size(960, 720);
        Size = new Size(1180, 780);
        BackColor = Color.FromArgb(239, 242, 247);
        Font = new Font("Microsoft YaHei UI", 9F);
        try
        {
            var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Homnor.AppIcon.ico");
            if (stream != null) { _iconStream = stream; this.Icon = new Icon(stream); }
        }
        catch { }
        FormClosing += WebViewMainForm_FormClosing;
        Shown += WebViewMainForm_Shown;
        Load += delegate { InitializeAsync(); };
    }

    private void WebViewMainForm_Shown(object sender, EventArgs e)
    {
        if (!String.IsNullOrEmpty(_initialZip))
        {
            string zip = _initialZip;
            _initialZip = null;
            _tab = Math.Max(0, Math.Min(3, _initialTab));
            LoadPaths(new string[] { zip }, true);
            return;
        }
        _tab = Math.Max(0, Math.Min(3, _initialTab));
        _dataRoot = AppPaths.PrepareDataRoot();
        string error = DataStore.Validate(_dataRoot);
        if (error == null)
        {
            try
            {
                _store = new DataStore();
                _store.LoadFolder(_dataRoot);
                _currentChildId = ChildIdAt(0);
                _tab = Math.Max(0, Math.Min(3, _initialTab));
                _status = "已载入 data 目录";
            }
            catch (Exception ex)
            {
                _status = "data 目录读取失败：" + ex.Message;
            }
        }
        else
        {
            _store = new DataStore();
            _status = error;
        }
        SendState();
    }

    private async void InitializeAsync()
    {
        _web = new WebView2();
        _web.Dock = DockStyle.Fill;
        Controls.Add(_web);
        _web.CoreWebView2InitializationCompleted += delegate (object s, CoreWebView2InitializationCompletedEventArgs e) {
            if (!e.IsSuccess)
                MessageBox.Show(this, "WebView2 初始化失败：" + e.InitializationException.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        try
        {
            string userData = AppPaths.WebView2Root;
            Directory.CreateDirectory(userData);
            CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, userData);
            await _web.EnsureCoreWebView2Async(environment);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "WebView2 启动失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        _web.CoreWebView2.Settings.IsScriptEnabled = true;
        _web.CoreWebView2.Settings.IsWebMessageEnabled = true;
        _web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        _web.CoreWebView2.Settings.AreDevToolsEnabled = false;
        _web.CoreWebView2.NewWindowRequested += delegate (object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
        _web.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
        _web.CoreWebView2.NavigationCompleted += delegate { SendState(); };
        if (!String.IsNullOrEmpty(_dataRoot) && Directory.Exists(_dataRoot))
            _web.CoreWebView2.SetVirtualHostNameToFolderMapping("homnor.local", _dataRoot, CoreWebView2HostResourceAccessKind.Allow);
        string html = WebViewRuntime.ReadUtf8Resource("Homnor.Web.index.html");
        _web.CoreWebView2.NavigateToString(html);
    }

    private void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        object parsed = J.Parse(e.WebMessageAsJson);
        if (parsed is string) parsed = J.Parse((string)parsed);
        Dictionary<string, object> message = J.Obj(parsed);
        string type = J.Str(J.Get(message, "type"));
        if (type == "ready")
        {
            SendState();
            // 默认启动就是报告页：前端就绪后主动排版一次，否则会一直停在占位界面
            if (_tab == 3 && !_busy && (_pages.Count == 0 || _renderedChildId != _currentChildId))
                RenderChild();
            return;
        }
        if (type == "openZip") { OpenZips(); return; }
        if (type == "selectChild")
        {
            _currentChildId = J.Str(J.Get(message, "id"));
            _keyword = "";
            _selectedYear = "";
            _selectedDocType = "";
            if (_tab == 3) RenderChild();
            SendState();
            return;
        }
        if (type == "setTab") { _tab = J.Int(J.Get(message, "tab"), 0); if (_tab == 3) RenderChild(); SendState(); return; }
        if (type == "search") { _keyword = J.Str(J.Get(message, "keyword")).Trim(); SendState(); return; }
        if (type == "setYear") { _selectedYear = J.Str(J.Get(message, "year")); SendState(); return; }
        if (type == "setDocType") { _selectedDocType = J.Str(J.Get(message, "docType")); SendState(); return; }
        if (type == "editChild") { EditChild(); return; }
        if (type == "saveResume") { SaveResumeFromWeb(J.Obj(J.Get(message, "data"))); return; }
        if (type == "addAward") { AddAward(); return; }
        if (type == "addDocument") { AddDocument(); return; }
        if (type == "viewAward") { ViewAward(J.Str(J.Get(message, "id"))); return; }
        if (type == "viewDocument") { ViewDocument(J.Str(J.Get(message, "id"))); return; }
        if (type == "savePdf") { ExportPdf(); return; }
        if (type == "prevPage") { _currentPage = Math.Max(0, _currentPage - 1); SendPages(); return; }
        if (type == "nextPage") { _currentPage = Math.Min(Math.Max(0, _pages.Count - 1), _currentPage + 1); SendPages(); return; }
        if (type == "syncPage")
        {
            int page = J.Int(J.Get(message, "page"), 0);
            _currentPage = Math.Max(0, Math.Min(Math.Max(0, _pages.Count - 1), page));
            return;
        }
    }

    private void Send(string type, Dictionary<string, object> payload)
    {
        if (_web == null || _web.CoreWebView2 == null) return;
        Dictionary<string, object> message = new Dictionary<string, object>();
        message["type"] = type;
        foreach (KeyValuePair<string, object> pair in payload) message[pair.Key] = pair.Value;
        string json = J.Stringify(message);
        _web.CoreWebView2.PostWebMessageAsJson(json);
    }

    private void SendToast(string text)
    {
        _status = text;
        Send("toast", new Dictionary<string, object> { { "text", text } });
    }

    private void SendState()
    {
        if (_web == null || _web.CoreWebView2 == null) return;
        Dictionary<string, object> child = CurrentChild();
        if (child != null && String.IsNullOrEmpty(_currentChildId)) _currentChildId = J.Str(J.Get(child, "_id"));
        _childName = child == null ? "" : DataStore.SafeName(J.Str(J.Get(child, "name")), "孩子档案");
        List<object> rows = RowsForCurrentChild(_store.Awards);
        List<object> docs = RowsForCurrentChild(_store.Documents);

        List<object> children = new List<object>();
        foreach (object rawChild in _store.Children)
        {
            Dictionary<string, object> row = J.Obj(rawChild);
            string name = DataStore.SafeName(J.Str(J.Get(row, "name")), "未命名");
            string avatarId = PickFile(J.Str(J.Get(row, "avatar_fileid")), "");
            children.Add(new Dictionary<string, object> {
                { "id", J.Str(J.Get(row, "_id")) },
                { "text", name },
                { "avatarUrl", UrlFor(avatarId) }
            });
        }

        HashSet<string> years = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> docTypes = new HashSet<string>(StringComparer.Ordinal);
        foreach (object raw in rows) years.Add(YearOf(J.Obj(raw)));
        foreach (object raw in docs) docTypes.Add(J.Str(J.Get(J.Obj(raw), "doc_type")));

        List<object> awardList = new List<object>();
        foreach (object raw in rows)
            awardList.Add(AwardItem(J.Obj(raw)));
        List<object> docList = new List<object>();
        foreach (object raw in docs)
        {
            Dictionary<string, object> row = J.Obj(raw);
            Dictionary<string, object> item = J.Shallow(row);
            item["fileUrl"] = UrlFor(PickFile(J.Str(J.Get(row, "file_id")), ""));
            docList.Add(item);
        }

        int resumeCount = 0;
        foreach (object raw in _store.Resumes)
            if (J.Str(J.Get(J.Obj(raw), "child_id")) == _currentChildId) resumeCount++;

        List<object> resumeAwards = new List<object>();
        foreach (object raw in _store.Awards)
        {
            Dictionary<string, object> row = J.Obj(raw);
            if (J.Str(J.Get(row, "child_id")) != _currentChildId) continue;
            resumeAwards.Add(AwardItem(row));
        }

        Dictionary<string, object> resume = CurrentResume();

        Dictionary<string, object> counts = new Dictionary<string, object>();
        counts["children"] = _store.Children.Length;
        counts["awards"] = rows.Count;
        counts["documents"] = docs.Count;
        counts["resumes"] = resumeCount;

        Dictionary<string, object> state = new Dictionary<string, object>();
        state["tab"] = _tab;
        state["hasData"] = _store.Children.Length > 0;
        state["childId"] = _currentChildId;
        state["childName"] = _childName;
        state["keyword"] = _keyword;
        state["year"] = _selectedYear;
        state["docType"] = _selectedDocType;
        state["children"] = children;
        state["awards"] = awardList;
        state["documents"] = docList;
        state["years"] = new List<object>(years);
        state["docTypes"] = new List<object>(docTypes);
        state["counts"] = counts;
        state["resume"] = resume;
        state["resumeAwards"] = resumeAwards;
        state["status"] = _status;
        Send("state", state);
    }

    private Dictionary<string, object> AwardItem(Dictionary<string, object> row)
    {
        string thumbId = PickFile(J.Str(J.Get(row, "thumb_fileid")), J.Str(J.Get(row, "image_fileid")));
        string imageId = PickFile(J.Str(J.Get(row, "image_fileid")), J.Str(J.Get(row, "thumb_fileid")));
        Dictionary<string, object> item = J.Shallow(row);
        item["thumbUrl"] = UrlFor(thumbId);
        item["imageUrl"] = UrlFor(imageId);
        return item;
    }

    private Dictionary<string, object> CurrentResume()
    {
        if (String.IsNullOrEmpty(_currentChildId)) return null;
        Dictionary<string, object> best = null;
        string bestStamp = "";
        for (int i = 0; i < _store.Resumes.Length; i++)
        {
            Dictionary<string, object> row = J.Obj(_store.Resumes[i]);
            if (J.Str(J.Get(row, "child_id")) != _currentChildId) continue;
            string stamp = J.Str(J.Get(row, "updated_at"));
            if (String.CompareOrdinal(stamp, bestStamp) > 0) { best = row; bestStamp = stamp; }
        }
        if (best == null) return null;
        Dictionary<string, object> result = new Dictionary<string, object>();
        result["order"] = J.Arr(J.Get(best, "order"));
        result["data"] = J.Obj(J.Get(best, "data"));
        result["template"] = J.Str(J.Get(best, "template"));
        return result;
    }

    private void SendPages()
    {
        List<object> urls = new List<object>();
        if (_pagesRoot != null)
        {
            for (int i = 0; i < _pages.Count; i++)
                urls.Add("https://homnor.local/pages/p" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    ".png?v=" + _pageVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        Send("pages", new Dictionary<string, object> {
            { "pages", urls },
            { "page", _currentPage },
            { "total", _pages.Count },
            { "childName", _childName },
            { "status", _status }
        });
    }

    private string UrlFor(string fileId)
    {
        string relative = _store.GetRelativePath(fileId);
        if (String.IsNullOrEmpty(relative)) return "";
        return "https://homnor.local/" + relative.Replace('\\', '/');
    }

    private string PickFile(string fileId, string fallbackId)
    {
        if (!String.IsNullOrEmpty(fileId) && _store.HasFile(fileId)) return fileId;
        if (!String.IsNullOrEmpty(fallbackId) && _store.HasFile(fallbackId)) return fallbackId;
        return "";
    }

    private string YearOf(Dictionary<string, object> award)
    {
        string date = J.Str(J.Get(award, "award_date"));
        if (date.Length == 0) date = J.Str(J.Get(award, "date"));
        Match match = Regex.Match(date, "^(\\d{4})");
        return match.Success ? match.Groups[1].Value : "";
    }

    private Dictionary<string, object> CurrentChild()
    {
        for (int i = 0; i < _store.Children.Length; i++)
        {
            Dictionary<string, object> child = J.Obj(_store.Children[i]);
            if (J.Str(J.Get(child, "_id")) == _currentChildId) return child;
        }
        return _store.Children.Length > 0 ? J.Obj(_store.Children[0]) : null;
    }

    private string ChildIdAt(int index)
    {
        if (index < 0 || index >= _store.Children.Length) return "";
        return J.Str(J.Get(J.Obj(_store.Children[index]), "_id"));
    }

    private List<object> RowsForCurrentChild(object[] rows)
    {
        List<object> list = new List<object>();
        foreach (object raw in rows)
        {
            Dictionary<string, object> row = J.Obj(raw);
            if (J.Str(J.Get(row, "child_id")) != _currentChildId) continue;
            if (_keyword.Length > 0)
            {
                string hay = J.Str(J.Get(row, "title")) + " " + J.Str(J.Get(row, "issuer")) + " " + J.Str(J.Get(row, "remark")) + " " + J.Str(J.Get(row, "raw_text"));
                if (hay.IndexOf(_keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
            }
            if (J.Str(J.Get(row, "child_id")) != _currentChildId) continue;
            if (row.ContainsKey("award_date") || row.ContainsKey("date"))
            {
                if (_selectedYear.Length > 0 && YearOf(row) != _selectedYear) continue;
            }
            if (row.ContainsKey("doc_type") && _selectedDocType.Length > 0 &&
                J.Str(J.Get(row, "doc_type")) != _selectedDocType) continue;
            list.Add(row);
        }
        return list;
    }

    private void EditChild()
    {
        Dictionary<string, object> child = CurrentChild();
        if (child == null) return;
        Dictionary<string, object> original = J.Obj(J.Clone(child));
        using (ChildEditForm form = new ChildEditForm(child))
        {
            if (form.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                _store.UpdateChild(form.Values, form.AvatarPath);
                _currentChildId = J.Str(J.Get(form.Values, "_id"));
                if (_tab == 3) RenderChild();
                SendToast("已保存孩子档案。");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        SendState();
    }

    private void AddAward()
    {
        if (String.IsNullOrEmpty(_currentChildId)) return;
        using (AwardEditForm form = new AwardEditForm())
        {
            if (form.ShowDialog(this) != DialogResult.OK || form.Values == null) return;
            try
            {
                form.Values["child_id"] = _currentChildId;
                _store.AddAward(form.Values, form.ImagePath);
                SendToast("已添加奖状。");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        SendState();
    }

    private void AddDocument()
    {
        if (String.IsNullOrEmpty(_currentChildId)) return;
        List<string> names = new List<string>();
        foreach (object raw in RowsForCurrentChild(_store.Documents))
        {
            Dictionary<string, object> row = J.Obj(raw);
            string name = J.Str(J.Get(row, "title"));
            if (name.Length == 0) name = J.Str(J.Get(row, "name"));
            if (name.Length == 0) name = J.Str(J.Get(row, "doc_type"));
            if (name.Length == 0) name = J.Str(J.Get(row, "type"));
            if (name.Length > 0) names.Add(name);
        }
        using (DocumentEditForm form = new DocumentEditForm(names))
        {
            if (form.ShowDialog(this) != DialogResult.OK || form.Values == null) return;
            try
            {
                form.Values["child_id"] = _currentChildId;
                _store.AddDocument(form.Values, form.ImagePath);
                SendToast("已添加常用证件。");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        SendState();
    }

    private void ViewAward(string id)
    {
        foreach (object raw in _store.Awards)
        {
            Dictionary<string, object> award = J.Obj(raw);
            if (J.Str(J.Get(award, "_id")) != id) continue;
            byte[] bytes = _store.GetBytes(PickFile(J.Str(J.Get(award, "image_fileid")), J.Str(J.Get(award, "thumb_fileid"))));
            string title = J.Str(J.Get(award, "title"));
            List<string> lines = new List<string>();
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
            string shownId = PickFile(J.Str(J.Get(award, "image_fileid")), J.Str(J.Get(award, "thumb_fileid")));
            if (!String.IsNullOrEmpty(originalId) && originalId != shownId)
                original = _store.GetBytes(originalId);
            ImageViewerForm viewer = new ImageViewerForm("奖状详情", "奖状库", lines.ToArray(), bytes,
                SafeFileName(title) + ".jpg", ocr, original, SafeFileName(title) + "_原图.jpg");
            viewer.ShowDialog(this);
            return;
        }
    }

    private void ViewDocument(string id)
    {
        foreach (object raw in _store.Documents)
        {
            Dictionary<string, object> doc = J.Obj(raw);
            if (J.Str(J.Get(doc, "_id")) != id) continue;
            byte[] bytes = _store.GetBytes(PickFile(J.Str(J.Get(doc, "file_id")), ""));
            string type = J.Str(J.Get(doc, "type"));
            string note = J.Str(J.Get(doc, "note"));
            if (note.Length == 0) note = "暂无备注";
            ImageViewerForm viewer = new ImageViewerForm("常用证件", "常用证件",
                new string[] { "证件类型：" + type, note }, bytes, SafeFileName(type) + ".jpg");
            viewer.ShowDialog(this);
            return;
        }
    }

    private void OpenZips()
    {
        using (OpenFileDialog dialog = new OpenFileDialog())
        {
            dialog.Title = "打开小程序导出的数据 ZIP";
            dialog.Filter = "ZIP 数据文件 (*.zip)|*.zip|所有文件 (*.*)|*.*";
            dialog.Multiselect = true;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            LoadPaths(dialog.FileNames, false);
        }
    }

    private void LoadPaths(string[] archives, bool initial)
    {
        if (_busy) return;
        _busy = true;
        _worker = new BackgroundWorker();
        _worker.DoWork += delegate (object sender, DoWorkEventArgs e)
        {
            string error = null;
            try
            {
                string target = AppPaths.PrepareDataRoot();
                DataStore.ImportZips(archives, target, true);
                DataStore store = new DataStore();
                store.LoadFolder(target);
                _store = store;
                _dataRoot = target;
            }
            catch (Exception ex) { error = ex.Message; }
            e.Result = error;
        };
        _worker.RunWorkerCompleted += delegate (object sender, RunWorkerCompletedEventArgs e)
        {
            _busy = false;
            string error = e.Result as string;
            _worker = null;
            if (error != null)
            {
                MessageBox.Show(this, error, "导入失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _status = error;
            }
            else
            {
                _currentChildId = ChildIdAt(0);
                _keyword = "";
                _selectedYear = "";
                _selectedDocType = "";
                _status = initial ? "数据 ZIP 已解压到 data 目录，可以继续编辑或添加内容。" : "数据 ZIP 已导入。";
                if (_web != null && _web.CoreWebView2 != null && !String.IsNullOrEmpty(_dataRoot) && Directory.Exists(_dataRoot))
                    _web.CoreWebView2.SetVirtualHostNameToFolderMapping("homnor.local", _dataRoot, CoreWebView2HostResourceAccessKind.Allow);
                if (_tab == 3) RenderChild();
            }
            SendState();
        };
        _worker.RunWorkerAsync();
    }

    private void RenderChild()
    {
        if (_busy) return;
        _busy = true;
        _worker = new BackgroundWorker();
        _worker.DoWork += delegate (object sender, DoWorkEventArgs e)
        {
            string error = null;
            try
            {
                Dictionary<string, object> child = CurrentChild();
                string childId = child == null ? "" : J.Str(J.Get(child, "_id"));
                string name;
                Dictionary<string, object> doc = ResumeBuilder.Build(_store, childId, out name);
                object[] pageList = J.Arr(J.Get(doc, "pages"));
                int maxPages = J.Int(J.Get(J.Obj(J.Get(doc, "meta")), "maxPages"), 20);
                if (pageList.Length > maxPages) throw new InvalidOperationException("简历页数超过 " + maxPages + " 页。");
                _childName = name;
                _pages = new List<byte[]>();
                for (int page = 0; page < pageList.Length; page++)
                    _pages.Add(Renderer.RenderPage(doc, _store, page));
                _renderedChildId = childId;
                _currentPage = 0;
            }
            catch (Exception ex) { error = ex.Message; }
            e.Result = error;
        };
        _worker.RunWorkerCompleted += delegate (object sender, RunWorkerCompletedEventArgs e)
        {
            _busy = false;
            string error = e.Result as string;
            _worker = null;
            if (error != null)
            {
                SendToast("简历排版失败：" + error);
                return;
            }
            _pageVersion++;
            WritePages();
            SendPages();
        };
        _worker.RunWorkerAsync();
    }

    private void SaveResumeFromWeb(Dictionary<string, object> data)
    {
        if (String.IsNullOrEmpty(_currentChildId)) return;
        try
        {
            _store.SaveResume(_currentChildId, data);
            RenderChild();
            SendToast("已保存简历内容。");
        }
        catch (Exception ex)
        {
            SendToast("保存失败：" + ex.Message);
        }
        SendState();
    }

    private void WritePages()
    {
        try
        {
            if (_pagesRoot == null)
            {
                _pagesRoot = Path.Combine(_dataRoot, "pages");
                Directory.CreateDirectory(_pagesRoot);
            }
            for (int i = 0; i < _pages.Count; i++)
            {
                string path = Path.Combine(_pagesRoot, "p" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png");
                File.WriteAllBytes(path, _pages[i]);
            }
        }
        catch { }
    }

    private void ExportPdf()
    {
        if (_pages == null || _pages.Count == 0)
        {
            MessageBox.Show(this, "请先在报告页生成简历。", "无法导出", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        SaveFileDialog dialog = new SaveFileDialog();
        dialog.Filter = "PDF 文件 (*.pdf)|*.pdf";
        dialog.FileName = SafeFileName(String.IsNullOrEmpty(_childName) ? "入学简历" : _childName) + ".pdf";
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            PdfWriter.Write(dialog.FileName, _pages, 1240, 1754);
            MessageBox.Show(this, "PDF 已导出：\n" + dialog.FileName, "导出成功");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private string SafeFileName(string name)
    {
        string result = Regex.Replace(name ?? "", "[\\\\/:*?\"<>|]", "_");
        result = Regex.Replace(result, "\\s+", " ").Trim();
        return result.Length > 0 ? result : "未命名";
    }

    private void WebViewMainForm_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (_worker != null && _worker.IsBusy) _worker.CancelAsync();
    }

}
