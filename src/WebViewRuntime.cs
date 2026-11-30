using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

internal static class WebViewRuntime
{
    private static bool _bootstrapped;
    private static string _loaderDir;

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool SetDllDirectory(string lpPathName);

    public static void Bootstrap()
    {
        if (_bootstrapped) return;
        _bootstrapped = true;
        AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;
        _loaderDir = ExtractLoader();
        if (!String.IsNullOrEmpty(_loaderDir)) SetDllDirectory(_loaderDir);
    }

    public static bool IsAvailable()
    {
        Bootstrap();
        try
        {
            string version = CoreWebView2Environment.GetAvailableBrowserVersionString(null);
            return !String.IsNullOrEmpty(version);
        }
        catch
        {
            return false;
        }
    }

    public static bool PromptInstall()
    {
        DialogResult result = MessageBox.Show(
            "未检测到 Microsoft Edge WebView2 Runtime。\n\n" +
            "请安装后再使用新版界面；也可以先继续使用旧版界面。\n" +
            "是否打开官方下载页面？",
            "需要 WebView2 Runtime",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (result == DialogResult.Yes)
        {
            try
            {
                Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
            }
            catch { }
        }
        return false;
    }

    private static string ExtractLoader()
    {
        string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
        string resource;
        if (String.Equals(arch, "ARM64", StringComparison.OrdinalIgnoreCase)) resource = "Homnor.WebView2Loader.arm64.dll";
        else if (Environment.Is64BitProcess) resource = "Homnor.WebView2Loader.x64.dll";
        else resource = "Homnor.WebView2Loader.x86.dll";
        string dir = Path.Combine(Path.GetTempPath(), "HomnorDesktop", "WebView2");
        string path = Path.Combine(dir, "WebView2Loader.dll");
        try
        {
            byte[] bytes = ReadResource(resource);
            if (bytes == null) return null;
            if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length)
            {
                Directory.CreateDirectory(dir);
                string temp = path + ".tmp";
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            return dir;
        }
        catch
        {
            return null;
        }
    }

    private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs e)
    {
        string name = new AssemblyName(e.Name).Name;
        if (name == "Microsoft.Web.WebView2.Core")
            return LoadResource("Homnor.WebView2.Core.dll");
        if (name == "Microsoft.Web.WebView2.WinForms")
            return LoadResource("Homnor.WebView2.WinForms.dll");
        return null;
    }

    private static Assembly LoadResource(string name)
    {
        byte[] bytes = ReadResource(name);
        return bytes == null ? null : Assembly.Load(bytes);
    }

    private static byte[] ReadResource(string name)
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        using (Stream stream = assembly.GetManifestResourceStream(name))
        {
            if (stream == null) return null;
            byte[] data = new byte[stream.Length];
            int offset = 0;
            while (offset < data.Length)
            {
                int read = stream.Read(data, offset, data.Length - offset);
                if (read <= 0) break;
                offset += read;
            }
            return data;
        }
    }

    public static string ReadUtf8Resource(string name)
    {
        byte[] data = ReadResource(name);
        return data == null ? "" : Encoding.UTF8.GetString(data);
    }
}
