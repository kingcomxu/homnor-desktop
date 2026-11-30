using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "--selftest")
        {
            SelfTest(args[1], args[2]);
            return;
        }
        if (args.Length >= 3 && args[0] == "--selftest-page")
        {
            SelfTestPage(args[1], args[2], args.Length >= 4 ? args[3] : "0");
            return;
        }
        if (args.Length >= 2 && args[0] == "--selftest-map")
        {
            SelfTestMap(args[1]);
            return;
        }
        if (args.Length >= 2 && args[0] == "--selftest-edit")
        {
            SelfTestEdit(args[1]);
            return;
        }
        if (args.Length >= 2 && args[0] == "--open")
        {
            RunGui(args[1], 3);
            return;
        }
        if (args.Length >= 3 && args[0] == "--open-tab")
        {
            RunGui(args[1], Int32.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture));
            return;
        }
        RunGui(null, 3);
    }

    private static void RunGui(string zip, int tab)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        WebViewRuntime.Bootstrap();
        if (!WebViewRuntime.IsAvailable())
        {
            WebViewRuntime.PromptInstall();
            Application.Run(new MainForm(zip, tab));
            return;
        }
        Application.Run(new WebViewMainForm(zip, tab));
    }

    private static Dictionary<string, object> BuildDoc(DataStore store)
    {
        if (store.Children.Length == 0) throw new InvalidDataException("数据中没有孩子档案。");
        Dictionary<string, object> child = J.Obj(store.Children[0]);
        string id = J.Str(J.Get(child, "_id"));
        string name;
        return ResumeBuilder.Build(store, id, out name);
    }

    private static DataStore LoadZipForTest(string zipPath, out string tempRoot)
    {
        tempRoot = Path.Combine(Path.GetTempPath(), "homnor_selftest_" + Guid.NewGuid().ToString("N"));
        DataStore.ImportZips(new string[] { zipPath }, tempRoot, false);
        DataStore store = new DataStore();
        store.LoadFolder(tempRoot);
        return store;
    }

    private static void CleanupTemp(string tempRoot)
    {
        if (tempRoot != null && Directory.Exists(tempRoot))
        {
            try { Directory.Delete(tempRoot, true); }
            catch { }
        }
    }

    private static void SelfTest(string zipPath, string pdfPath)
    {
        string temp = null;
        try
        {
            DataStore store = LoadZipForTest(zipPath, out temp);
            Dictionary<string, object> doc = BuildDoc(store);
            object[] pages = J.Arr(J.Get(doc, "pages"));
            List<byte[]> images = new List<byte[]>();
            for (int i = 0; i < pages.Length; i++) images.Add(Renderer.RenderPage(doc, store, i));
            PdfWriter.Write(pdfPath, images, 1240, 1754);
            Console.WriteLine("OK children=" + store.Children.Length + " awards=" + store.Awards.Length +
                " documents=" + store.Documents.Length + " resumes=" + store.Resumes.Length +
                " pages=" + images.Count + " pdf=" + new FileInfo(pdfPath).Length);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERR " + ex.GetType().Name + ": " + ex.Message);
            Environment.ExitCode = 1;
        }
        finally { CleanupTemp(temp); }
    }

    private static void SelfTestMap(string zipPath)
    {
        string temp = null;
        try
        {
            DataStore store = LoadZipForTest(zipPath, out temp);
            Dictionary<string, object> child = J.Obj(store.Children[0]);
            string fileId = J.Str(J.Get(child, "avatar_fileid"));
            byte[] bytes = store.GetBytes(fileId);
            Console.WriteLine("avatarId=" + fileId);
            Console.WriteLine("mapped=" + store.HasFile(fileId) + " bytes=" + (bytes == null ? -1 : bytes.Length));
            Dictionary<string, object> doc = BuildDoc(store);
            Console.WriteLine("pages=" + J.Arr(J.Get(doc, "pages")).Length);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERR " + ex.GetType().Name + ": " + ex.Message);
            Environment.ExitCode = 1;
        }
        finally { CleanupTemp(temp); }
    }

    private static void SelfTestEdit(string zipPath)
    {
        string temp = null;
        try
        {
            DataStore store = LoadZipForTest(zipPath, out temp);
            int awardsBefore = store.Awards.Length;
            int docsBefore = store.Documents.Length;
            Dictionary<string, object> child = J.Obj(store.Children[0]);
            string childId = J.Str(J.Get(child, "_id"));
            child["name"] = "测试改名";
            store.UpdateChild(child, null);

            string[] images = Directory.GetFiles(temp, "*.jpg", SearchOption.AllDirectories);
            string image = images.Length > 0 ? images[0] : "";
            Dictionary<string, object> award = new Dictionary<string, object>();
            award["child_id"] = childId;
            award["title"] = "新增奖状";
            award["level"] = "市级";
            award["award_date"] = "2026-11-30";
            award["issuer"] = "测试单位";
            store.AddAward(award, image);

            Dictionary<string, object> doc = new Dictionary<string, object>();
            doc["child_id"] = childId;
            doc["type"] = "户口本";
            doc["doc_type"] = "户口本";
            doc["title"] = "新增证件";
            doc["note"] = "持久化测试";
            store.AddDocument(doc, image);

            DataStore reloaded = new DataStore();
            reloaded.LoadFolder(temp);
            Console.WriteLine("OK child=" + reloaded.GetChildName(childId) +
                " awards=" + awardsBefore + "->" + reloaded.Awards.Length +
                " documents=" + docsBefore + "->" + reloaded.Documents.Length +
                " files=" + Directory.GetFiles(temp, "*", SearchOption.AllDirectories).Length);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERR " + ex.GetType().Name + ": " + ex.Message);
            Environment.ExitCode = 1;
        }
        finally { CleanupTemp(temp); }
    }

    private static void SelfTestPage(string zipPath, string imagePath, string pageArg)
    {
        string temp = null;
        try
        {
            int page = Int32.Parse(pageArg, System.Globalization.CultureInfo.InvariantCulture);
            DataStore store = LoadZipForTest(zipPath, out temp);
            Dictionary<string, object> doc = BuildDoc(store);
            byte[] bytes = Renderer.RenderPage(doc, store, page);
            File.WriteAllBytes(imagePath, bytes);
            Console.WriteLine("OK page=" + page + " bytes=" + bytes.Length);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERR " + ex.GetType().Name + ": " + ex.Message);
            Environment.ExitCode = 1;
        }
        finally { CleanupTemp(temp); }
    }
}
