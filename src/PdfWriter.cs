using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

internal static class PdfWriter
{
    public static void Write(string path, List<byte[]> pages, int width, int height)
    {
        if (pages == null || pages.Count == 0) throw new ArgumentException("没有可导出的页面。", "pages");
        int count = 2 + pages.Count * 3;
        long[] offsets = new long[count + 1];
        using (MemoryStream ms = new MemoryStream())
        {
            WriteText(ms, "%PDF-1.4\n");
            WriteObject(ms, offsets, 1, "<< /Type /Catalog /Pages 2 0 R >>\n");

            StringBuilder kids = new StringBuilder();
            for (int i = 0; i < pages.Count; i++)
            {
                if (i > 0) kids.Append(" ");
                kids.Append((3 + i * 3).ToString(CultureInfo.InvariantCulture));
                kids.Append(" 0 R");
            }
            WriteObject(ms, offsets, 2, "<< /Type /Pages /Kids [" + kids.ToString() + "] /Count " +
                pages.Count.ToString(CultureInfo.InvariantCulture) + " >>\n");

            string box = "0 0 " + Num(width) + " " + Num(height);
            for (int i = 0; i < pages.Count; i++)
            {
                int pageObj = 3 + i * 3;
                int contentObj = pageObj + 1;
                int imageObj = pageObj + 2;
                WriteObject(ms, offsets, pageObj,
                    "<< /Type /Page /Parent 2 0 R /MediaBox [" + box + "] " +
                    "/Resources << /XObject << /Im0 " + imageObj + " 0 R >> >> " +
                    "/Contents " + contentObj + " 0 R >>\n");

                string content = "q " + Num(width) + " 0 0 " + Num(height) + " 0 0 cm /Im0 Do Q\n";
                byte[] contentBytes = Encoding.ASCII.GetBytes(content);
                WriteObject(ms, offsets, contentObj, "<< /Length " + contentBytes.Length + " >>\nstream\n");
                ms.Write(contentBytes, 0, contentBytes.Length);
                WriteText(ms, "endstream\n");

                byte[] jpeg = pages[i];
                WriteObject(ms, offsets, imageObj,
                    "<< /Type /XObject /Subtype /Image /Width " + width + " /Height " + height +
                    " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " +
                    jpeg.Length + " >>\nstream\n");
                ms.Write(jpeg, 0, jpeg.Length);
                WriteText(ms, "\nendstream\n");
            }

            long xref = ms.Position;
            WriteText(ms, "xref\n0 " + (count + 1) + "\n");
            WriteText(ms, "0000000000 65535 f \n");
            for (int i = 1; i <= count; i++)
            {
                WriteText(ms, offsets[i].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
            }
            WriteText(ms, "trailer\n<< /Size " + (count + 1) + " /Root 1 0 R >>\n");
            WriteText(ms, "startxref\n" + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");

            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!String.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllBytes(path, ms.ToArray());
        }
    }

    private static string Num(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static void WriteText(Stream stream, string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void WriteObject(Stream stream, long[] offsets, int number, string header)
    {
        offsets[number] = stream.Position;
        WriteText(stream, number.ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
        WriteText(stream, header);
    }
}
