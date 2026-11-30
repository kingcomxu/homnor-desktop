using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

internal class DataStore
{
    private static readonly Regex InvalidName = new Regex(@"[\\/:*?""<>|\r\n\t]", RegexOptions.Compiled);
    private static readonly Regex SpaceRun = new Regex(@"\s+", RegexOptions.Compiled);
    private static readonly Regex ExtPattern = new Regex(@"\.([a-zA-Z0-9]{2,5})(?:\?|$)", RegexOptions.Compiled);

    private readonly Dictionary<string, string> _filesByPath =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _byFileId =
        new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _childDirs =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private Dictionary<string, object> _data;
    private object[] _children = new object[0];
    private object[] _awards = new object[0];
    private object[] _documents = new object[0];
    private object[] _resumes = new object[0];
    private object[] _shares = new object[0];

    public string Root { get; private set; }
    public Dictionary<string, object> Data { get { return _data; } }
    public object[] Children { get { return _children; } }
    public object[] Awards { get { return _awards; } }
    public object[] Documents { get { return _documents; } }
    public object[] Resumes { get { return _resumes; } }
    public object[] Shares { get { return _shares; } }

    public static string Validate(string root)
    {
        if (String.IsNullOrEmpty(root) || !Directory.Exists(root)) return "data 目录不存在。";
        string jsonPath = Path.Combine(root, "data.json");
        if (!File.Exists(jsonPath)) return "data 目录下缺少 data.json。";
        try
        {
            Dictionary<string, object> data = J.Obj(J.Parse(File.ReadAllText(jsonPath, Encoding.UTF8)));
            Dictionary<string, object> collections = J.Obj(J.Get(data, "collections"));
            object[] children = J.Arr(J.Get(collections, "children"));
            if (children.Length == 0) return "data.json 中没有孩子档案。";
            return null;
        }
        catch (Exception ex)
        {
            return "data.json 无法解析：" + ex.Message;
        }
    }

