using System;
using System.IO;
using System.Threading.Tasks;

namespace HMS.Application.Common;

public static class ImageFiles
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string Rule = "Choose a JPEG, PNG or WebP image up to 5 MB.";

    public sealed record Kind(string ContentType, string Extension);

    public static Kind? Detect(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return new("image/jpeg", ".jpg");
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A) return new("image/png", ".png");
        if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return new("image/webp", ".webp");
        return null;
    }

    public static async Task<(MemoryStream Buffer, Kind Kind)> ReadAsync(Stream content, long length)
    {
        if (length <= 0 || length > MaxBytes) throw AppException.Http(400, new { message = Rule });
        var buffer = new MemoryStream();
        await content.CopyToAsync(buffer);
        if (buffer.Length == 0 || buffer.Length > MaxBytes) throw AppException.Http(400, new { message = Rule });
        var kind = Detect(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)) ?? throw AppException.Http(400, new { message = Rule });
        buffer.Position = 0;
        return (buffer, kind);
    }

    public static string ContentTypeOf(string key) => Path.GetExtension(key).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };
}
