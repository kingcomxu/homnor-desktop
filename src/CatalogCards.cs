using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal class HintTextBox : TextBox
{
    private string _hint = "";
    private bool _showingHint;

    public HintTextBox(string hint)
    {
        _hint = hint ?? "";
        Text = _hint;
        _showingHint = _hint.Length > 0;
        ForeColor = Color.FromArgb(152, 162, 184);
        BorderStyle = BorderStyle.None;
        BackColor = Color.White;
    }

    public string RealText
    {
        get { return _showingHint ? "" : (Text ?? ""); }
    }

    protected override void OnEnter(EventArgs e)
    {
        if (_showingHint)
        {
            _showingHint = false;
            Text = "";
            ForeColor = Color.FromArgb(30, 33, 48);
        }
        base.OnEnter(e);
    }

    protected override void OnLeave(EventArgs e)
    {
        if ((Text ?? "").Trim().Length == 0 && _hint.Length > 0)
        {
            _showingHint = true;
            Text = _hint;
            ForeColor = Color.FromArgb(152, 162, 184);
        }
        base.OnLeave(e);
    }
}

internal class AwardCard : Control
{
    private readonly DataStore _zip;
    private Image _thumb;

    public Dictionary<string, object> Award { get; private set; }
    public string FileId { get; private set; }
    public event EventHandler Open;

    public AwardCard(DataStore zip, Dictionary<string, object> award, string fileId)
    {
        _zip = zip;
        Award = award;
        FileId = fileId;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        try { _thumb = zip.GetImage(fileId); }
        catch { _thumb = null; }
    }

    protected override void OnClick(EventArgs e)
    {
        if (Open != null) Open(this, EventArgs.Empty);
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        using (GraphicsPath path = CardPaths.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 12))
        using (SolidBrush white = new SolidBrush(Color.White))
        using (Pen border = new Pen(Color.FromArgb(230, 234, 242)))
        {
            g.FillPath(white, path);
            g.DrawPath(border, path);
        }

        Rectangle imageRect = new Rectangle(10, 10, Width - 20, Math.Max(60, Height - 96));
        using (SolidBrush placeholder = new SolidBrush(Color.FromArgb(242, 244, 249)))
            g.FillRectangle(placeholder, imageRect);
        if (_thumb != null)
        {
            double scale = Math.Max((double)imageRect.Width / _thumb.Width,
                (double)imageRect.Height / _thumb.Height);
            int sw = Math.Max(1, (int)Math.Round(imageRect.Width / scale));
            int sh = Math.Max(1, (int)Math.Round(imageRect.Height / scale));
            int sx = Math.Max(0, (_thumb.Width - sw) / 2);
            int sy = Math.Max(0, (_thumb.Height - sh) / 2);
            g.DrawImage(_thumb, imageRect, sx, sy, sw, sh, GraphicsUnit.Pixel);
        }

        using (Font titleFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
        using (SolidBrush titleBrush = new SolidBrush(Color.FromArgb(30, 33, 48)))
        {
            StringFormat sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Near;
            sf.FormatFlags = StringFormatFlags.LineLimit;
            g.DrawString(J.Str(J.Get(Award, "title")), titleFont, titleBrush,
                new RectangleF(12, imageRect.Bottom + 8, Width - 24, 34), sf);
            sf.Dispose();
        }
        using (Font metaFont = new Font("Microsoft YaHei UI", 8F))
        using (SolidBrush metaBrush = new SolidBrush(Color.FromArgb(144, 152, 170)))
        {
            string meta = CatalogText.AwardMeta(Award);
            g.DrawString(meta, metaFont, metaBrush, new RectangleF(12, imageRect.Bottom + 44, Width - 24, 20));
        }
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _thumb != null) { _thumb.Dispose(); _thumb = null; }
        base.Dispose(disposing);
    }
}

internal class DocumentCard : Control
{
    private readonly DataStore _zip;
    private Image _thumb;

    public Dictionary<string, object> Document { get; private set; }
    public string FileId { get; private set; }
    public event EventHandler Open;

    public DocumentCard(DataStore zip, Dictionary<string, object> doc, string fileId)
    {
        _zip = zip;
        Document = doc;
        FileId = fileId;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        try { _thumb = zip.GetImage(fileId); }
        catch { _thumb = null; }
    }

