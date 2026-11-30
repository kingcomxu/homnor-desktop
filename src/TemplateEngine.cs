using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

internal static class TemplateEngine
{
    private static readonly Regex Placeholder = new Regex(@"\{\{([^}]+)\}\}", RegexOptions.Compiled);
    private static readonly Regex BracketPath = new Regex(@"^([^\[]+)\[([^\]]+)\]$", RegexOptions.Compiled);
    private static readonly Regex ExactPlaceholder = new Regex(@"^\{\{([^}]+)\}\}$", RegexOptions.Compiled);
    private static readonly Regex AddExpression = new Regex(@"^(\d+)\s*\+\s*(\d+)$", RegexOptions.Compiled);

    public static object GetPath(string path, Dictionary<string, object> ctx)
    {
        if (String.IsNullOrEmpty(path) || ctx == null) return null;
        Match bracket = BracketPath.Match(path);
        if (bracket.Success)
        {
            object container = GetPath(bracket.Groups[1].Value.Trim(), ctx);
            string keyExpr = bracket.Groups[2].Value.Trim();
            string key;
            if (keyExpr.Length > 1 && ((keyExpr[0] == '\'' && keyExpr[keyExpr.Length - 1] == '\'') ||
                (keyExpr[0] == '"' && keyExpr[keyExpr.Length - 1] == '"')))
            {
                key = keyExpr.Substring(1, keyExpr.Length - 2);
            }
            else
            {
                key = J.Str(GetPath(keyExpr, ctx));
            }
            Dictionary<string, object> dict = container as Dictionary<string, object>;
            if (dict == null || String.IsNullOrEmpty(key)) return null;
            object value;
            return dict.TryGetValue(key, out value) ? value : null;
        }
        object current = ctx;
        string[] parts = path.Split('.');
        for (int i = 0; i < parts.Length; i++)
        {
            Dictionary<string, object> dict = current as Dictionary<string, object>;
            if (dict == null) return null;
            object value;
            if (!dict.TryGetValue(parts[i], out value)) return null;
            current = value;
        }
        return current;
    }

    public static string CleanText(string text)
    {
        if (text == null) return "";
        string result = Regex.Replace(text, @"\s+·\s*", " · ");
        result = Regex.Replace(result, @"^\s*·\s*", "");
        result = Regex.Replace(result, @"\s*·\s*$", "");
        return result.Trim();
    }

    private static object ResolveExpression(string expr, Dictionary<string, object> ctx)
    {
        object value = GetPath(expr.Trim(), ctx);
        if (value == null) return "";
        if (value is Dictionary<string, object> || value is object[]) return "";
        return value;
    }

