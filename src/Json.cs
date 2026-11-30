using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class J
{
    private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

    static J()
    {
        Serializer.MaxJsonLength = 64 * 1024 * 1024;
    }

    public static object Parse(string text)
    {
        if (String.IsNullOrEmpty(text)) return null;
        return Serializer.DeserializeObject(text);
    }

    public static string Stringify(object value)
    {
        return Serializer.Serialize(value);
    }

    public static object Clone(object value)
    {
        if (value == null) return null;
        return Parse(Stringify(value));
    }

    public static Dictionary<string, object> Obj(object value)
    {
        Dictionary<string, object> dict = value as Dictionary<string, object>;
        return dict ?? new Dictionary<string, object>();
    }

    public static object[] Arr(object value)
    {
        object[] arr = value as object[];
        return arr ?? new object[0];
    }

    public static string Str(object value)
    {
        if (value == null) return "";
        if (value is string) return (string)value;
        if (value is bool) return ((bool)value) ? "true" : "false";
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    public static double Num(object value, double fallback)
    {
        if (value == null) return fallback;
        double result;
        if (Double.TryParse(Str(value), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out result)) return result;
        return fallback;
    }

    public static int Int(object value, int fallback)
    {
        return (int)Num(value, fallback);
    }

    public static bool Bool(object value)
    {
        if (value == null) return false;
        if (value is bool) return (bool)value;
        string s = Str(value).Trim().ToLowerInvariant();
        return s == "1" || s == "true" || s == "yes";
    }

    public static object Get(Dictionary<string, object> obj, string key)
    {
        if (obj == null || key == null) return null;
        object value;
        return obj.TryGetValue(key, out value) ? value : null;
    }

    public static void Set(Dictionary<string, object> obj, string key, object value)
    {
        if (obj == null) return;
        obj[key] = value;
    }

    public static Dictionary<string, object> Shallow(Dictionary<string, object> source)
    {
        Dictionary<string, object> copy = new Dictionary<string, object>();
        if (source == null) return copy;
        foreach (KeyValuePair<string, object> pair in source) copy[pair.Key] = pair.Value;
        return copy;
    }

    public static List<object> ToList(object value)
    {
        List<object> list = new List<object>();
        foreach (object item in Arr(value)) list.Add(item);
        return list;
    }
}
