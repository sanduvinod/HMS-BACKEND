using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;

namespace HMS.Infrastructure.Services;

public class S3StorageService : IStorageService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<S3StorageService> _logger;
    private readonly IAmazonS3? _s3Client;
    private readonly string _bucketName;
    private readonly string _region;
    private readonly bool _useLocalFallback;
    private readonly string _localUploadDirectory;

    public S3StorageService(IConfiguration configuration, ILogger<S3StorageService> logger)
    {
        _configuration = configuration;
        _logger = logger;

        _bucketName = _configuration["AWS:BucketName"] ?? "hms-storage";
        _region = _configuration["AWS:Region"] ?? "ap-south-1";
        string? accessKey = _configuration["AWS:AccessKey"];
        string? secretKey = _configuration["AWS:SecretKey"];
        string? serviceUrl = _configuration["AWS:ServiceUrl"];

        _localUploadDirectory = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
        if (!Directory.Exists(_localUploadDirectory))
        {
            Directory.CreateDirectory(_localUploadDirectory);
        }

        bool hasAwsCreds = !string.IsNullOrWhiteSpace(accessKey) && !string.IsNullOrWhiteSpace(secretKey) && !accessKey.Contains("YOUR_");
        bool useS3 = _configuration.GetValue<bool>("AWS:UseS3");

        if (hasAwsCreds || useS3)
        {
            try
            {
                var s3Config = new AmazonS3Config
                {
                    RegionEndpoint = RegionEndpoint.GetBySystemName(_region)
                };

                if (!string.IsNullOrWhiteSpace(serviceUrl))
                {
                    s3Config.ServiceURL = serviceUrl;
                    s3Config.ForcePathStyle = true;
                }

                _s3Client = hasAwsCreds
                    ? new AmazonS3Client(accessKey, secretKey, s3Config)
                    : new AmazonS3Client(s3Config);
                _useLocalFallback = false;
                _logger.LogInformation("Amazon S3 client initialized for bucket {Bucket} in {Region}", _bucketName, _region);
            }
            catch (Exception ex)
            {
                if (useS3)
                {
                    throw new InvalidOperationException("S3 storage is enabled but its client could not be initialized.", ex);
                }

                _logger.LogWarning(ex, "Failed to initialize Amazon S3 client, defaulting to local fallback storage.");
                _s3Client = null;
                _useLocalFallback = true;
            }
        }
        else
        {
            _s3Client = null;
            _useLocalFallback = true;
            _logger.LogInformation("AWS S3 credentials not configured. S3StorageService operating in Local/Simulated Fallback mode (saving to {Dir})", _localUploadDirectory);
        }
    }

    public async Task<FileUploadResultDto> UploadAsync(
        Stream fileStream,
        string originalFileName,
        string contentType,
        string folder = "general",
        CancellationToken cancellationToken = default)
    {
        string safeFileName = SanitizeFileName(originalFileName);
        string fileExtension = Path.GetExtension(safeFileName);
        string uniqueFileKey = $"{folder.Trim('/')}/{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid()}_{safeFileName}";

        long fileSizeBytes = fileStream.Length;

        if (!_useLocalFallback && _s3Client != null)
        {
            try
            {
                var putRequest = new PutObjectRequest
                {
                    BucketName = _bucketName,
                    Key = uniqueFileKey,
                    InputStream = fileStream,
                    ContentType = contentType,
                    AutoCloseStream = false
                };

                await _s3Client.PutObjectAsync(putRequest, cancellationToken);

                return new FileUploadResultDto
                {
                    FileUrl = GetPublicUrl(uniqueFileKey),
                    FileKey = uniqueFileKey,
                    FileName = safeFileName,
                    ContentType = contentType,
                    FileSizeBytes = fileSizeBytes,
                    UploadedAtUtc = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading file {FileName} to AWS S3.", originalFileName);
                throw;
            }
        }

        string targetSubDir = Path.Combine(_localUploadDirectory, folder.Trim('/'), DateTime.UtcNow.ToString("yyyy/MM"));
        if (!Directory.Exists(targetSubDir))
        {
            Directory.CreateDirectory(targetSubDir);
        }

        string localDiskPath = Path.Combine(_localUploadDirectory, uniqueFileKey.Replace('/', Path.DirectorySeparatorChar));
        string? parentDir = Path.GetDirectoryName(localDiskPath);
        if (parentDir != null && !Directory.Exists(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        fileStream.Position = 0;
        using (var destStream = new FileStream(localDiskPath, FileMode.Create, FileAccess.Write))
        {
            await fileStream.CopyToAsync(destStream, cancellationToken);
        }

        return new FileUploadResultDto
        {
            FileUrl = GetPublicUrl(uniqueFileKey),
            FileKey = uniqueFileKey,
            FileName = safeFileName,
            ContentType = contentType,
            FileSizeBytes = fileSizeBytes,
            UploadedAtUtc = DateTime.UtcNow
        };
    }

    public async Task<FileUploadResultDto> UploadBytesAsync(
        byte[] fileBytes,
        string originalFileName,
        string contentType,
        string folder = "general",
        CancellationToken cancellationToken = default)
    {
        using var memoryStream = new MemoryStream(fileBytes);
        return await UploadAsync(memoryStream, originalFileName, contentType, folder, cancellationToken);
    }

    public async Task<bool> DeleteAsync(string fileKey, CancellationToken cancellationToken = default)
    {
        if (!_useLocalFallback && _s3Client != null)
        {
            try
            {
                var deleteRequest = new DeleteObjectRequest
                {
                    BucketName = _bucketName,
                    Key = fileKey
                };
                await _s3Client.DeleteObjectAsync(deleteRequest, cancellationToken);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file {Key} from AWS S3", fileKey);
                return false;
            }
        }

        string localDiskPath = Path.Combine(_localUploadDirectory, fileKey.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(localDiskPath))
        {
            File.Delete(localDiskPath);
            return true;
        }

        return false;
    }

    public async Task<Stream?> OpenReadAsync(string fileKey, CancellationToken cancellationToken = default)
    {
        if (!_useLocalFallback && _s3Client != null)
        {
            try
            {
                using var response = await _s3Client.GetObjectAsync(_bucketName, fileKey, cancellationToken);
                var copy = new MemoryStream();
                await response.ResponseStream.CopyToAsync(copy, cancellationToken);
                copy.Position = 0;
                return copy;
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        var root = Path.GetFullPath(_localUploadDirectory) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(_localUploadDirectory, fileKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) return null;
        return new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
    }

    public string GetPublicUrl(string fileKey)
    {
        string normalizedKey = fileKey.Replace('\\', '/');
        if (normalizedKey.StartsWith("platform/hospital-onboarding/", StringComparison.Ordinal))
        {
            return $"/api/v1/superadmin/hospitals/file/{normalizedKey}";
        }

        return $"/api/v1/storage/file/{normalizedKey}";
    }

    private static string SanitizeFileName(string fileName)
    {
        string nameOnly = Path.GetFileName(fileName);
        return Regex.Replace(nameOnly, @"[^a-zA-Z0-9_\.-]", "_");
    }
}
