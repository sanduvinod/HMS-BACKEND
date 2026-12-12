using System;
using System.IO;
using System.Threading.Tasks;

namespace HMS.Application.Security;

public static class UploadFileTypes
{
    public sealed record Kind(string Extension, string ContentType);
    public static readonly Kind Pdf = new(".pdf", "application/pdf");
    public static readonly Kind Png = new(".png", "image/png");
    public static readonly Kind Jpeg = new(".jpg", "image/jpeg");
    public static readonly Kind Webp = new(".webp", "image/webp");
    public static readonly Kind Gif = new(".gif", "image/gif");

    public static async Task<Kind?> DetectAsync(Stream s)
    {
        var h = new byte[12];
        var read = 0;
        while (read < h.Length) { var n = await s.ReadAsync(h.AsMemory(read, h.Length - read)); if (n == 0) break; read += n; }
        if (s.CanSeek) s.Position = 0;
        if (read >= 5 && h[0] == '%' && h[1] == 'P' && h[2] == 'D' && h[3] == 'F' && h[4] == '-') return Pdf;
        if (read >= 8 && h[0] == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G' && h[4] == 0x0D && h[5] == 0x0A && h[6] == 0x1A && h[7] == 0x0A) return Png;
        if (read >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return Jpeg;
        if (read >= 6 && h[0] == 'G' && h[1] == 'I' && h[2] == 'F' && h[3] == '8' && (h[4] == '7' || h[4] == '9') && h[5] == 'a') return Gif;
        if (read >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' && h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P') return Webp;
        return null;
    }

    public static bool ExtensionMatches(string fileName, Kind kind)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return kind == Jpeg ? ext is ".jpg" or ".jpeg" : ext == kind.Extension;
    }
}
