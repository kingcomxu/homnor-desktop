using System;
using System.IO;

internal static class AppPaths
{
    private static string _root;

    public static string Root
    {
        get
        {
            if (_root == null)
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (String.IsNullOrEmpty(appData))
                    appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                _root = Path.Combine(appData, "Homnor");
            }
            return _root;
        }
    }

    public static string DataRoot { get { return Path.Combine(Root, "data"); } }

    public static string WebView2Root { get { return Path.Combine(Root, "WebView2"); } }

    public static string PrepareDataRoot()
    {
        string target = DataRoot;
        string legacy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
        try
        {
            Directory.CreateDirectory(target);
            if (!String.Equals(Path.GetFullPath(target), Path.GetFullPath(legacy), StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(legacy))
            {
                foreach (string source in Directory.GetFiles(legacy, "*", SearchOption.AllDirectories))
                {
                    string relative = source.Substring(legacy.Length).TrimStart(Path.DirectorySeparatorChar);
                    string destination = Path.Combine(target, relative);
                    string directory = Path.GetDirectoryName(destination);
                    if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                    if (!File.Exists(destination)) File.Copy(source, destination, false);
                }
            }
        }
        catch { }
        return target;
    }
}
