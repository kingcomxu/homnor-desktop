using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal class ImageViewerForm : Form
{
    private readonly byte[] _bytes;
    private readonly string _suggested;
    private readonly byte[] _originalBytes;
    private readonly string _originalSuggested;

    public ImageViewerForm(string title, string subtitle, string[] lines, byte[] bytes, string suggested,
        string ocrText = null, byte[] originalBytes = null, string originalSuggested = null)
    {
        _bytes = bytes;
        _suggested = suggested;
        _originalBytes = (originalBytes != null && originalBytes.Length > 0) ? originalBytes : null;
        _originalSuggested = String.IsNullOrEmpty(originalSuggested) ? suggested : originalSuggested;
        bool hasOcr = !String.IsNullOrEmpty(ocrText);
        int footHeight = hasOcr ? 246 : 118;
        Text = title;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(640, 520);
        Size = new Size(900, hasOcr ? 820 : 720);
        BackColor = Color.FromArgb(239, 242, 247);
        Font = new Font("Microsoft YaHei UI", 9F);

        TableLayoutPanel root = new TableLayoutPanel();
        root.Dock = DockStyle.Fill;
        root.ColumnCount = 1;
        root.RowCount = 3;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, footHeight));
        root.Margin = new Padding(0);
        Controls.Add(root);

        Panel head = new Panel();
        head.Dock = DockStyle.Fill;
        head.BackColor = Color.White;
        Label titleLabel = new Label();
        titleLabel.Text = title;
        titleLabel.Location = new Point(20, 10);
        titleLabel.Size = new Size(420, 26);
        titleLabel.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
        titleLabel.ForeColor = Color.FromArgb(44, 62, 107);
        head.Controls.Add(titleLabel);
        Label subLabel = new Label();
        subLabel.Text = subtitle;
        subLabel.Location = new Point(20, 36);
        subLabel.Size = new Size(520, 18);
        subLabel.ForeColor = Color.FromArgb(144, 152, 170);
        head.Controls.Add(subLabel);
        root.Controls.Add(head, 0, 0);

        Panel stage = new Panel();
        stage.Dock = DockStyle.Fill;
        stage.Padding = new Padding(18);
        stage.BackColor = Color.FromArgb(239, 242, 247);
        PictureBox picture = new PictureBox();
        picture.Dock = DockStyle.Fill;
        picture.SizeMode = PictureBoxSizeMode.Zoom;
        picture.BackColor = Color.White;
        if (bytes != null && bytes.Length > 0)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(bytes))
                    picture.Image = new Bitmap(Image.FromStream(ms));
            }
            catch { picture.Image = null; }
        }
        stage.Controls.Add(picture);
        root.Controls.Add(stage, 0, 1);

        Panel foot = new Panel();
        foot.Dock = DockStyle.Fill;
        foot.BackColor = Color.White;
        int y = 10;
        if (lines != null)
        {
            foreach (string line in lines)
            {
                if (String.IsNullOrEmpty(line)) continue;
                Label label = new Label();
                label.Text = line;
                label.Location = new Point(20, y);
                label.Size = new Size(Width - 300, 20);
                label.ForeColor = Color.FromArgb(92, 103, 128);
                foot.Controls.Add(label);
                y += 21;
            }
        }

        TextBox ocrBox = null;
        if (hasOcr)
        {
            Label ocrLabel = new Label();
            ocrLabel.Text = "识别文本（OCR）";
            ocrLabel.Location = new Point(20, y + 2);
            ocrLabel.Size = new Size(220, 20);
            ocrLabel.ForeColor = Color.FromArgb(44, 62, 107);
            ocrLabel.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            foot.Controls.Add(ocrLabel);

            ocrBox = new TextBox();
            ocrBox.Multiline = true;
            ocrBox.ReadOnly = true;
            ocrBox.WordWrap = true;
            ocrBox.ScrollBars = ScrollBars.Vertical;
            ocrBox.BackColor = Color.White;
            ocrBox.Text = ocrText;
            ocrBox.SelectionStart = 0;
            ocrBox.SelectionLength = 0;
            ocrBox.TabStop = false;
            ocrBox.Location = new Point(20, y + 24);
            ocrBox.Size = new Size(600, Math.Max(60, footHeight - y - 36));
            foot.Controls.Add(ocrBox);
        }

        Button save = new Button();
        save.Text = "另存为图片";
        save.Size = new Size(130, 36);
        save.Location = new Point(0, 18);
        save.FlatStyle = FlatStyle.Flat;
        save.FlatAppearance.BorderSize = 0;
        save.BackColor = Color.FromArgb(44, 62, 107);
        save.ForeColor = Color.White;
        save.Enabled = bytes != null && bytes.Length > 0;
        save.Click += Save_Click;
        foot.Controls.Add(save);
        Button close = new Button();
        close.Text = "关闭";
        close.Size = new Size(90, 36);
        close.Location = new Point(0, 18);
        close.FlatStyle = FlatStyle.Flat;
        close.FlatAppearance.BorderSize = 0;
        close.BackColor = Color.FromArgb(226, 232, 243);
        close.ForeColor = Color.FromArgb(44, 62, 107);
        close.Click += delegate { DialogResult = DialogResult.OK; Close(); };
        foot.Controls.Add(close);
        Button saveOriginal = null;
        if (_originalBytes != null)
        {
            saveOriginal = new Button();
            saveOriginal.Text = "保存原图";
            saveOriginal.Size = new Size(100, 36);
            saveOriginal.Location = new Point(0, 18);
            saveOriginal.FlatStyle = FlatStyle.Flat;
            saveOriginal.FlatAppearance.BorderSize = 0;
            saveOriginal.BackColor = Color.FromArgb(44, 62, 107);
            saveOriginal.ForeColor = Color.White;
            saveOriginal.Click += SaveOriginal_Click;
            foot.Controls.Add(saveOriginal);
        }
        save.BringToFront();
        close.BringToFront();
        if (saveOriginal != null) saveOriginal.BringToFront();
        root.Controls.Add(foot, 0, 2);
        Action layout = delegate {
            save.Left = foot.ClientSize.Width - 164;
            close.Left = foot.ClientSize.Width - 270;
            if (saveOriginal != null) saveOriginal.Left = foot.ClientSize.Width - 382;
            if (ocrBox != null)
            {
                ocrBox.Width = Math.Max(200, foot.ClientSize.Width - 180);
                ocrBox.Height = Math.Max(60, foot.ClientSize.Height - ocrBox.Top - 14);
            }
        };
        foot.Resize += delegate { layout(); };
        layout();
    }

    private void Save_Click(object sender, EventArgs e)
    {
        SaveBytes(_bytes, _suggested, "图片");
    }

    private void SaveOriginal_Click(object sender, EventArgs e)
    {
        SaveBytes(_originalBytes, _originalSuggested, "原图");
    }

    private void SaveBytes(byte[] data, string suggested, string label)
    {
        SaveFileDialog dialog = new SaveFileDialog();
        dialog.Filter = "图片文件 (*.jpg;*.png)|*.jpg;*.png|所有文件 (*.*)|*.*";
        dialog.FileName = suggested;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllBytes(dialog.FileName, data);
            MessageBox.Show(this, label + "已保存：\n" + dialog.FileName, "保存成功");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "保存失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (Control control in Controls)
            {
                TableLayoutPanel root = control as TableLayoutPanel;
                if (root == null || root.RowCount < 2) continue;
                Panel stage = root.GetControlFromPosition(0, 1) as Panel;
                if (stage == null) continue;
                foreach (Control child in stage.Controls)
                {
                    PictureBox picture = child as PictureBox;
                    if (picture != null && picture.Image != null) { picture.Image.Dispose(); picture.Image = null; }
                }
            }
        }
        base.Dispose(disposing);
    }
}
