using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal class ChildEditForm : Form
{
    public Dictionary<string, object> Values;
    public string AvatarPath = "";

    private readonly Dictionary<string, object> _source;
    private readonly TextBox _name = new TextBox();
    private readonly ComboBox _gender = new ComboBox();
    private readonly TextBox _birthday = new TextBox();
    private readonly TextBox _school = new TextBox();
    private readonly TextBox _grade = new TextBox();
    private readonly TextBox _avatar = new TextBox();

    public ChildEditForm(Dictionary<string, object> child)
    {
        _source = J.Obj(J.Clone(child));
        Text = "编辑孩子档案";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(560, 420);
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(247, 249, 252);

        AddField("姓名", _name, 20, J.Str(J.Get(_source, "name")));
        _gender.DropDownStyle = ComboBoxStyle.DropDownList;
        _gender.Items.AddRange(new object[] { "男", "女", "未知" });
        string gender = J.Str(J.Get(_source, "gender"));
        _gender.SelectedIndex = gender == "女" ? 1 : (gender == "男" ? 0 : 2);
        AddField("性别", _gender, 58, "");
        AddField("出生日期", _birthday, 96, J.Str(J.Get(_source, "birthday")));
        AddField("学校", _school, 134, J.Str(J.Get(_source, "school")));
        AddField("年级", _grade, 172, J.Str(J.Get(_source, "grade")));
        AddPathField("头像图片", _avatar, 210, J.Str(J.Get(_source, "avatar_fileid")));

        Button ok = MakeButton("保存", true);
        ok.Location = new Point(340, 330);
        ok.Click += Ok_Click;
        Controls.Add(ok);
        Button cancel = MakeButton("取消", false);
        cancel.Location = new Point(452, 330);
        cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(cancel);
    }

    private void AddField(string label, Control control, int y, string value)
    {
        Label l = new Label();
        l.Text = label;
        l.Location = new Point(24, y + 6);
        l.Size = new Size(80, 22);
        l.ForeColor = Color.FromArgb(92, 103, 128);
        Controls.Add(l);
        control.Location = new Point(110, y);
        control.Size = new Size(400, 28);
        Controls.Add(control);
        control.Text = value;
    }

    private void AddPathField(string label, TextBox box, int y, string value)
    {
        AddField(label, box, y, value);
        Button browse = new Button();
        browse.Text = "选择图片";
        browse.Size = new Size(80, 28);
        browse.Location = new Point(430, y);
        browse.FlatStyle = FlatStyle.Flat;
        browse.FlatAppearance.BorderSize = 0;
        browse.BackColor = Color.FromArgb(226, 232, 243);
        browse.Click += delegate {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Filter = "图片文件 (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp";
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                box.Text = dialog.FileName;
                AvatarPath = dialog.FileName;
            }
        };
        Controls.Add(browse);
        box.Size = new Size(310, 28);
    }

    private void Ok_Click(object sender, EventArgs e)
    {
        if (_name.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "请填写姓名。", "提示");
            return;
        }
        Values = J.Obj(J.Clone(_source));
        Values["name"] = _name.Text.Trim();
        Values["gender"] = _gender.Text;
        Values["birthday"] = _birthday.Text.Trim();
        Values["birth_date"] = _birthday.Text.Trim();
        Values["school"] = _school.Text.Trim();
        Values["grade"] = _grade.Text.Trim();
        DialogResult = DialogResult.OK;
        Close();
    }

    private static Button MakeButton(string text, bool primary)
    {
        Button b = new Button();
        b.Text = text;
        b.Size = new Size(100, 34);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = primary ? Color.FromArgb(44, 62, 107) : Color.FromArgb(226, 232, 243);
        b.ForeColor = primary ? Color.White : Color.FromArgb(44, 62, 107);
        return b;
    }
}

internal class AwardEditForm : Form
{
    public Dictionary<string, object> Values;
    public string ImagePath = "";

    private readonly TextBox _title = new TextBox();
    private readonly ComboBox _level = new ComboBox();
    private readonly TextBox _date = new TextBox();
    private readonly TextBox _issuer = new TextBox();
    private readonly ComboBox _category = new ComboBox();
    private readonly TextBox _remark = new TextBox();
    private readonly TextBox _image = new TextBox();

