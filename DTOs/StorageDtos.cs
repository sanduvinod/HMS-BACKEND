using System;

namespace HMS.Application.DTOs;

public class FileUploadResultDto
{
    public string FileUrl { get; set; }
    public string FileKey { get; set; }
    public string FileName { get; set; }
    public string ContentType { get; set; }
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}
