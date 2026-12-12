using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.DTOs;

namespace HMS.Application.Common.Interfaces;

public interface IStorageService
{
    Task<FileUploadResultDto> UploadAsync(Stream fileStream, string originalFileName, string contentType, string folder = "general", CancellationToken cancellationToken = default);
    Task<FileUploadResultDto> UploadBytesAsync(byte[] fileBytes, string originalFileName, string contentType, string folder = "general", CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string fileKey, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(string fileKey, CancellationToken cancellationToken = default);
    string GetPublicUrl(string fileKey);
}