    public AwardEditForm()
    {
        Text = "添加奖状";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(580, 460);
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(247, 249, 252);

        AddField("奖状名称", _title, 20, "");
        _level.DropDownStyle = ComboBoxStyle.DropDownList;
        _level.Items.AddRange(new object[] { "校级", "区级", "市级", "省级", "国家级", "其他" });
        _level.SelectedIndex = 0;
        AddField("级别", _level, 58, "");
        AddField("获奖日期", _date, 96, DateTime.Now.ToString("yyyy-MM-dd"));
        AddField("颁发单位", _issuer, 134, "");
        _category.DropDownStyle = ComboBoxStyle.DropDownList;
        _category.Items.AddRange(new object[] { "学业", "艺术", "体育", "科技", "品德", "其他" });
        _category.SelectedIndex = 0;
        AddField("类别", _category, 172, "");
        AddField("备注", _remark, 210, "");
        AddPathField("奖状图片", _image, 248);

        Label tip = new Label();
        tip.Text = "图片可留空；保存后会写入 data 目录并加入奖状库。";
        tip.Location = new Point(110, 286);
        tip.Size = new Size(420, 20);
        tip.ForeColor = Color.FromArgb(144, 152, 170);
        Controls.Add(tip);

        Button ok = MakeButton("保存", true);
        ok.Location = new Point(360, 380);
        ok.Click += Ok_Click;
        Controls.Add(ok);
        Button cancel = MakeButton("取消", false);
        cancel.Location = new Point(472, 380);
        cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(cancel);
    }

    private void AddField(string label, Control control, int y, string value)
    {
        Label l = new Label();
        l.Text = label;
        l.Location = new Point(24, y + 6);
        l.Size = new Size(80, 22);
        l.ForeColor = Color.FromArgb(92, 103, 128);
        Controls.Add(l);
        control.Location = new Point(110, y);
        control.Size = new Size(420, 28);
        Controls.Add(control);
        control.Text = value;
    }

    private void AddPathField(string label, TextBox box, int y)
    {
        AddField(label, box, y, "");
        Button browse = new Button();
        browse.Text = "选择图片";
        browse.Size = new Size(80, 28);
        browse.Location = new Point(450, y);
        browse.FlatStyle = FlatStyle.Flat;
        browse.FlatAppearance.BorderSize = 0;
        browse.BackColor = Color.FromArgb(226, 232, 243);
        browse.Click += delegate {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Filter = "图片文件 (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp";
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                box.Text = dialog.FileName;
                ImagePath = dialog.FileName;
            }
        };
        Controls.Add(browse);
        box.Size = new Size(330, 28);
    }

    private void Ok_Click(object sender, EventArgs e)
    {
        if (_title.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "请填写奖状名称。", "提示");
            return;
        }
        Values = new Dictionary<string, object>();
        Values["title"] = _title.Text.Trim();
        Values["level"] = _level.Text;
        Values["award_date"] = _date.Text.Trim();
        Values["issuer"] = _issuer.Text.Trim();
        Values["category"] = _category.Text;
        Values["remark"] = _remark.Text.Trim();
        Values["raw_text"] = "";
        DialogResult = DialogResult.OK;
        Close();
    }

    private static Button MakeButton(string text, bool primary)
    {
        Button b = new Button();
        b.Text = text;
        b.Size = new Size(100, 34);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = primary ? Color.FromArgb(44, 62, 107) : Color.FromArgb(226, 232, 243);
        b.ForeColor = primary ? Color.White : Color.FromArgb(44, 62, 107);
        return b;
    }
}

internal class DocumentEditForm : Form
{
    public Dictionary<string, object> Values;
    public string ImagePath = "";

    private readonly ComboBox _type = new ComboBox();
    private readonly TextBox _title = new TextBox();
    private readonly TextBox _note = new TextBox();
    private readonly TextBox _image = new TextBox();
    private readonly HashSet<string> _existing = new HashSet<string>(StringComparer.Ordinal);
    private bool _updatingName;
    private bool _nameEdited;

