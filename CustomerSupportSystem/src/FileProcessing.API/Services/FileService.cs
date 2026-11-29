using FileProcessing.Infrastructure.Data;
using FileProcessing.Infrastructure.Storage;
using FileProcessing.Shared.DTOs;
using FileProcessing.Shared.Models;

namespace FileProcessing.API.Services;

public sealed class FileService(ApplicationDbContext db, ILocalFileStorage storage)
{
    public async Task<FileResponse> UploadAsync(IFormFile upload, CancellationToken cancellationToken)
    {
        var originalFileName = Path.GetFileName(upload.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(originalFileName))
            originalFileName = "file";
        if (originalFileName.Length > 255)
            originalFileName = originalFileName[..255];

        await using var stream = upload.OpenReadStream();
        var (relativePath, storedName) = await storage.SaveUploadAsync(stream, originalFileName, cancellationToken);
        var file = new FileRecord
        {
            Id = Guid.NewGuid(),
            OriginalFileName = originalFileName,
            StoredFileName = storedName,
            FilePath = relativePath,
            ContentType = string.IsNullOrWhiteSpace(upload.ContentType)
                ? "application/octet-stream"
                : upload.ContentType[..Math.Min(upload.ContentType.Length, 255)],
            FileSize = upload.Length,
            UploadedAt = DateTime.UtcNow
        };

        db.Files.Add(file);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            storage.Delete(file.FilePath);
            throw;
        }
        return new FileResponse(file.Id, file.OriginalFileName, file.ContentType, file.FileSize, file.UploadedAt);
    }
}
