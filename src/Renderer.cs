using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

internal class TextLine
{
    public string Text;
    public double Indent;
    public TextLine(string text, double indent) { Text = text; Indent = indent; }
}

internal class RenderItem
{
    public bool IsDecor;
    public Dictionary<string, object> Data;
    public RectangleF Box;
    public double Z;
    public int Index;
}

internal static class Renderer
{
    private static readonly Regex RgbaPattern = new Regex(
        @"rgba\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*([0-9.]+)\s*\)", RegexOptions.Compiled);
    private static readonly object ImageLock = new object();
    private static Image _sun;

    private static Image SunImage()
    {
        lock (ImageLock)
        {
            if (_sun != null) return _sun;
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream("Homnor.SunGold.png"))
            {
                if (stream == null) return null;
                using (Image temp = Image.FromStream(stream)) _sun = new Bitmap(temp);
            }
            return _sun;
        }
    }

    public static int PageWidth(Dictionary<string, object> doc)
    {
        return J.Int(J.Get(J.Obj(J.Get(doc, "meta")), "pageSize"), 1240) == 0
            ? 1240 : J.Int(J.Get(J.Obj(J.Get(J.Obj(J.Get(doc, "meta")), "pageSize")), "width"), 1240);
    }

    public static int PageHeight(Dictionary<string, object> doc)
    {
        return J.Int(J.Get(J.Obj(J.Get(J.Obj(J.Get(doc, "meta")), "pageSize")), "height"), 1754);
    }

    public static byte[] RenderPage(Dictionary<string, object> doc, DataStore zip, int pageIndex)
    {
        object[] pages = J.Arr(J.Get(doc, "pages"));
        if (pageIndex < 0 || pageIndex >= pages.Length) throw new ArgumentOutOfRangeException("pageIndex");
        int width = PageWidth(doc);
        int height = PageHeight(doc);
        using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                DrawPage(g, J.Obj(pages[pageIndex]), doc, zip);
            }
            return SaveJpeg(bitmap, 82L);
        }
    }

    private static byte[] SaveJpeg(Bitmap bitmap, long quality)
    {
        ImageCodecInfo codec = null;
        foreach (ImageCodecInfo info in ImageCodecInfo.GetImageEncoders())
        {
            if (info.MimeType == "image/jpeg") { codec = info; break; }
        }
        if (codec == null) throw new InvalidOperationException("系统缺少 JPEG 编码器。");
        using (EncoderParameters parameters = new EncoderParameters(1))
        {
            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            using (MemoryStream ms = new MemoryStream())
            {
                bitmap.Save(ms, codec, parameters);
                return ms.ToArray();
            }
        }
    }

    private static void DrawPage(Graphics g, Dictionary<string, object> page,
        Dictionary<string, object> doc, DataStore zip)
    {
        Dictionary<string, object> theme = J.Obj(J.Get(doc, "theme"));
        object background = J.Get(page, "background");
        if (background == null) background = J.Get(doc, "background");
        DrawBackground(g, J.Obj(background), theme, zip);

        List<RenderItem> items = new List<RenderItem>();
        object[] decors = J.Arr(J.Get(page, "decor"));
        for (int i = 0; i < decors.Length; i++)
        {
            Dictionary<string, object> item = J.Obj(decors[i]);
            items.Add(new RenderItem {
                IsDecor = true, Data = item, Z = J.Num(J.Get(item, "z"), 1), Index = i
            });
        }
        object[] blocks = J.Arr(J.Get(page, "blocks"));
        for (int i = 0; i < blocks.Length; i++)
        {
            Dictionary<string, object> block = J.Obj(blocks[i]);
            Dictionary<string, object> layout = LayoutOf(block, J.Str(J.Get(block, "type")));
            items.Add(new RenderItem {
                IsDecor = false,
                Data = block,
                Box = BoxOf(layout),
                Z = J.Num(J.Get(layout, "z"), 12),
                Index = decors.Length + i
            });
        }
        items.Sort(delegate(RenderItem a, RenderItem b)
        {
            int c = a.Z.CompareTo(b.Z);
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        });

        foreach (RenderItem item in items)
        {
            if (item.IsDecor) DrawDecor(g, item.Data, theme, zip);
            else
            {
                Dictionary<string, object> layout = J.Obj(J.Get(item.Data, "layout"));
                object visible = J.Get(layout, "visible");
                if (visible == null || J.Bool(visible)) DrawBlock(g, item.Data, item.Box, doc, zip);
            }
        }
    }

    private static Dictionary<string, object> LayoutOf(Dictionary<string, object> block, string type)
    {
        Dictionary<string, object> layout = J.Obj(J.Get(block, "layout"));
        if (layout.Count > 0) return layout;
        Dictionary<string, object> fallback = new Dictionary<string, object>();
        fallback["x"] = 96;
        fallback["y"] = 220;
        fallback["w"] = 1048;
        fallback["h"] = 980;
        fallback["z"] = 12;
        if (type == "coverTitle") { fallback["y"] = 96; fallback["h"] = 120; fallback["z"] = 10; }
        else if (type == "coverSubtitle") { fallback["y"] = 244; fallback["h"] = 60; fallback["z"] = 11; }
        else if (type == "avatar") { fallback["x"] = 395; fallback["y"] = 682; fallback["w"] = 450; fallback["h"] = 450; fallback["z"] = 12; }
        else if (type == "displayName") { fallback["y"] = 1175; fallback["h"] = 80; fallback["z"] = 13; }
        else if (type == "metaLine") { fallback["y"] = 1252; fallback["h"] = 56; fallback["z"] = 14; }
        else if (type == "contacts") { fallback["y"] = 1480; fallback["h"] = 130; fallback["z"] = 16; }
        else if (type == "date") { fallback["y"] = 1660; fallback["h"] = 50; fallback["z"] = 17; }
        else if (type == "tocTitle") { fallback["y"] = 80; fallback["h"] = 90; fallback["z"] = 10; }
        else if (type == "sectionTitle") { fallback["y"] = 80; fallback["h"] = 80; fallback["z"] = 10; }
        else if (type == "endingTitle") { fallback["y"] = 760; fallback["h"] = 90; fallback["z"] = 10; }
        else if (type == "endingSubtitle") { fallback["y"] = 850; fallback["h"] = 70; fallback["z"] = 11; }
        else if (type == "signature") { fallback["y"] = 1240; fallback["h"] = 180; fallback["z"] = 13; }
        return fallback;
    }

    private static RectangleF BoxOf(Dictionary<string, object> layout)
    {
        return new RectangleF(
            (float)J.Num(J.Get(layout, "x"), 0),
            (float)J.Num(J.Get(layout, "y"), 0),
            (float)J.Num(J.Get(layout, "w"), 0),
            (float)J.Num(J.Get(layout, "h"), 0));
    }

    private static Color ResolveColor(object value, Dictionary<string, object> theme, Color fallback)
    {
        if (value == null) return fallback;
        string text = J.Str(value);
        if (text.Length == 0) return fallback;
        object themed;
        if (theme != null && theme.TryGetValue(text, out themed) && themed != null) text = J.Str(themed);
        Match rgba = RgbaPattern.Match(text);
        if (rgba.Success)
        {
            int r = Int32.Parse(rgba.Groups[1].Value, CultureInfo.InvariantCulture);
            int g = Int32.Parse(rgba.Groups[2].Value, CultureInfo.InvariantCulture);
            int b = Int32.Parse(rgba.Groups[3].Value, CultureInfo.InvariantCulture);
            double a = J.Num(rgba.Groups[4].Value, 1);
            return Color.FromArgb((int)Math.Round(Math.Max(0, Math.Min(1, a)) * 255), r, g, b);
        }
        try
        {
            if (text.Length == 6 && !text.StartsWith("#", StringComparison.Ordinal)) text = "#" + text;
            return ColorTranslator.FromHtml(text);
        }
        catch
        {
            return fallback;
        }
    }

    private static object ColorOr(Dictionary<string, object> block, string blockKey,
        Dictionary<string, object> theme, string themeKey, string fallback)
    {
        object value = J.Get(block, blockKey);
        if (value != null) return value;
        return theme != null && theme.ContainsKey(themeKey) ? theme[themeKey] : fallback;
    }

    private static Font MakeFont(string family, double size, double weight)
    {
        FontStyle style = weight >= 600 ? FontStyle.Bold : FontStyle.Regular;
        if (String.IsNullOrEmpty(family)) family = "Microsoft YaHei";
        float em = (float)Math.Max(1, size);
        return new Font(family, em, style, GraphicsUnit.Pixel);
    }

    private static class TextStyle
    {
        public static double Size(Dictionary<string, object> block, Dictionary<string, object> theme)
        {
            double fallback = 24;
            string type = J.Str(J.Get(block, "type"));
            if (type == "coverTitle") fallback = 72;
            else if (type == "displayName") fallback = 52;
            else if (type == "sectionTitle" || type == "tocTitle") fallback = 36;
            else if (type == "coverSubtitle") fallback = 26;
            return J.Num(J.Get(block, "size"), fallback);
        }

        public static double Weight(Dictionary<string, object> block)
        {
            double fallback = J.Str(J.Get(block, "type")) == "sectionTitle" ||
                              J.Str(J.Get(block, "type")) == "tocTitle" ||
                              J.Str(J.Get(block, "type")) == "coverTitle" ||
                              J.Str(J.Get(block, "type")) == "displayName" ? 600 : 400;
            return J.Num(J.Get(block, "weight"), fallback);
        }

        public static string Align(Dictionary<string, object> block)
        {
            string align = J.Str(J.Get(block, "align"));
            if (align.Length > 0) return align;
            string type = J.Str(J.Get(block, "type"));
            if (type == "displayName" || type == "metaLine" || type == "date" ||
                type == "endingTitle" || type == "endingSubtitle") return "center";
            if (type == "signature") return "right";
            return "left";
        }

        public static string Family(Dictionary<string, object> block, Dictionary<string, object> theme)
        {
            string family = J.Str(J.Get(block, "fontFamily"));
            if (family.Length == 0 && theme != null) family = J.Str(J.Get(theme, "fontFamily"));
            if (family.IndexOf(',') >= 0)
            {
                string[] candidates = family.Split(',');
                foreach (string candidate in candidates)
                {
                    string clean = candidate.Trim().Trim('"');
                    if (clean.Length > 0) return clean;
                }
            }
            return family.Length > 0 ? family : "Microsoft YaHei";
        }

        public static Color Color(Dictionary<string, object> block, Dictionary<string, object> theme)
        {
            string type = J.Str(J.Get(block, "type"));
            object fallbackValue;
            if (type == "coverTitle") fallbackValue = theme.ContainsKey("white") ? theme["white"] : "FFFFFF";
            else if (type == "sectionTitle" || type == "tocTitle" || type == "endingTitle")
                fallbackValue = theme.ContainsKey("primary") ? theme["primary"] : "2C3E6B";
            else fallbackValue = theme.ContainsKey("text") ? theme["text"] : "1E2130";
            return ResolveColor(J.Get(block, "color"), theme,
                ResolveColor(fallbackValue, theme, System.Drawing.Color.Black));
        }
    }

    private static void DrawText(Graphics g, string text, RectangleF box, Dictionary<string, object> block,
        Dictionary<string, object> theme)
    {
        using (Font font = MakeFont(TextStyle.Family(block, theme), TextStyle.Size(block, theme), TextStyle.Weight(block)))
        using (SolidBrush brush = new SolidBrush(TextStyle.Color(block, theme)))
        {
            DrawTextWithFont(g, text, box, font, brush, TextStyle.Align(block));
        }
    }

    private static void DrawTextWithFont(Graphics g, string text, RectangleF box, Font font, Brush brush, string align)
    {
        using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
        {
            sf.Alignment = align == "center" ? StringAlignment.Center :
                (align == "right" ? StringAlignment.Far : StringAlignment.Near);
            sf.LineAlignment = StringAlignment.Near;
            sf.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            g.DrawString(text ?? "", font, brush, box, sf);
        }
    }

    private static float MeasureText(Graphics g, string text, Font font)
    {
        if (String.IsNullOrEmpty(text)) return 0;
        return g.MeasureString(text, font, new SizeF(20000, 20000), StringFormat.GenericTypographic).Width;
    }

    private static bool NoLineStart(char ch)
    {
        return "，。！？；：、,.!?;:）》」』”’%".IndexOf(ch) >= 0;
    }

    private static bool IsLetterEnding(string text)
    {
        string s = Regex.Replace(text ?? "", @"[\s　]", "");
        s = Regex.Replace(s, @"[，。！？；：、,.!?;:———\-]", "");
        if (s.Length == 0 || s.Length > 12) return false;
        string[] endings = new string[] { "此致", "敬礼", "此致敬礼", "敬上", "谨启", "谨上", "叩首", "顿首",
            "顺祝", "商祺", "顺祝商祺", "顺颂商祺", "安好", "盼复", "恭候回音",
            "敬请回信", "期待回信", "祝好", "敬祝安好", "此致敬礼敬上" };
        return Array.IndexOf(endings, s) >= 0;
    }

    private static List<TextLine> WrapText(Graphics g, string text, Font font, double maxWidth, double indentPx, bool indentFirst)
    {
        List<TextLine> lines = new List<TextLine>();
        string[] paras = Regex.Split(text ?? "", @"\r?\n");
        for (int p = 0; p < paras.Length; p++)
        {
            string para = paras[p];
            if (para.Length == 0) { lines.Add(new TextLine("", 0)); continue; }
            double firstIndent = (p == 0 && !indentFirst) ? 0 : indentPx;
            if (indentPx > 0 && IsLetterEnding(para)) firstIndent = 0;
            string line = "";
            bool firstLine = true;
            for (int i = 0; i < para.Length; i++)
            {
                double avail = maxWidth - (firstLine ? firstIndent : 0);
                string test = line + para[i];
                if (MeasureText(g, test, font) > avail && line.Length > 0)
                {
                    if (NoLineStart(para[i])) { line = test; continue; }
                    lines.Add(new TextLine(line, firstLine ? firstIndent : 0));
                    line = para[i].ToString();
                    firstLine = false;
                }
                else
                {
                    line = test;
                }
            }
            if (line.Length > 0) lines.Add(new TextLine(line, firstLine ? firstIndent : 0));
        }
        return lines;
    }

    private static void DrawBackground(Graphics g, Dictionary<string, object> background,
        Dictionary<string, object> theme, DataStore zip)
    {
        string type = J.Str(J.Get(background, "type"));
        if (type == "linear")
        {
            int w = (int)g.VisibleClipBounds.Width;
            int h = (int)g.VisibleClipBounds.Height;
            string direction = J.Str(J.Get(background, "direction"));
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, w), Math.Max(1, h)),
                ResolveColor(J.Get(background, "from"), theme, Color.White),
                ResolveColor(J.Get(background, "to"), theme, Color.White),
                direction == "horizontal" ? LinearGradientMode.Horizontal : LinearGradientMode.Vertical))
            {
                g.FillRectangle(brush, 0, 0, w, h);
            }
        }
        else if (type == "image")
        {
            Image image = ImageOf(J.Get(background, "asset"), zip);
            if (image != null) g.DrawImage(image, 0, 0, (int)g.VisibleClipBounds.Width, (int)g.VisibleClipBounds.Height);
            else
            {
                using (SolidBrush brush = new SolidBrush(ResolveColor(J.Get(background, "color"), theme, Color.White)))
                    g.FillRectangle(brush, 0, 0, g.VisibleClipBounds.Width, g.VisibleClipBounds.Height);
            }
        }
        else
        {
            using (SolidBrush brush = new SolidBrush(ResolveColor(J.Get(background, "color"), theme, Color.White)))
                g.FillRectangle(brush, 0, 0, g.VisibleClipBounds.Width, g.VisibleClipBounds.Height);
        }
    }

    private static Image ImageOf(object asset, DataStore zip)
    {
        string value = J.Str(asset);
        if (value.Length == 0) return null;
        if (value == "sun" || value == "res:sun" || value.IndexOf("sun_gold.png", StringComparison.OrdinalIgnoreCase) >= 0)
            return SunImage();
        return zip.GetImage(value);
    }

    private static void DrawImageAlpha(Graphics g, Image image, RectangleF rect, double alpha)
    {
        if (image == null) return;
        if (alpha >= 0.999) { g.DrawImage(image, rect); return; }
        using (ImageAttributes attributes = new ImageAttributes())
        {
            ColorMatrix matrix = new ColorMatrix();
            matrix.Matrix33 = (float)Math.Max(0, Math.Min(1, alpha));
            attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            g.DrawImage(image, new Rectangle((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height),
                0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        }
    }

    private static void DrawDecor(Graphics g, Dictionary<string, object> item,
        Dictionary<string, object> theme, DataStore zip)
    {
        string type = J.Str(J.Get(item, "type"));
        if (type == "rect")
        {
            using (SolidBrush brush = new SolidBrush(ResolveColor(J.Get(item, "fill"), theme, Color.Transparent)))
                g.FillRectangle(brush, (float)J.Num(J.Get(item, "x"), 0), (float)J.Num(J.Get(item, "y"), 0),
                    (float)J.Num(J.Get(item, "w"), 0), (float)J.Num(J.Get(item, "h"), 0));
        }
        else if (type == "image")
        {
            Image image = ImageOf(J.Get(item, "asset"), zip);
            DrawImageAlpha(g, image, new RectangleF(
                (float)J.Num(J.Get(item, "x"), 0), (float)J.Num(J.Get(item, "y"), 0),
                (float)J.Num(J.Get(item, "w"), 0), (float)J.Num(J.Get(item, "h"), 0)),
                J.Num(J.Get(item, "alpha"), 1));
        }
        else if (type == "dashedFrame")
        {
            float pad = (float)J.Num(J.Get(item, "pad"), 34);
            using (Pen pen = new Pen(ResolveColor(J.Get(item, "color"), theme, Color.Gray),
                (float)J.Num(J.Get(item, "width"), 3)))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawRectangle(pen, pad, pad, g.VisibleClipBounds.Width - pad * 2,
                    g.VisibleClipBounds.Height - pad * 2);
            }
        }
    }

    private static object[] ItemPair(object item)
    {
        object[] arr = item as object[];
        if (arr != null) return new object[] { arr.Length > 0 ? arr[0] : null, arr.Length > 1 ? arr[1] : null };
        Dictionary<string, object> dict = J.Obj(item);
        return new object[] { J.Get(dict, "label"), J.Get(dict, "value") };
    }

    private static void DrawInkFrame(Graphics g, Dictionary<string, object> block,
        Dictionary<string, object> theme, RectangleF rect)
    {
        double gap = Math.Max(0, J.Num(J.Get(block, "frameGap"), 9));
        float x = rect.X - (float)gap;
        float y = rect.Y - (float)gap;
        float w = rect.Width + (float)gap * 2;
        float h = rect.Height + (float)gap * 2;
        float lineW = (float)Math.Max(0.5, J.Num(J.Get(block, "frameLineWidth"), 1.6));
        Color accent = ResolveColor(J.Get(block, "frameAccent"), theme, Color.FromArgb(158, 59, 50));
        double inner = Math.Min(Math.Max(0, J.Num(J.Get(block, "frameInset"), 6)),
            Math.Max(2, Math.Min(w, h) / 8));
        double corner = Math.Min(Math.Max(0, J.Num(J.Get(block, "frameCorner"), 20)), Math.Min(w, h) / 4);

        GraphicsState state = g.Save();
        using (Pen outer = new Pen(ResolveColor(J.Get(block, "frameColor"), theme, Color.FromArgb(34, 33, 30)), lineW))
        {
            g.DrawRectangle(outer, x, y, w, h);
        }
        if (inner > 0)
        {
            using (Pen innerPen = new Pen(Color.FromArgb(160, accent.R, accent.G, accent.B), lineW * 0.55f))
                g.DrawRectangle(innerPen, x + (float)inner, y + (float)inner,
                    w - (float)inner * 2, h - (float)inner * 2);
        }
        if (corner >= 6)
        {
            using (Pen cornerPen = new Pen(accent, Math.Max(1.2f, lineW * 1.4f)))
            {
                float c = (float)corner;
                float step = c * 0.38f;
                float[,] corners = new float[4, 2] { { x, y }, { x + w, y }, { x + w, y + h }, { x, y + h } };
                float[] angles = new float[] { 0, 90, 180, -90 };
                for (int i = 0; i < 4; i++)
                {
                    GraphicsState cornerState = g.Save();
                    g.TranslateTransform(corners[i, 0], corners[i, 1]);
                    g.RotateTransform(angles[i]);
                    g.DrawLine(cornerPen, c, 0, 0, 0);
                    g.DrawLine(cornerPen, 0, 0, 0, c);
                    g.DrawLine(cornerPen, c - step, step, step, step);
                    g.DrawLine(cornerPen, step, step, step, c - step);
                    g.Restore(cornerState);
                }
            }
        }
        g.Restore(state);
    }

    private static void DrawBlock(Graphics g, Dictionary<string, object> block, RectangleF box,
        Dictionary<string, object> doc, DataStore zip)
    {
        Dictionary<string, object> theme = J.Obj(J.Get(doc, "theme"));
        string type = J.Str(J.Get(block, "type"));
        string text = J.Str(J.Get(block, "text"));

        if (type == "avatar")
        {
            Image image = ImageOf(J.Get(block, "asset"), zip);
            if (image != null)
            {
                GraphicsState state = g.Save();
                using (System.Drawing.Drawing2D.GraphicsPath path = new GraphicsPath())
                {
                    path.AddEllipse(box);
                    g.SetClip(path);
                    g.DrawImage(image, box);
                }
                g.Restore(state);
            }
            return;
        }

        if (type == "rule")
        {
            using (Pen pen = new Pen(ResolveColor(J.Get(block, "color"), theme, Color.LightGray),
                (float)J.Num(J.Get(block, "lineWidth"), 1)))
                g.DrawLine(pen, box.X, box.Y, box.X + box.Width, box.Y);
            return;
        }

        if (type == "contacts")
        {
            double gap = J.Num(J.Get(block, "gap"), 40);
            double labelSize = J.Num(J.Get(block, "labelSize"), 24);
            double valueSize = J.Num(J.Get(block, "valueSize"), 24);
            object[] items = J.Arr(J.Get(block, "items"));
            for (int i = 0; i < items.Length; i++)
            {
                object[] pair = ItemPair(items[i]);
                double y = box.Y + i * gap + J.Num(J.Get(block, "offsetY"), 30);
                Dictionary<string, object> labelStyle = new Dictionary<string, object>();
                labelStyle["size"] = labelSize;
                labelStyle["color"] = ColorOr(block, "labelColor", theme, "secondary", "5C6780");
                labelStyle["align"] = "left";
                DrawText(g, J.Str(pair[0]), new RectangleF(box.X, (float)(y - labelSize - 2),
                    box.Width / 2, (float)(labelSize + 16)), labelStyle, theme);

                Dictionary<string, object> valueStyle = new Dictionary<string, object>();
                valueStyle["size"] = valueSize;
                valueStyle["color"] = ColorOr(block, "valueColor", theme, "text", "1E2130");
                valueStyle["align"] = "right";
                DrawText(g, J.Str(pair[1]), new RectangleF(box.X + box.Width / 2, (float)(y - valueSize - 2),
                    box.Width / 2, (float)(valueSize + 16)), valueStyle, theme);
            }
            return;
        }

        if (type == "fields")
        {
            int columns = Math.Max(1, J.Int(J.Get(block, "columns"), 2));
            double colW = box.Width / columns;
            double labelW = J.Num(J.Get(block, "labelWidth"), 130);
            double rowH = J.Num(J.Get(block, "rowHeight"), 52);
            double labelSize = J.Num(J.Get(block, "labelSize"), 22);
            double valueSize = J.Num(J.Get(block, "valueSize"), 26);
            object[] items = J.Arr(J.Get(block, "items"));
            for (int i = 0; i < items.Length; i++)
            {
                object[] pair = ItemPair(items[i]);
                int col = i % columns;
                int row = i / columns;
                float x = box.X + (float)(col * colW);
                float y = box.Y + (float)(row * rowH);
                Dictionary<string, object> labelStyle = new Dictionary<string, object>();
                labelStyle["size"] = labelSize;
                labelStyle["color"] = ColorOr(block, "labelColor", theme, "secondary", "5C6780");
                labelStyle["align"] = "left";
                DrawText(g, J.Str(pair[0]), new RectangleF(x, y, (float)labelW, (float)rowH), labelStyle, theme);
                Dictionary<string, object> valueStyle = new Dictionary<string, object>();
                valueStyle["size"] = valueSize;
                valueStyle["color"] = ColorOr(block, "valueColor", theme, "text", "1E2130");
                valueStyle["align"] = "left";
                DrawText(g, J.Str(pair[1]), new RectangleF(x + (float)labelW, y,
                    (float)(colW - labelW), (float)rowH), valueStyle, theme);
            }
            return;
        }

        if (type == "table")
        {
            object[] widthsRaw = J.Arr(J.Get(block, "widths"));
            double[] widths = new double[widthsRaw.Length];
            for (int i = 0; i < widthsRaw.Length; i++) widths[i] = J.Num(widthsRaw[i], 0);
            double[] xs = new double[widths.Length + 1];
            xs[0] = box.X;
            for (int i = 0; i < widths.Length; i++) xs[i + 1] = xs[i] + widths[i];
            double pad = J.Num(J.Get(block, "cellPad"), 8);
            double headSize = J.Num(J.Get(block, "headSize"), 24);
            double cellSize = J.Num(J.Get(block, "cellSize"), 24);
            object[] headers = J.Arr(J.Get(block, "headers"));
            for (int i = 0; i < headers.Length && i < widths.Length; i++)
            {
                Dictionary<string, object> headStyle = new Dictionary<string, object>();
                headStyle["size"] = headSize;
                headStyle["weight"] = 600;
                headStyle["color"] = ColorOr(block, "headColor", theme, "primary", "2C3E6B");
                headStyle["align"] = "left";
                DrawText(g, J.Str(headers[i]), new RectangleF((float)(xs[i] + pad), box.Y,
                    (float)widths[i], 40), headStyle, theme);
            }
            using (Pen rule = new Pen(ResolveColor(J.Get(block, "ruleColor"), theme, Color.LightGray),
                (float)J.Num(J.Get(block, "ruleWidth"), 1)))
                g.DrawLine(rule, box.X, box.Y + (float)J.Num(J.Get(block, "headRuleY"), 46),
                    box.X + box.Width, box.Y + (float)J.Num(J.Get(block, "headRuleY"), 46));
            object[] rows = J.Arr(J.Get(block, "rows"));
            double rowTop = J.Num(J.Get(block, "rowTop"), 70);
            double rowStep = J.Num(J.Get(block, "rowStep"), 56);
            for (int r = 0; r < rows.Length; r++)
            {
                object[] cells = J.Arr(rows[r]);
                for (int i = 0; i < cells.Length && i < widths.Length; i++)
                {
                    Dictionary<string, object> cellStyle = new Dictionary<string, object>();
                    cellStyle["size"] = cellSize;
                    cellStyle["color"] = ColorOr(block, "cellColor", theme, "text", "1E2130");
                    cellStyle["align"] = "left";
                    DrawText(g, J.Str(cells[i]), new RectangleF((float)(xs[i] + pad),
                        (float)(box.Y + rowTop + r * rowStep), (float)widths[i], (float)(rowStep - 6)), cellStyle, theme);
                }
            }
            return;
        }

        if (type == "image")
        {
            Image image = ImageOf(J.Get(block, "asset"), zip);
            if (image == null)
            {
                using (Pen pen = new Pen(ResolveColor(J.Get(theme, "divider"), theme, Color.LightGray)))
                {
                    pen.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
                }
                return;
            }
            double scale = Math.Min(box.Width / image.Width, box.Height / image.Height);
            float dw = (float)(image.Width * scale);
            float dh = (float)(image.Height * scale);
            RectangleF rect = new RectangleF(box.X + (box.Width - dw) / 2,
                box.Y + (box.Height - dh) / 2, dw, dh);
            DrawImageAlpha(g, image, rect, J.Num(J.Get(block, "alpha"), 1));
            return;
        }

        if (type == "awardItem")
        {
            Image image = ImageOf(J.Get(block, "asset"), zip);
            bool framed = image != null && J.Str(J.Get(block, "frameStyle")) == "ink";
            double gap = framed ? Math.Max(0, J.Num(J.Get(block, "frameGap"), 9)) : 0;
            double textH = J.Get(block, "meta") != null ? 92 : 58;
            double imgAreaH = Math.Max(40, box.Height - textH);
            if (image != null)
            {
                double maxW = Math.Max(1, box.Width - gap * 2);
                double maxH = Math.Max(1, imgAreaH - gap * 2);
                double scale = Math.Min(maxW / image.Width, maxH / image.Height);
                float dw = (float)(image.Width * scale);
                float dh = (float)(image.Height * scale);
                RectangleF rect = new RectangleF(box.X + (box.Width - dw) / 2,
                    box.Y + (float)((imgAreaH - dh) / 2), dw, dh);
                g.DrawImage(image, rect);
                if (framed) DrawInkFrame(g, block, theme, rect);
            }
            Dictionary<string, object> titleStyle = new Dictionary<string, object>();
            titleStyle["size"] = J.Num(J.Get(block, "titleSize"), 26);
            titleStyle["weight"] = 500;
            titleStyle["color"] = ColorOr(block, "titleColor", theme, "text", "1E2130");
            titleStyle["align"] = "center";
            DrawText(g, J.Str(J.Get(block, "title")), new RectangleF(box.X,
                (float)(box.Y + imgAreaH + 8), box.Width, 44), titleStyle, theme);
            if (J.Get(block, "meta") != null)
            {
                Dictionary<string, object> metaStyle = new Dictionary<string, object>();
                metaStyle["size"] = J.Num(J.Get(block, "metaSize"), 20);
                metaStyle["color"] = ColorOr(block, "metaColor", theme, "secondary", "5C6780");
                metaStyle["align"] = "center";
                DrawText(g, J.Str(J.Get(block, "meta")), new RectangleF(box.X,
                    (float)(box.Y + imgAreaH + 50), box.Width, 36), metaStyle, theme);
            }
            return;
        }

        if (type == "signature")
        {
            Dictionary<string, object> sigStyle = J.Shallow(block);
            sigStyle["align"] = "right";
            DrawText(g, text, new RectangleF(box.X, box.Y, box.Width, 50), sigStyle, theme);
            Dictionary<string, object> dateStyle = new Dictionary<string, object>();
            dateStyle["size"] = J.Num(J.Get(block, "dateSize"), 22);
            dateStyle["color"] = ColorOr(block, "dateColor", theme, "secondary", "5C6780");
            dateStyle["align"] = "right";
            DrawText(g, J.Str(J.Get(block, "date")), new RectangleF(box.X,
                (float)(box.Y + J.Num(J.Get(block, "dateGap"), 60)), box.Width, 40), dateStyle, theme);
            return;
        }

        if (type == "tocItem")
        {
            double idxW = J.Num(J.Get(block, "indexWidth"), 80);
            Dictionary<string, object> idxStyle = new Dictionary<string, object>();
            idxStyle["size"] = J.Num(J.Get(block, "indexSize"), 26);
            idxStyle["color"] = ColorOr(block, "indexColor", theme, "gold", "C9A24B");
            idxStyle["align"] = "left";
            DrawText(g, J.Str(J.Get(block, "index")), new RectangleF(box.X, box.Y, (float)idxW, box.Height), idxStyle, theme);
            DrawText(g, text, new RectangleF((float)(box.X + idxW), box.Y,
                (float)(box.Width - idxW), box.Height), block, theme);
            using (Pen pen = new Pen(ResolveColor(J.Get(block, "ruleColor"), theme, Color.LightGray),
                (float)J.Num(J.Get(block, "ruleWidth"), 1)))
            {
                float ruleY = box.Y + box.Height - (float)J.Num(J.Get(block, "ruleOffset"), 6);
                g.DrawLine(pen, box.X, ruleY, box.X + box.Width, ruleY);
            }
            return;
        }

        if (type == "text" || type == "paragraph" || type == "heading" || type == "letter")
        {
            double size = TextStyle.Size(block, theme);
            double weight = TextStyle.Weight(block);
            using (Font font = MakeFont(TextStyle.Family(block, theme), size, weight))
            {
                double indentPx = J.Num(J.Get(block, "indentChars"), 0) * size;
                object rawFirst = J.Get(block, "indentFirst");
                bool indentFirst = rawFirst == null || J.Bool(rawFirst);
                List<TextLine> lines = WrapText(g, text, font, box.Width, indentPx, indentFirst);
                double lineHeight = J.Num(J.Get(block, "lineHeight"), size * J.Num(J.Get(block, "lineHeightRatio"), 1.7));
                Color color = TextStyle.Color(block, theme);
                using (SolidBrush brush = new SolidBrush(color))
                {
                    for (int i = 0; i < lines.Count; i++)
                    {
                        double y = box.Y + i * lineHeight;
                        if (y > box.Y + box.Height) break;
                        DrawTextWithFont(g, lines[i].Text, new RectangleF(
                            (float)(box.X + lines[i].Indent), (float)y,
                            (float)(box.Width - lines[i].Indent), (float)lineHeight),
                            font, brush, TextStyle.Align(block));
                    }
                }
            }
            return;
        }

        DrawText(g, text, box, block, theme);
    }
}
