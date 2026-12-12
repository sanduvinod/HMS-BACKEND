using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using HMS.Application.Common.Interfaces;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/storage")]
[Authorize]
public class StorageController : ControllerBase
{
    private readonly IStorageService _storageService;
    private readonly ICurrentUserService _currentUserService;

    public StorageController(IStorageService storageService, ICurrentUserService currentUserService)
    {
        _storageService = storageService;
        _currentUserService = currentUserService;
    }

    [RequirePermission(Permissions.StorageUpload)]
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(20971520)]
    public async Task<ActionResult<FileUploadResultDto>> UploadFile(
        IFormFile file,
        [FromForm] string folder = "general")
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "No file was uploaded or file is empty." });
        }

        folder = (folder ?? "general").Trim().Replace("..", "").Replace("\\", "/").TrimStart('/');
        if (string.IsNullOrWhiteSpace(folder)) folder = "general";

        var targetHospitalId = _currentUserService.HospitalId;
        if (!targetHospitalId.HasValue)
            return StatusCode(403, new { code = "FORBIDDEN", message = "Uploads belong to a hospital account." });
        if (!folder.StartsWith($"h_{targetHospitalId.Value}/"))
        {
            folder = $"h_{targetHospitalId.Value}/{folder}";
        }

        string originalFileName = Path.GetFileName(file.FileName);
        if (file.Length > 20 * 1024 * 1024) return BadRequest(new { message = "Files can be up to 20 MB." });

        using var stream = file.OpenReadStream();

        var kind = await UploadFileTypes.DetectAsync(stream);
        if (kind == null || !UploadFileTypes.ExtensionMatches(originalFileName, kind))
            return BadRequest(new { message = "Only PDF, PNG, JPEG, WebP or GIF files can be uploaded, and the file must match its extension." });
        string contentType = kind.ContentType;

        if (folder.EndsWith("/certificates/doctors", StringComparison.OrdinalIgnoreCase)
            || folder.Contains("/certificates/doctors/", StringComparison.OrdinalIgnoreCase))
        {
            var header = new byte[5];
            var read = await stream.ReadAsync(header, 0, header.Length);
            stream.Position = 0;
            var isPdf = string.Equals(Path.GetExtension(originalFileName), ".pdf", StringComparison.OrdinalIgnoreCase)
                && string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
                && read == 5 && header[0] == '%' && header[1] == 'P' && header[2] == 'D' && header[3] == 'F' && header[4] == '-';
            if (!isPdf)
                return BadRequest(new { message = "Doctor licences must be uploaded as PDF files only." });
        }

        var result = await _storageService.UploadAsync(stream, originalFileName, contentType, folder);

        return Ok(result);
    }

    [HttpGet("file/{*fileKey}")]
    public async Task<IActionResult> GetFile(string fileKey)
    {
        fileKey = (fileKey ?? "").Trim().Replace("..", "").Replace("\\", "/").TrimStart('/');
        var hospitalId = _currentUserService.HospitalId;
        if (!hospitalId.HasValue || !fileKey.StartsWith($"h_{hospitalId.Value}/"))
            return StatusCode(403, new { code = "FORBIDDEN", message = "You can only open files belonging to your hospital." });
        var stream = await _storageService.OpenReadAsync(fileKey);
        if (stream == null) return NotFound(new { message = "File not found." });
        var ext = Path.GetExtension(fileKey).ToLowerInvariant();
        var type = ext switch { ".pdf" => "application/pdf", ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", ".gif" => "image/gif", _ => "application/octet-stream" };
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        return File(stream, type);
    }

    [HttpDelete("{*fileKey}")]
    [RequirePermission(Permissions.StorageDelete)]
    public async Task<IActionResult> DeleteFile(string fileKey)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
            return BadRequest(new { message = "File key is required." });

        fileKey = fileKey.Trim().Replace("..", "").Replace("\\", "/").TrimStart('/');

        var targetHospitalId = _currentUserService.HospitalId;
        if (!targetHospitalId.HasValue || !fileKey.StartsWith($"h_{targetHospitalId.Value}/"))
        {
            return StatusCode(403, new { code = "FORBIDDEN", message = "You can only delete files belonging to your hospital." });
        }

        bool deleted = await _storageService.DeleteAsync(fileKey);
        if (!deleted)
            return NotFound(new { message = "File not found or could not be deleted." });

        return Ok(new { message = "File deleted successfully", fileKey });
    }
}