    protected override void OnClick(EventArgs e)
    {
        if (Open != null) Open(this, EventArgs.Empty);
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        using (GraphicsPath path = CardPaths.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 12))
        using (SolidBrush white = new SolidBrush(Color.White))
        using (Pen border = new Pen(Color.FromArgb(230, 234, 242)))
        {
            g.FillPath(white, path);
            g.DrawPath(border, path);
        }

        Rectangle imageRect = new Rectangle(10, 10, Width - 20, Math.Max(60, Height - 76));
        using (SolidBrush placeholder = new SolidBrush(Color.FromArgb(242, 244, 249)))
            g.FillRectangle(placeholder, imageRect);
        if (_thumb != null)
        {
            double scale = Math.Max((double)imageRect.Width / _thumb.Width,
                (double)imageRect.Height / _thumb.Height);
            int sw = Math.Max(1, (int)Math.Round(imageRect.Width / scale));
            int sh = Math.Max(1, (int)Math.Round(imageRect.Height / scale));
            int sx = Math.Max(0, (_thumb.Width - sw) / 2);
            int sy = Math.Max(0, (_thumb.Height - sh) / 2);
            g.DrawImage(_thumb, imageRect, sx, sy, sw, sh, GraphicsUnit.Pixel);
        }

        string type = J.Str(J.Get(Document, "type"));
        if (type.Length > 0)
        {
            using (Font badgeFont = new Font("Microsoft YaHei UI", 8F))
            {
                SizeF size = g.MeasureString(type, badgeFont);
                Rectangle badge = new Rectangle(imageRect.X + 8, imageRect.Y + 8,
                    (int)size.Width + 16, (int)size.Height + 8);
                using (GraphicsPath badgePath = CardPaths.Rounded(badge, 10))
                using (SolidBrush badgeBrush = new SolidBrush(Color.FromArgb(205, 44, 62, 107)))
                using (SolidBrush textBrush = new SolidBrush(Color.White))
                {
                    g.FillPath(badgeBrush, badgePath);
                    g.DrawString(type, badgeFont, textBrush, badge.X + 8, badge.Y + 4);
                }
            }
        }

        string note = J.Str(J.Get(Document, "note"));
        if (note.Length == 0) note = "暂无备注";
        using (Font noteFont = new Font("Microsoft YaHei UI", 9F))
        using (SolidBrush noteBrush = new SolidBrush(Color.FromArgb(92, 103, 128)))
        {
            StringFormat sf = new StringFormat();
            sf.FormatFlags = StringFormatFlags.NoWrap;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            g.DrawString(note, noteFont, noteBrush,
                new RectangleF(12, imageRect.Bottom + 6, Width - 24, 26), sf);
            sf.Dispose();
        }
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _thumb != null) { _thumb.Dispose(); _thumb = null; }
        base.Dispose(disposing);
    }
}

internal static class CardPaths
{
    public static GraphicsPath Rounded(Rectangle rect, int radius)
    {
        GraphicsPath path = new GraphicsPath();
        int r = Math.Max(1, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));
        path.AddArc(rect.X, rect.Y, r * 2, r * 2, 180, 90);
        path.AddArc(rect.Right - r * 2, rect.Y, r * 2, r * 2, 270, 90);
        path.AddArc(rect.Right - r * 2, rect.Bottom - r * 2, r * 2, r * 2, 0, 90);
        path.AddArc(rect.X, rect.Bottom - r * 2, r * 2, r * 2, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal static class CatalogText
{
    public static string DotDate(object value)
    {
        string s = J.Str(value);
        if (s.Length > 10) s = s.Substring(0, 10);
        return s.Replace('-', '.');
    }

    public static string DotMonth(object value)
    {
        string s = DotDate(value);
        return s.Length >= 7 ? s.Substring(0, 7) : s;
    }

    public static string AwardMeta(Dictionary<string, object> award)
    {
        string level = J.Str(J.Get(award, "level")).Trim();
        string date = DotMonth(J.Get(award, "award_date"));
        if (date.Length == 0) date = DotMonth(J.Get(award, "date"));
        return (level.Length > 0 && date.Length > 0) ? level + " · " + date : (level.Length > 0 ? level : date);
    }
}
