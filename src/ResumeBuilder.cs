using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

internal static class ResumeBuilder
{
    private static Dictionary<string, object> _template;
    private static readonly string[] OrderKeys = new string[] {
        "basic", "letter", "parent", "recommend", "study", "awards"
    };

    private static Dictionary<string, object> StandardTemplate()
    {
        if (_template != null) return _template;
        Assembly assembly = Assembly.GetExecutingAssembly();
        using (Stream stream = assembly.GetManifestResourceStream("Homnor.StandardTemplate.json"))
        {
            if (stream == null) throw new InvalidOperationException("内置标准模板资源缺失。");
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                _template = J.Obj(J.Parse(reader.ReadToEnd()));
            }
        }
        return _template;
    }

    private static object[] DefaultOrder()
    {
        object[] result = new object[OrderKeys.Length];
        for (int i = 0; i < OrderKeys.Length; i++) result[i] = OrderKeys[i];
        return result;
    }

    private static object[] NormalizeOrder(object rawOrder)
    {
        List<string> rest = new List<string>();
        foreach (object raw in J.Arr(rawOrder))
        {
            string key = J.Str(raw);
            if (key == "basic" || Array.IndexOf(OrderKeys, key) < 0 || rest.Contains(key)) continue;
            rest.Add(key);
        }
        foreach (string key in OrderKeys)
        {
            if (key != "basic" && !rest.Contains(key)) rest.Add(key);
        }
        object[] result = new object[rest.Count + 1];
        result[0] = "basic";
        for (int i = 0; i < rest.Count; i++) result[i + 1] = rest[i];
        return result;
    }

    private static Dictionary<string, object> BlankData()
    {
        Dictionary<string, object> basic = new Dictionary<string, object>();
        string[] fields = new string[] {
            "name", "gender", "birth_date", "school", "grade", "address",
            "father_name", "father_education", "father_company", "father_phone",
            "mother_name", "mother_education", "mother_company", "mother_phone"
        };
        foreach (string field in fields) basic[field] = "";
        Dictionary<string, object> data = new Dictionary<string, object>();
        data["basic"] = basic;
        data["study"] = new Dictionary<string, object> { { "rows", new object[0] } };
        data["awards"] = new Dictionary<string, object> { { "ids", new object[0] } };
        data["parent"] = new Dictionary<string, object> { { "words", "" } };
        data["letter"] = new Dictionary<string, object> { { "content", "" } };
        data["recommend"] = new Dictionary<string, object> { { "content", "" } };
        return data;
    }

    private static Dictionary<string, object> NormalizeResume(object raw, string childId)
    {
        Dictionary<string, object> source = J.Obj(raw);
        Dictionary<string, object> data = BlankData();
        Dictionary<string, object> rawData = J.Obj(J.Get(source, "data"));
        foreach (KeyValuePair<string, object> pair in data)
        {
            Dictionary<string, object> target = J.Obj(pair.Value);
            Dictionary<string, object> incoming = J.Obj(J.Get(rawData, pair.Key));
            foreach (KeyValuePair<string, object> field in incoming) target[field.Key] = field.Value;
        }
        Dictionary<string, object> parent = J.Obj(data["parent"]);
        if (J.Str(J.Get(parent, "words")).Trim().Length == 0)
        {
            string mother = J.Str(J.Get(parent, "mother_words")).Trim();
            string father = J.Str(J.Get(parent, "father_words")).Trim();
            List<string> legacy = new List<string>();
            if (mother.Length > 0) legacy.Add(mother);
            if (father.Length > 0) legacy.Add(father);
            if (legacy.Count > 0) parent["words"] = String.Join("\n", legacy.ToArray());
        }
        Dictionary<string, object> resume = new Dictionary<string, object>();
        resume["_id"] = J.Get(source, "_id");
        resume["child_id"] = J.Str(J.Get(source, "child_id")).Length > 0 ? J.Get(source, "child_id") : childId;
        resume["order"] = NormalizeOrder(J.Get(source, "order"));
        resume["data"] = data;
        resume["template"] = J.Str(J.Get(source, "template")).Length > 0 ? J.Get(source, "template") : "standard";
        resume["updated_at"] = J.Get(source, "updated_at");
        return resume;
    }

    private static Dictionary<string, object> PrefillBasic(Dictionary<string, object> data,
        Dictionary<string, object> child)
    {
        Dictionary<string, object> basic = J.Obj(J.Get(data, "basic"));
        if (child == null) return basic;
        if (J.Str(J.Get(basic, "name")).Trim().Length == 0) basic["name"] = J.Get(child, "name");
        if (J.Str(J.Get(basic, "gender")).Trim().Length == 0) basic["gender"] = J.Get(child, "gender");
        if (J.Str(J.Get(basic, "birth_date")).Trim().Length == 0) basic["birth_date"] = J.Get(child, "birthday");
        if (J.Str(J.Get(basic, "school")).Trim().Length == 0) basic["school"] = J.Get(child, "school");
        if (J.Str(J.Get(basic, "grade")).Trim().Length == 0) basic["grade"] = J.Get(child, "grade");
        return basic;
    }

    private static bool IsFilled(string key, Dictionary<string, object> data, object[] awards)
    {
        Dictionary<string, object> section = J.Obj(J.Get(data, key));
        if (key == "basic")
        {
            string[] fields = new string[] { "name", "school", "father_name", "mother_name", "address" };
            foreach (string field in fields) if (J.Str(J.Get(section, field)).Trim().Length > 0) return true;
            return false;
        }
        if (key == "study")
        {
            foreach (object raw in J.Arr(J.Get(section, "rows")))
            {
                Dictionary<string, object> row = J.Obj(raw);
                string[] fields = new string[] { "term", "chinese", "math", "english", "comprehensive" };
                foreach (string field in fields)
                    if (J.Str(J.Get(row, field)).Trim().Length > 0) return true;
            }
            return false;
        }
        if (key == "awards")
            return J.Arr(J.Get(section, "ids")).Length > 0 && awards.Length > 0;
        if (key == "parent")
            return J.Str(J.Get(section, "words")).Trim().Length > 0;
        return J.Str(J.Get(section, "content")).Trim().Length > 0;
    }

    private static Dictionary<string, object> FindChild(DataStore zip, string childId)
    {
        foreach (object raw in zip.Children)
        {
            Dictionary<string, object> child = J.Obj(raw);
            if (J.Str(J.Get(child, "_id")) == childId) return child;
        }
        return null;
    }

    private static object FindResume(DataStore zip, string childId)
    {
        object best = null;
        string bestStamp = "";
        foreach (object raw in zip.Resumes)
        {
            Dictionary<string, object> resume = J.Obj(raw);
            if (J.Str(J.Get(resume, "child_id")) != childId) continue;
            string stamp = J.Str(J.Get(resume, "updated_at"));
            if (String.CompareOrdinal(stamp, bestStamp) > 0)
            {
                best = raw;
                bestStamp = stamp;
            }
        }
        return best;
    }

    private static object[] SelectedAwards(DataStore zip, string childId, Dictionary<string, object> data)
    {
        Dictionary<string, object> awardSection = J.Obj(J.Get(data, "awards"));
        object[] ids = J.Arr(J.Get(awardSection, "ids"));
        List<object> selected = new List<object>();
        foreach (object rawId in ids)
        {
            string id = J.Str(rawId);
            if (id.Length == 0) continue;
            foreach (object raw in zip.Awards)
            {
                Dictionary<string, object> award = J.Obj(raw);
                if (J.Str(J.Get(award, "_id")) != id) continue;
                if (J.Str(J.Get(award, "child_id")).Length > 0 &&
                    J.Str(J.Get(award, "child_id")) != childId) continue;
                Dictionary<string, object> copy = J.Obj(J.Clone(raw));
                string thumb = J.Str(J.Get(copy, "thumb_fileid"));
                string image = J.Str(J.Get(copy, "image_fileid"));
                if (thumb.Length == 0 || !zip.HasFile(thumb))
                {
                    if (zip.HasFile(image)) copy["thumb_fileid"] = image;
                }
                selected.Add(copy);
                break;
            }
        }
        return selected.ToArray();
    }

    public static Dictionary<string, object> Build(DataStore zip, string childId, out string childName)
    {
        Dictionary<string, object> child = FindChild(zip, childId);
        if (child == null) throw new InvalidOperationException("找不到孩子档案：" + childId);
        childName = J.Str(J.Get(child, "name"));
        if (childName.Length == 0) childName = J.Str(J.Get(child, "nickname"));

        Dictionary<string, object> resume = NormalizeResume(FindResume(zip, childId), childId);
        Dictionary<string, object> data = J.Obj(resume["data"]);
        PrefillBasic(data, child);
        object[] order = J.Arr(resume["order"]);
        object[] awards = SelectedAwards(zip, childId, data);

        int filled = 0;
        foreach (object raw in order) if (IsFilled(J.Str(raw), data, awards)) filled++;

        Dictionary<string, object> titles = new Dictionary<string, object>();
        titles["basic"] = "基本情况";
        titles["study"] = "学习成绩";
        titles["awards"] = "获奖情况";
        titles["parent"] = "家长寄语";
        titles["letter"] = "自荐信";
        titles["recommend"] = "班主任推荐信";

        string today = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        Dictionary<string, object> meta = new Dictionary<string, object>();
        meta["today"] = today;
        meta["template"] = "standard";
        meta["title"] = "入 学 简 历";

        Dictionary<string, object> ink = new Dictionary<string, object>();
        string gender = J.Str(J.Get(child, "gender"));
        if (gender.Length == 0) gender = J.Str(J.Get(J.Obj(J.Get(data, "basic")), "gender"));
        ink["isGirl"] = gender.Trim() == "女";

        Dictionary<string, object> ctx = new Dictionary<string, object>();
        ctx["childId"] = childId;
        ctx["child"] = child;
        ctx["template"] = StandardTemplate();
        ctx["templateId"] = "standard";
        ctx["today"] = today;
        ctx["order"] = order;
        ctx["titles"] = titles;
        ctx["filledCount"] = filled;
        ctx["basic"] = J.Get(data, "basic");
        ctx["study"] = J.Get(data, "study");
        ctx["awards"] = J.Get(data, "awards");
        ctx["parent"] = J.Get(data, "parent");
        ctx["letter"] = J.Get(data, "letter");
        ctx["recommend"] = J.Get(data, "recommend");
        ctx["selectedAwards"] = awards;
        ctx["allAwards"] = zip.Awards;
        ctx["ink"] = ink;
        ctx["meta"] = meta;
        return TemplateEngine.CompileTemplate(StandardTemplate(), ctx);
    }
}