    public static object Interpolate(object value, Dictionary<string, object> ctx)
    {
        if (value is string)
        {
            string text = (string)value;
            string replaced = Placeholder.Replace(text, delegate(Match m)
            {
                return J.Str(ResolveExpression(m.Groups[1].Value, ctx));
            });
            return CleanText(replaced);
        }
        if (value is object[])
        {
            object[] source = (object[])value;
            object[] result = new object[source.Length];
            for (int i = 0; i < source.Length; i++) result[i] = Interpolate(source[i], ctx);
            return result;
        }
        Dictionary<string, object> dict = value as Dictionary<string, object>;
        if (dict != null)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> pair in dict) result[pair.Key] = Interpolate(pair.Value, ctx);
            return result;
        }
        return value;
    }

    public static bool Truthy(object value)
    {
        if (value == null) return false;
        object[] arr = value as object[];
        if (arr != null) return arr.Length > 0;
        if (value is string) return ((string)value).Trim().Length > 0;
        Dictionary<string, object> dict = value as Dictionary<string, object>;
        if (dict != null) return dict.Count > 0;
        if (value is bool) return (bool)value;
        return J.Num(value, 0) != 0;
    }

    public static bool EvaluateWhen(string when, Dictionary<string, object> ctx)
    {
        if (String.IsNullOrEmpty(when)) return true;
        string[] parts = Regex.Split(when, @"&&|\|\|");
        bool any = when.IndexOf("||", StringComparison.Ordinal) >= 0;
        bool result = !any;
        foreach (string raw in parts)
        {
            string part = raw.Trim();
            if (part.Length == 0) continue;
            bool negated = part[0] == '!';
            if (negated) part = part.Substring(1).Trim();
            Match exact = ExactPlaceholder.Match(part);
            object value = exact.Success ? GetPath(exact.Groups[1].Value, ctx) : Interpolate(part, ctx);
            bool hit = Truthy(value);
            if (negated) hit = !hit;
            if (any)
            {
                if (hit) return true;
            }
            else
            {
                if (!hit) return false;
            }
        }
        return result;
    }

    private static object IndexValue(object expr, int index, Dictionary<string, object> ctx)
    {
        if (expr == null) return index + 1;
        if (expr is int || expr is double || expr is long || expr is short) return J.Int(expr, index + 1);
        string text = J.Str(expr).Trim();
        if (text.StartsWith("index", StringComparison.Ordinal))
            text = index.ToString(CultureInfo.InvariantCulture) + text.Substring(5);
        Match add = AddExpression.Match(text);
        if (add.Success)
            return Int32.Parse(add.Groups[1].Value, CultureInfo.InvariantCulture) +
                   Int32.Parse(add.Groups[2].Value, CultureInfo.InvariantCulture);
        Dictionary<string, object> local = J.Shallow(ctx);
        local["index"] = index;
        return Interpolate(text, local);
    }

    private static Dictionary<string, object> ApplyStyle(Dictionary<string, object> block)
    {
        Dictionary<string, object> outBlock = J.Shallow(block);
        Dictionary<string, object> style = J.Obj(J.Get(block, "style"));
        string[] keys = new string[] { "size", "weight", "color", "align", "lineHeight" };
        foreach (string key in keys)
        {
            if (J.Get(outBlock, key) == null && J.Get(style, key) != null)
                outBlock[key] = J.Get(style, key);
        }
        return outBlock;
    }

    private static object NormalizeBlock(object rawBlock, Dictionary<string, object> ctx)
    {
        Dictionary<string, object> compiled = J.Obj(Interpolate(rawBlock, ctx));
        Dictionary<string, object> value = ApplyStyle(compiled);
        if (J.Get(value, "text") != null) value["text"] = CleanText(J.Str(J.Get(value, "text")));
        if (J.Get(value, "empty") != null && String.IsNullOrEmpty(J.Str(J.Get(value, "text"))))
            value["text"] = CleanText(J.Str(J.Get(value, "empty")));
        string[] remove = new string[] { "when", "source", "as", "layoutStepY", "block", "rowsFrom", "indexExpr" };
        foreach (string key in remove) value.Remove(key);

        string type = J.Str(J.Get(value, "type"));
        if (type == "fields")
        {
            List<object> items = new List<object>();
            foreach (object raw in J.Arr(J.Get(value, "items")))
            {
                Dictionary<string, object> item = J.Obj(raw);
                if (Truthy(J.Get(item, "value"))) items.Add(item);
            }
            if (items.Count == 0)
                return Paragraph(J.Get(value, "id"), J.Get(value, "empty"), J.Get(value, "layout"),
                    J.Get(value, "size"), J.Get(value, "color"));
            value["items"] = items.ToArray();
        }
        else if (type == "table")
        {
            List<object> rows = new List<object>();
            foreach (object rawRow in J.Arr(J.Get(value, "rows")))
            {
                object[] rawCells = J.Arr(rawRow);
                object[] cells = new object[rawCells.Length];
                bool hasValue = false;
                for (int i = 0; i < rawCells.Length; i++)
                {
                    string cell = CleanText(J.Str(rawCells[i]));
                    if (cell.Length == 0) cell = "—";
                    else hasValue = true;
                    cells[i] = cell;
                }
                if (hasValue) rows.Add(cells);
            }
            if (rows.Count == 0)
                return Paragraph(J.Get(value, "id"), J.Get(value, "empty"), J.Get(value, "layout"),
                    J.Get(value, "size"), J.Get(value, "color"));
            value["rows"] = rows.ToArray();
        }
        return value;
    }

    private static Dictionary<string, object> Paragraph(object id, object empty, object layout, object size, object color)
    {
        Dictionary<string, object> p = new Dictionary<string, object>();
        p["id"] = id == null ? "" : id;
        p["type"] = "paragraph";
        p["text"] = CleanText(J.Str(empty == null ? "（尚未填写）" : empty));
        p["layout"] = layout == null ? new Dictionary<string, object>() : layout;
        p["size"] = size == null ? 26 : size;
        p["color"] = color == null ? "secondary" : color;
        return p;
    }

    private static object[] CompileRepeat(Dictionary<string, object> block, Dictionary<string, object> ctx)
    {
        object[] source = J.Arr(GetPath(J.Str(J.Get(block, "source")), ctx));
        if (source.Length == 0)
        {
            if (J.Get(block, "empty") != null)
                return new object[] { Paragraph(J.Get(block, "id"), J.Get(block, "empty"),
                    J.Get(block, "layout"), 26, "secondary") };
            return new object[0];
        }
        string alias = J.Str(J.Get(block, "as"));
        if (alias.Length == 0) alias = "item";
        int columns = Math.Max(1, J.Int(J.Get(block, "columns"), 1));
        int perPage = Math.Max(0, J.Int(J.Get(block, "perPage"), 0));
        double stepX = J.Num(J.Get(block, "layoutStepX"), 0);
        double stepY = J.Num(J.Get(block, "layoutStepY"), 0);
        string alignLast = J.Str(J.Get(block, "alignLast"));
        bool grid = columns > 1 || perPage > 0;

        List<object> result = new List<object>();
        for (int index = 0; index < source.Length; index++)
        {
            Dictionary<string, object> childCtx = J.Shallow(ctx);
            childCtx["index"] = index;
            childCtx[alias] = source[index];
            Dictionary<string, object> compiled = J.Obj(NormalizeBlock(J.Get(block, "block"), childCtx));
            compiled["id"] = J.Str(J.Get(block, "id")) + "." + index.ToString(CultureInfo.InvariantCulture);
            if (J.Str(J.Get(compiled, "type")) == "tocItem")
                compiled["index"] = IndexValue(J.Get(block, "indexExpr"), index, ctx);

            Dictionary<string, object> layout = J.Obj(J.Get(compiled, "layout"));
            if (grid && layout.Count > 0)
            {
                int pageIndex = perPage > 0 ? index / perPage : 0;
                int posInPage = perPage > 0 ? index % perPage : index;
                int col = posInPage % columns;
                int row = posInPage / columns;
                double baseX = J.Num(J.Get(layout, "x"), 0);
                double baseY = J.Num(J.Get(layout, "y"), 0);
                double baseW = J.Num(J.Get(layout, "w"), 0);
                int totalThisPage = perPage > 0 ? Math.Min(perPage, source.Length - pageIndex * perPage) : source.Length;
                int lastRow = (totalThisPage - 1) / columns;
                int countLastRow = totalThisPage - lastRow * columns;
                double x = baseX + col * stepX;
                if (alignLast == "center" && row == lastRow && countLastRow < columns)
                {
                    double rowWidth = (countLastRow - 1) * stepX + baseW;
                    double alignWidth = J.Num(J.Get(block, "alignWidth"), 0);
                    if (alignWidth == 0) alignWidth = (columns - 1) * stepX + baseW;
                    x = baseX + (alignWidth - rowWidth) / 2;
                }
                Dictionary<string, object> newLayout = J.Shallow(layout);
                newLayout["x"] = x;
                newLayout["y"] = baseY + row * stepY;
                compiled["layout"] = newLayout;
                if (pageIndex > 0) compiled["__page"] = pageIndex;
            }
            else if (layout.Count > 0 && stepY != 0)
            {
                Dictionary<string, object> newLayout = J.Shallow(layout);
                newLayout["y"] = J.Num(J.Get(layout, "y"), 0) + index * stepY;
                compiled["layout"] = newLayout;
            }
            result.Add(compiled);
        }
        return result.ToArray();
    }

    private static object CompileBlock(object rawBlock, Dictionary<string, object> ctx)
    {
        Dictionary<string, object> block = J.Obj(rawBlock);
        if (block.Count == 0) return null;
        if (!EvaluateWhen(J.Str(J.Get(block, "when")), ctx)) return null;
        string type = J.Str(J.Get(block, "type"));
        if (type == "repeat") return CompileRepeat(block, ctx);

        if (type == "table" && J.Get(block, "rowsFrom") != null)
        {
            object[] source = J.Arr(GetPath(J.Str(J.Get(block, "rowsFrom")), ctx));
            object[] pattern = J.Arr(J.Get(block, "rows"));
            List<object> rows = new List<object>();
            foreach (object row in source)
            {
                Dictionary<string, object> rowCtx = J.Shallow(ctx);
                rowCtx["row"] = row;
                foreach (object rawCells in pattern)
                {
                    object[] cellsPattern = J.Arr(rawCells);
                    object[] cells = new object[cellsPattern.Length];
                    for (int i = 0; i < cellsPattern.Length; i++) cells[i] = Interpolate(cellsPattern[i], rowCtx);
                    rows.Add(cells);
                }
            }
            Dictionary<string, object> table = J.Shallow(block);
            table["rows"] = rows.ToArray();
            table.Remove("rowsFrom");
            return NormalizeBlock(table, ctx);
        }
        return NormalizeBlock(block, ctx);
    }

    private static object[] CompileBlocks(object rawBlocks, Dictionary<string, object> ctx)
    {
        List<object> result = new List<object>();
        foreach (object block in J.Arr(rawBlocks))
        {
            object compiled = CompileBlock(block, ctx);
            if (compiled == null) continue;
            object[] list = compiled as object[];
            if (list != null) result.AddRange(list);
            else result.Add(compiled);
        }
        return result.ToArray();
    }

    private static object[] CompileDecor(object rawDecor, Dictionary<string, object> ctx)
    {
        List<object> result = new List<object>();
        foreach (object raw in J.Arr(rawDecor))
        {
            Dictionary<string, object> item = J.Obj(raw);
            if (item.Count == 0) continue;
            if (!EvaluateWhen(J.Str(J.Get(item, "when")), ctx)) continue;
            Dictionary<string, object> compiled = J.Obj(Interpolate(item, ctx));
            if (J.Get(compiled, "z") == null) compiled["z"] = 1;
            result.Add(compiled);
        }
        return result.ToArray();
    }

    private static object[] CompilePage(string kind, Dictionary<string, object> templatePage,
        Dictionary<string, object> ctx, Dictionary<string, object> extra)
    {
        Dictionary<string, object> basePage = new Dictionary<string, object>();
        basePage["kind"] = kind;
        if (extra != null)
            foreach (KeyValuePair<string, object> pair in extra) basePage[pair.Key] = pair.Value;

        Dictionary<string, object> template = J.Obj(J.Get(ctx, "template"));
        object background = J.Get(templatePage, "background");
        if (background == null) background = J.Get(template, "background");
        basePage["background"] = Interpolate(background, ctx);

        List<object> decor = new List<object>();
        Dictionary<string, object> defaults = J.Obj(J.Get(template, "defaults"));
        decor.AddRange(CompileDecor(J.Get(defaults, "decor"), ctx));
        decor.AddRange(CompileDecor(J.Get(templatePage, "decor"), ctx));
        basePage["decor"] = decor.ToArray();

        object[] blocks = CompileBlocks(J.Get(templatePage, "blocks"), ctx);
        List<object> main = new List<object>();
        List<List<object>> groups = new List<List<object>>();
        foreach (object raw in blocks)
        {
            Dictionary<string, object> block = J.Obj(raw);
            int pageNum = J.Int(J.Get(block, "__page"), 0);
            block.Remove("__page");
            if (pageNum > 0)
            {
                while (groups.Count < pageNum) groups.Add(new List<object>());
                groups[pageNum - 1].Add(block);
            }
            else
            {
                main.Add(block);
            }
        }

        List<object> headers = new List<object>();
        foreach (object raw in main)
        {
            Dictionary<string, object> block = J.Obj(raw);
            object repeatFlag = J.Get(block, "repeatOnContinuation");
            if (J.Str(J.Get(block, "type")) == "sectionTitle" &&
                (repeatFlag == null || J.Bool(repeatFlag)))
                headers.Add(J.Shallow(block));
        }

        List<object> pages = new List<object>();
        Dictionary<string, object> first = J.Shallow(basePage);
        first["blocks"] = main.ToArray();
        pages.Add(first);
        for (int i = 0; i < groups.Count; i++)
        {
            Dictionary<string, object> page = J.Shallow(basePage);
            List<object> continuation = new List<object>();
            continuation.AddRange(headers);
            continuation.AddRange(groups[i]);
            page["blocks"] = continuation.ToArray();
            page["continuation"] = extra != null && J.Get(extra, "key") != null
                ? J.Get(extra, "key") : (object)(i + 1);
            pages.Add(page);
        }
        return pages.ToArray();
    }

    public static Dictionary<string, object> CompileTemplate(Dictionary<string, object> template,
        Dictionary<string, object> context)
    {
        Dictionary<string, object> ctx = J.Shallow(context);
        Dictionary<string, object> rawAssets = J.Obj(Interpolate(J.Get(template, "assets"), ctx));
        ctx["assets"] = rawAssets;
        Dictionary<string, object> assets = J.Obj(Interpolate(rawAssets, ctx));

        Dictionary<string, object> sections = J.Obj(J.Get(template, "sections"));
        List<object> order = new List<object>();
        foreach (object key in J.Arr(J.Get(ctx, "order")))
        {
            if (sections.ContainsKey(J.Str(key))) order.Add(key);
        }
        ctx["order"] = order.ToArray();

        Dictionary<string, object> gb = J.Obj(J.Get(template, "genderBackgrounds"));
        if (gb.Count > 0 && J.Get(gb, "pages") != null)
        {
            Dictionary<string, object> genderPages = J.Obj(J.Get(gb, "pages"));
            bool isGirl = J.Str(J.Get(J.Obj(J.Get(ctx, "basic")), "gender")) == J.Str(J.Get(gb, "femaleValue"));
            string suffix = isGirl ? J.Str(J.Get(gb, "femaleSuffix")) : J.Str(J.Get(gb, "maleSuffix"));
            if (suffix.Length == 0) suffix = isGirl ? "Girl" : "Boy";
            Dictionary<string, object> genderBg = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> pair in genderPages)
            {
                string assetKey = J.Str(pair.Value) + suffix;
                object resolved;
                genderBg[pair.Key] = assets.TryGetValue(assetKey, out resolved) ? resolved : assetKey;
            }
            Dictionary<string, object> basic = J.Shallow(J.Obj(J.Get(ctx, "basic")));
            basic["genderBg"] = genderBg;
            ctx["basic"] = basic;
        }

        List<object> pages = new List<object>();
        Dictionary<string, object> templatePages = J.Obj(J.Get(template, "pages"));
        pages.AddRange(CompilePage("cover", J.Obj(J.Get(templatePages, "cover")), ctx, null));
        pages.AddRange(CompilePage("toc", J.Obj(J.Get(templatePages, "toc")), ctx, null));
        foreach (object rawKey in order)
        {
            string key = J.Str(rawKey);
            Dictionary<string, object> sectionCtx = J.Shallow(ctx);
            sectionCtx["key"] = key;
            Dictionary<string, object> extra = new Dictionary<string, object>();
            extra["key"] = key;
            Dictionary<string, object> titles = J.Obj(J.Get(ctx, "titles"));
            object title;
            extra["title"] = titles.TryGetValue(key, out title) ? title : key;
            pages.AddRange(CompilePage("section", J.Obj(J.Get(sections, key)), sectionCtx, extra));
        }
        pages.AddRange(CompilePage("ending", J.Obj(J.Get(templatePages, "ending")), ctx, null));

        Dictionary<string, object> metaInfo = new Dictionary<string, object>();
        metaInfo["childId"] = J.Get(ctx, "childId");
        metaInfo["child"] = J.Get(ctx, "child");
        metaInfo["template"] = J.Get(ctx, "templateId") != null ? J.Get(ctx, "templateId") : J.Get(J.Obj(J.Get(template, "meta")), "id");
        metaInfo["title"] = J.Get(J.Obj(J.Get(template, "meta")), "title");
        metaInfo["generatedAt"] = J.Get(ctx, "today");
        metaInfo["order"] = order.ToArray();
        metaInfo["filledCount"] = J.Get(ctx, "filledCount");
        Dictionary<string, object> pageInfo = J.Obj(J.Get(template, "page"));
        metaInfo["pageSize"] = new Dictionary<string, object> {
            { "width", J.Get(pageInfo, "width") }, { "height", J.Get(pageInfo, "height") }
        };
        metaInfo["maxPages"] = J.Get(pageInfo, "maxPages");

        Dictionary<string, object> doc = new Dictionary<string, object>();
        doc["version"] = 1;
        doc["meta"] = metaInfo;
        doc["theme"] = Interpolate(J.Get(template, "theme"), ctx);
        doc["assets"] = assets;
        doc["pages"] = pages.ToArray();
        return doc;
    }
}