    public DocumentEditForm(IEnumerable<string> existingNames = null)
    {
        Text = "添加常用证件";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(580, 400);
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(247, 249, 252);

        _type.DropDownStyle = ComboBoxStyle.DropDownList;
        _type.Items.AddRange(new object[] {
            "出生医学证明", "户口本", "身份证", "护照", "医保卡", "疫苗本", "其他"
        });
        _type.SelectedIndex = 0;
        if (existingNames != null)
        {
            foreach (string name in existingNames)
                if (!String.IsNullOrWhiteSpace(name)) _existing.Add(name.Trim());
        }
        _type.SelectedIndexChanged += delegate { UpdateAutoName(); };
        _title.TextChanged += delegate {
            if (_updatingName) return;
            _nameEdited = _title.Text.Trim().Length > 0;
        };
        UpdateAutoName();
        AddField("证件类型", _type, 20);
        AddField("名称", _title, 58);
        AddField("备注", _note, 96);
        AddPathField("证件图片", _image, 134);

        Label tip = new Label();
        tip.Text = "图片可留空；保存后会写入 data 目录并加入常用证件。";
        tip.Location = new Point(110, 172);
        tip.Size = new Size(420, 20);
        tip.ForeColor = Color.FromArgb(144, 152, 170);
        Controls.Add(tip);

        Button ok = MakeButton("保存", true);
        ok.Location = new Point(360, 320);
        ok.Click += Ok_Click;
        Controls.Add(ok);
        Button cancel = MakeButton("取消", false);
        cancel.Location = new Point(472, 320);
        cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(cancel);
    }

    private void UpdateAutoName()
    {
        if (_nameEdited && _title.Text.Trim().Length > 0) return;
        string baseName = J.Str(_type.SelectedItem);
        if (baseName.Length == 0) baseName = _type.Text;
        _updatingName = true;
        _title.Text = UniqueName(baseName);
        _updatingName = false;
    }

    private string UniqueName(string name)
    {
        name = String.IsNullOrWhiteSpace(name) ? "证件" : name.Trim();
        string candidate = name;
        int suffix = 1;
        while (_existing.Contains(candidate)) candidate = name + suffix++;
        return candidate;
    }

    private void AddField(string label, Control control, int y)
    {
        Label l = new Label();
        l.Text = label;
        l.Location = new Point(24, y + 6);
        l.Size = new Size(80, 22);
        l.ForeColor = Color.FromArgb(92, 103, 128);
        Controls.Add(l);
        control.Location = new Point(110, y);
        control.Size = new Size(420, 28);
        Controls.Add(control);
    }

    private void AddPathField(string label, TextBox box, int y)
    {
        AddField(label, box, y);
        Button browse = new Button();
        browse.Text = "选择图片";
        browse.Size = new Size(80, 28);
        browse.Location = new Point(450, y);
        browse.FlatStyle = FlatStyle.Flat;
        browse.FlatAppearance.BorderSize = 0;
        browse.BackColor = Color.FromArgb(226, 232, 243);
        browse.Click += delegate {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Filter = "图片文件 (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp";
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                box.Text = dialog.FileName;
                ImagePath = dialog.FileName;
            }
        };
        Controls.Add(browse);
        box.Size = new Size(330, 28);
    }

    private void Ok_Click(object sender, EventArgs e)
    {
        Values = new Dictionary<string, object>();
        Values["type"] = _type.Text;
        Values["doc_type"] = _type.Text;
        string title = _title.Text.Trim();
        if (title.Length == 0) title = _type.Text;
        Values["title"] = UniqueName(title);
        Values["note"] = _note.Text.Trim();
        DialogResult = DialogResult.OK;
        Close();
    }

    private static Button MakeButton(string text, bool primary)
    {
        Button b = new Button();
        b.Text = text;
        b.Size = new Size(100, 34);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = primary ? Color.FromArgb(44, 62, 107) : Color.FromArgb(226, 232, 243);
        b.ForeColor = primary ? Color.White : Color.FromArgb(44, 62, 107);
        return b;
    }
}