    public static void ImportZips(string[] zipPaths, string targetRoot, bool backupExisting)
    {
        string fullTarget = Path.GetFullPath(targetRoot);
        if (Directory.Exists(fullTarget))
        {
            if (!backupExisting) Directory.Delete(fullTarget, true);
            else
            {
                string backup = fullTarget + ".bak";
                if (Directory.Exists(backup)) Directory.Delete(backup, true);
                Directory.Move(fullTarget, backup);
            }
        }
        Directory.CreateDirectory(fullTarget);
        bool sawDataJson = false;
        try
        {
            foreach (string zipPath in zipPaths)
            {
                if (!File.Exists(zipPath)) throw new FileNotFoundException("找不到数据文件：" + zipPath, zipPath);
                using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = SafeRelative(entry.FullName);
                        if (relative.Length == 0) continue;
                        string target = Path.Combine(fullTarget, relative.Replace('/', Path.DirectorySeparatorChar));
                        string dir = Path.GetDirectoryName(target);
                        if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        bool isDataJson = String.Equals(Path.GetFileName(relative), "data.json",
                            StringComparison.OrdinalIgnoreCase);
                        if (isDataJson && sawDataJson) continue;
                        if (isDataJson) sawDataJson = true;
                        using (Stream input = entry.Open())
                        using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write))
                            input.CopyTo(output);
                    }
                }
            }
            string error = Validate(fullTarget);
            if (error != null) throw new InvalidDataException(error);
        }
        catch
        {
            if (Directory.Exists(fullTarget)) Directory.Delete(fullTarget, true);
            if (backupExisting && Directory.Exists(fullTarget + ".bak"))
                Directory.Move(fullTarget + ".bak", fullTarget);
            throw;
        }
    }

    private static string SafeRelative(string name)
    {
        if (String.IsNullOrEmpty(name)) return "";
        string normalized = name.Replace('\\', '/');
        if (normalized.StartsWith("/", StringComparison.Ordinal) || normalized.IndexOf(':') >= 0) return "";
        string[] parts = normalized.Split('/');
        List<string> safe = new List<string>();
        foreach (string part in parts)
        {
            if (part.Length == 0 || part == ".") continue;
            if (part == "..") return "";
            safe.Add(part);
        }
        return String.Join("/", safe.ToArray());
    }

    public void LoadFolder(string root)
    {
        string error = Validate(root);
        if (error != null) throw new InvalidDataException(error);
        Root = Path.GetFullPath(root);
        string json = File.ReadAllText(Path.Combine(Root, "data.json"), Encoding.UTF8);
        _data = J.Obj(J.Parse(json));
        Dictionary<string, object> collections = J.Obj(J.Get(_data, "collections"));
        _children = J.Arr(J.Get(collections, "children"));
        _awards = J.Arr(J.Get(collections, "awards"));
        _documents = J.Arr(J.Get(collections, "documents"));
        _resumes = J.Arr(J.Get(collections, "resumes"));
        _shares = J.Arr(J.Get(collections, "shares"));
        BuildFileIndex();
    }

    private void BuildFileIndex()
    {
        _filesByPath.Clear();
        _byFileId.Clear();
        _childDirs.Clear();
        string rootFull = Path.GetFullPath(Root);
        foreach (string file in Directory.GetFiles(rootFull, "*", SearchOption.AllDirectories))
        {
            string relative = file.Substring(rootFull.Length).Replace('\\', '/').TrimStart('/');
            if (!_filesByPath.ContainsKey(relative)) _filesByPath[relative] = file;
        }

        HashSet<string> usedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _children.Length; i++)
        {
            Dictionary<string, object> child = J.Obj(_children[i]);
            string name = J.Str(J.Get(child, "name"));
            if (name.Length == 0) name = J.Str(J.Get(child, "nickname"));
            string fallback = "孩子_" + (i + 1).ToString("00", CultureInfo.InvariantCulture);
            string dir = J.Str(J.Get(child, "_dir"));
            if (dir.Length == 0) dir = SafeName(name, fallback);
            int n = 2;
            while (usedDirs.Contains(dir)) dir = dir + "_" + n++;
            usedDirs.Add(dir);
            string id = J.Str(J.Get(child, "_id"));
            if (id.Length > 0) _childDirs[id] = dir;
        }

        List<FilePlan> plans = new List<FilePlan>();
        for (int i = 0; i < _children.Length; i++)
        {
            Dictionary<string, object> row = J.Obj(_children[i]);
            string dir = ChildDir(J.Str(J.Get(row, "_id")));
            AddPlan(plans, J.Str(J.Get(row, "avatar_fileid")), dir, "头像", "children_" + (i + 1));
        }
        for (int i = 0; i < _awards.Length; i++)
        {
            Dictionary<string, object> row = J.Obj(_awards[i]);
            string dir = ChildDir(J.Str(J.Get(row, "child_id")));
            string label = LabelOf("awards", row, i);
            AddPlan(plans, J.Str(J.Get(row, "image_fileid")), dir + "/奖状", label, "awards_" + (i + 1));
            AddPlan(plans, J.Str(J.Get(row, "thumb_fileid")), dir + "/奖状缩略图", label, "awards_" + (i + 1));
            AddPlan(plans, J.Str(J.Get(row, "original_fileid")), dir + "/奖状原图", label, "awards_" + (i + 1));
        }
        for (int i = 0; i < _documents.Length; i++)
        {
            Dictionary<string, object> row = J.Obj(_documents[i]);
            string dir = ChildDir(J.Str(J.Get(row, "child_id")));
            AddPlan(plans, J.Str(J.Get(row, "file_id")), dir + "/证件",
                LabelOf("documents", row, i), "documents_" + (i + 1));
        }
        foreach (FilePlan plan in plans)
        {
            if (String.IsNullOrEmpty(plan.FileId) ||
                plan.FileId.IndexOf("cloud://", StringComparison.Ordinal) != 0) continue;
            if (_byFileId.ContainsKey(plan.FileId)) continue;
            string found = FindFile(plan);
            if (found != null) _byFileId[plan.FileId] = found;
        }
    }

    private string ChildDir(string childId)
    {
        string dir;
        return _childDirs.TryGetValue(childId, out dir) ? dir : "未归属孩子";
    }

    private static void AddPlan(List<FilePlan> plans, string fileId, string dir, string rawName, string fallback)
    {
        if (String.IsNullOrEmpty(fileId)) return;
        string ext = ExtOf(fileId);
        string name = SafeName(rawName, fallback) + ext;
        string full = dir + "/" + name;
        plans.Add(new FilePlan {
            FileId = fileId, Dir = dir, Name = name, Path = full,
            BaseName = name.Substring(0, name.Length - ext.Length), Ext = ext
        });
    }

    private string FindFile(FilePlan plan)
    {
        for (int n = 1; n <= 50; n++)
        {
            string candidate = n == 1 ? plan.Path : plan.Dir + "/" + plan.BaseName + "-" + n + plan.Ext;
            string found;
            if (_filesByPath.TryGetValue(candidate, out found)) return found;
        }
        foreach (KeyValuePair<string, string> pair in _filesByPath)
        {
            string path = pair.Key;
            int slash = path.LastIndexOf('/');
            string dir = slash >= 0 ? path.Substring(0, slash) : "";
            if (!dir.Equals(plan.Dir, StringComparison.OrdinalIgnoreCase)) continue;
            string file = slash >= 0 ? path.Substring(slash + 1) : path;
            if (!file.StartsWith(plan.BaseName, StringComparison.OrdinalIgnoreCase)) continue;
            if (!file.EndsWith(plan.Ext, StringComparison.OrdinalIgnoreCase)) continue;
            return pair.Value;
        }
        return null;
    }

    public static string SafeName(string input, string fallback)
    {
        string s = input ?? "";
        s = InvalidName.Replace(s, " ");
        s = SpaceRun.Replace(s, " ").Trim();
        if (s.Length > 60) s = s.Substring(0, 60);
        return s.Length > 0 ? s : fallback;
    }

    private static string ExtOf(string fileId)
    {
        Match match = ExtPattern.Match(fileId ?? "");
        return match.Success ? "." + match.Groups[1].Value.ToLowerInvariant() : ".jpg";
    }

    private static string LabelOf(string collection, Dictionary<string, object> row, int index)
    {
        string seq = (index + 1).ToString("000", CultureInfo.InvariantCulture);
        if (collection == "awards")
        {
            string date = J.Str(J.Get(row, "award_date")).Trim();
            if (date.Length == 0) date = J.Str(J.Get(row, "date")).Trim();
            string level = J.Str(J.Get(row, "level")).Trim();
            string title = J.Str(J.Get(row, "title")).Trim();
            if (title.Length == 0) title = J.Str(J.Get(row, "award_name")).Trim();
            if (title.Length == 0) title = J.Str(J.Get(row, "name")).Trim();
            List<string> parts = new List<string>();
            if (date.Length > 0) parts.Add(date);
            if (level.Length > 0 && !title.StartsWith(level, StringComparison.Ordinal)) parts.Add(level);
            if (title.Length > 0) parts.Add(title);
            return parts.Count > 0 ? String.Join("_", parts.ToArray()) : "奖状_" + seq;
        }
        if (collection == "children")
        {
            string name = J.Str(J.Get(row, "name")).Trim();
            if (name.Length == 0) name = J.Str(J.Get(row, "nickname")).Trim();
            return name.Length > 0 ? name : "孩子_" + seq;
        }
        if (collection == "documents")
        {
            string type = J.Str(J.Get(row, "doc_type"));
            if (type.Length == 0) type = J.Str(J.Get(row, "type"));
            if (type.Length == 0) type = "证件";
            string extra = J.Str(J.Get(row, "title"));
            if (extra.Length == 0) extra = J.Str(J.Get(row, "name"));
            return extra.Length > 0 ? type + "_" + extra : type;
        }
        return collection + "_" + seq;
    }

    public bool HasFile(string fileId)
    {
        return !String.IsNullOrEmpty(fileId) && _byFileId.ContainsKey(fileId);
    }

    public byte[] GetBytes(string fileId)
    {
        string path;
        if (String.IsNullOrEmpty(fileId) || !_byFileId.TryGetValue(fileId, out path)) return null;
        if (!File.Exists(path)) return null;
        return File.ReadAllBytes(path);
    }

    public string GetRelativePath(string fileId)
    {
        string path;
        if (String.IsNullOrEmpty(fileId) || !_byFileId.TryGetValue(fileId, out path)) return null;
        if (!File.Exists(path)) return null;
        return RelativeOf(path);
    }

    public Image GetImage(string fileId)
    {
        byte[] bytes = GetBytes(fileId);
        if (bytes == null || bytes.Length == 0) return null;
        using (MemoryStream ms = new MemoryStream(bytes))
        using (Image temp = Image.FromStream(ms)) return new Bitmap(temp);
    }

    public void Save()
    {
        if (_data == null || Root == null) return;
        Dictionary<string, object> collections = J.Obj(J.Get(_data, "collections"));
        collections["children"] = _children;
        collections["awards"] = _awards;
        collections["documents"] = _documents;
        collections["resumes"] = _resumes;
        collections["shares"] = _shares;
        _data["collections"] = collections;
        _data["updatedAt"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        File.WriteAllText(Path.Combine(Root, "data.json"), J.Stringify(_data), new UTF8Encoding(false));
        BuildFileIndex();
    }

    public string GetChildName(string childId)
    {
        foreach (object raw in _children)
        {
            Dictionary<string, object> child = J.Obj(raw);
            if (J.Str(J.Get(child, "_id")) == childId)
            {
                string name = J.Str(J.Get(child, "name"));
                return name.Length > 0 ? name : J.Str(J.Get(child, "nickname"));
            }
        }
        return "孩子";
    }

    public void UpdateChild(Dictionary<string, object> child, string avatarPath)
    {
        string id = J.Str(J.Get(child, "_id"));
        if (id.Length == 0) throw new InvalidOperationException("孩子缺少 _id。");
        int index = -1;
        for (int i = 0; i < _children.Length; i++)
            if (J.Str(J.Get(J.Obj(_children[i]), "_id")) == id) { index = i; break; }
        if (index < 0) throw new InvalidOperationException("找不到孩子档案。");
        Dictionary<string, object> updated = J.Obj(J.Clone(child));
        updated["_dir"] = ChildDir(id);
        if (!String.IsNullOrEmpty(avatarPath) && File.Exists(avatarPath))
        {
            string ext = Path.GetExtension(avatarPath);
            if (ext.Length == 0) ext = ".jpg";
            string rel = ChildDir(id) + "/头像" + ext;
            string target = UniquePath(Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar)));
            rel = RelativeOf(target);
            File.Copy(avatarPath, target, true);
            updated["avatar_fileid"] = CloudId(rel);
        }
        _children[index] = updated;

        for (int i = 0; i < _resumes.Length; i++)
        {
            Dictionary<string, object> resume = J.Obj(_resumes[i]);
            if (J.Str(J.Get(resume, "child_id")) != id) continue;
            Dictionary<string, object> data = J.Obj(J.Get(resume, "data"));
            Dictionary<string, object> basic = J.Obj(J.Get(data, "basic"));
            basic["name"] = J.Get(updated, "name");
            basic["gender"] = J.Get(updated, "gender");
            basic["birth_date"] = J.Get(updated, "birthday");
            basic["school"] = J.Get(updated, "school");
            basic["grade"] = J.Get(updated, "grade");
        }
        Save();
    }

    public void AddAward(Dictionary<string, object> award, string imagePath)
    {
        string childId = J.Str(J.Get(award, "child_id"));
        if (!_childDirs.ContainsKey(childId)) throw new InvalidOperationException("找不到孩子的目录。");
        Dictionary<string, object> added = J.Obj(J.Clone(award));
        added["_id"] = "award_" + Guid.NewGuid().ToString("N");
        added["child_id"] = childId;
        added["created_at"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        added["in_report"] = true;
        int index = _awards.Length;
        string label = SafeName(LabelOf("awards", added, index), "奖状_" + (index + 1));
        if (!String.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
        {
            string ext = Path.GetExtension(imagePath);
            if (ext.Length == 0) ext = ".jpg";
            string imageRel = ChildDir(childId) + "/奖状/" + label + ext;
            string thumbRel = ChildDir(childId) + "/奖状缩略图/" + label + ext;
            string imageTarget = UniquePath(Path.Combine(Root, imageRel.Replace('/', Path.DirectorySeparatorChar)));
            string thumbTarget = UniquePath(Path.Combine(Root, thumbRel.Replace('/', Path.DirectorySeparatorChar)));
            File.Copy(imagePath, imageTarget, true);
            File.Copy(imagePath, thumbTarget, true);
            added["image_fileid"] = CloudId(RelativeOf(imageTarget));
            added["thumb_fileid"] = CloudId(RelativeOf(thumbTarget));
        }
        List<object> awards = new List<object>(_awards);
        awards.Add(added);
        _awards = awards.ToArray();
        foreach (object raw in _resumes)
        {
            Dictionary<string, object> resume = J.Obj(raw);
            if (J.Str(J.Get(resume, "child_id")) != childId) continue;
            Dictionary<string, object> data = J.Obj(J.Get(resume, "data"));
            Dictionary<string, object> awardSection = J.Obj(J.Get(data, "awards"));
            List<object> ids = new List<object>(J.Arr(J.Get(awardSection, "ids")));
            ids.Add(J.Get(added, "_id"));
            awardSection["ids"] = ids.ToArray();
        }
        Save();
    }

    public void AddDocument(Dictionary<string, object> doc, string imagePath)
    {
        string childId = J.Str(J.Get(doc, "child_id"));
        if (!_childDirs.ContainsKey(childId)) throw new InvalidOperationException("找不到孩子的目录。");
        Dictionary<string, object> added = J.Obj(J.Clone(doc));
        added["_id"] = "doc_" + Guid.NewGuid().ToString("N");
        added["child_id"] = childId;
        added["created_at"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        int index = _documents.Length;
        string label = SafeName(LabelOf("documents", added, index), "证件_" + (index + 1));
        if (!String.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
        {
            string ext = Path.GetExtension(imagePath);
            if (ext.Length == 0) ext = ".jpg";
            string rel = ChildDir(childId) + "/证件/" + label + ext;
            string target = UniquePath(Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar)));
            File.Copy(imagePath, target, true);
            added["file_id"] = CloudId(RelativeOf(target));
        }
        List<object> docs = new List<object>(_documents);
        docs.Add(added);
        _documents = docs.ToArray();
        Save();
    }

    public void SaveResume(string childId, Dictionary<string, object> data)
    {
        if (String.IsNullOrEmpty(childId)) throw new InvalidOperationException("缺少孩子 ID。");
        if (data == null) throw new ArgumentNullException("data");
        int index = -1;
        string bestStamp = "";
        for (int i = 0; i < _resumes.Length; i++)
        {
            Dictionary<string, object> row = J.Obj(_resumes[i]);
            if (J.Str(J.Get(row, "child_id")) != childId) continue;
            string stamp = J.Str(J.Get(row, "updated_at"));
            if (String.CompareOrdinal(stamp, bestStamp) > 0) { index = i; bestStamp = stamp; }
        }
        string now = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        List<object> list = new List<object>(_resumes);
        if (index >= 0)
        {
            Dictionary<string, object> updated = J.Obj(J.Clone(_resumes[index]));
            updated["data"] = data;
            updated["updated_at"] = now;
            list[index] = updated;
        }
        else
        {
            list.Add(new Dictionary<string, object> {
                { "_id", "resume_" + Guid.NewGuid().ToString("N") },
                { "child_id", childId },
                { "order", DefaultResumeOrder() },
                { "data", data },
                { "template", "standard" },
                { "created_at", now },
                { "updated_at", now }
            });
        }
        _resumes = list.ToArray();
        Save();
    }

    private static object[] DefaultResumeOrder()
    {
        return new object[] { "basic", "letter", "parent", "recommend", "study", "awards" };
    }

    private string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path);
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for (int n = 2; n < 1000; n++)
        {
            string candidate = Path.Combine(dir, name + "-" + n + ext);
            if (!File.Exists(candidate)) return candidate;
        }
        return Path.Combine(dir, name + "-" + Guid.NewGuid().ToString("N") + ext);
    }

    private string RelativeOf(string fullPath)
    {
        return fullPath.Substring(Path.GetFullPath(Root).Length)
            .Replace('\\', '/').TrimStart('/');
    }

    private static string CloudId(string relative)
    {
        return "cloud://local/" + relative;
    }

    private class FilePlan
    {
        public string FileId;
        public string Dir;
        public string Name;
        public string Path;
        public string BaseName;
        public string Ext;
    }
}
