using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal class TabBar : Control
{
    private static readonly string[] Labels = new string[] { "首页", "奖状", "常用证件", "报告" };
    private static readonly string[] NormalResources = new string[] {
        "Homnor.TabHome.png", "Homnor.TabList.png", "Homnor.TabCard.png", "Homnor.TabDoc.png"
    };
    private static readonly string[] ActiveResources = new string[] {
        "Homnor.TabHomeWhite.png", "Homnor.TabListWhite.png", "Homnor.TabCardWhite.png", "Homnor.TabDocWhite.png"
    };

    private int _selected;
    private readonly Image[] _normal = new Image[4];
    private readonly Image[] _active = new Image[4];

    public event EventHandler SelectionChanged;

    public TabBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(247, 249, 252);
        for (int i = 0; i < 4; i++)
        {
            _normal[i] = LoadImage(NormalResources[i]);
            _active[i] = LoadImage(ActiveResources[i]);
        }
    }

    public int SelectedIndex
    {
        get { return _selected; }
        set
        {
            if (value < 0 || value > 3 || value == _selected) return;
            _selected = value;
            Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }
    }

    private static Image LoadImage(string name)
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        using (Stream stream = assembly.GetManifestResourceStream(name))
        {
            if (stream == null) return null;
            using (Image temp = Image.FromStream(stream)) return new Bitmap(temp);
        }
    }

    private Rectangle CapsuleRect()
    {
        int width = Math.Min(760, Math.Max(360, Width - 48));
        int height = 62;
        return new Rectangle((Width - width) / 2, (Height - height) / 2, width, height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        Rectangle capsule = CapsuleRect();

        using (GraphicsPath shadowPath = RoundedRect(new Rectangle(capsule.X, capsule.Y + 3,
            capsule.Width, capsule.Height), 28))
        using (SolidBrush shadow = new SolidBrush(Color.FromArgb(28, 30, 33, 48)))
            g.FillPath(shadow, shadowPath);

        using (GraphicsPath path = RoundedRect(capsule, 28))
        using (SolidBrush white = new SolidBrush(Color.White))
        using (Pen border = new Pen(Color.FromArgb(232, 236, 244)))
        {
            g.FillPath(white, path);
            g.DrawPath(border, path);
        }

        int itemW = (capsule.Width - 12) / 4;
        int startX = capsule.X + 6;
        Rectangle selectedRect = new Rectangle(startX + _selected * itemW + 4,
            capsule.Y + 4, itemW - 8, capsule.Height - 8);
        using (GraphicsPath pill = RoundedRect(selectedRect, 20))
        using (SolidBrush brush = new SolidBrush(Color.FromArgb(44, 62, 107)))
            g.FillPath(brush, pill);

        using (Font font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
        {
            for (int i = 0; i < 4; i++)
            {
                bool on = i == _selected;
                Image image = on ? _active[i] : _normal[i];
                int cx = startX + i * itemW + itemW / 2;
                if (image != null)
                {
                    g.DrawImage(image, new Rectangle(cx - 11, capsule.Y + 8, 22, 22));
                }
                using (SolidBrush textBrush = new SolidBrush(on ? Color.White : Color.FromArgb(152, 162, 184)))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(Labels[i], font, textBrush,
                        new RectangleF(startX + i * itemW, capsule.Y + 32, itemW, 20), sf);
                    sf.Dispose();
                }
            }
        }
        base.OnPaint(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Rectangle capsule = CapsuleRect();
        if (e.X >= capsule.X && e.X <= capsule.Right && e.Y >= capsule.Y && e.Y <= capsule.Bottom)
        {
            int itemW = (capsule.Width - 12) / 4;
            int startX = capsule.X + 6;
            int index = (e.X - startX) / itemW;
            if (index >= 0 && index < 4) SelectedIndex = index;
        }
        base.OnMouseClick(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_normal[i] != null) _normal[i].Dispose();
                if (_active[i] != null) _active[i].Dispose();
            }
        }
        base.Dispose(disposing);
    }

    private static GraphicsPath RoundedRect(Rectangle rect, int radius)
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
