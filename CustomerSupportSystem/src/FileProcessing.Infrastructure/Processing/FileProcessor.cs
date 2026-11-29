using System.IO.Compression;
using FileProcessing.Infrastructure.Storage;
using FileProcessing.Shared.Enums;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace FileProcessing.Infrastructure.Processing;

public sealed class FileProcessor(ILocalFileStorage storage) : IFileProcessor
{
    private static readonly HashSet<string> SupportedImageExtensions =
        new([".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff"],
            StringComparer.OrdinalIgnoreCase);

    public async Task<string> ProcessAsync(Guid jobId, string sourceRelativePath, string originalFileName,
        ProcessingType processingType, CancellationToken cancellationToken)
    {
        var sourcePath = storage.GetAbsolutePath(sourceRelativePath);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("The uploaded source file no longer exists.");

        var baseName = Path.GetFileNameWithoutExtension(originalFileName);
        var extension = Path.GetExtension(originalFileName);
        return processingType switch
        {
            ProcessingType.Copy => await storage.SaveResultAsync(jobId, originalFileName,
                (target, token) => CopyAsync(sourcePath, target, token), cancellationToken),
            ProcessingType.Compress => await storage.SaveResultAsync(jobId, $"{baseName}.zip",
                (target, token) => CompressAsync(sourcePath, target, Path.GetFileName(originalFileName), token), cancellationToken),
            ProcessingType.Thumbnail => await CreateThumbnailAsync(jobId, sourcePath, originalFileName,
                extension, cancellationToken),
            _ => throw new InvalidOperationException("The requested processing type is not supported.")
        };
    }

    private static async Task CopyAsync(string source, string target, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await input.CopyToAsync(output, cancellationToken);
    }

    private static Task CompressAsync(string source, string target, string entryName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var archive = ZipFile.Open(target, ZipArchiveMode.Create);
        archive.CreateEntryFromFile(source, entryName, CompressionLevel.Optimal);
        return Task.CompletedTask;
    }

    private async Task<string> CreateThumbnailAsync(Guid jobId, string sourcePath, string originalFileName,
        string extension, CancellationToken cancellationToken)
    {
        if (!SupportedImageExtensions.Contains(extension))
            throw new InvalidOperationException("Unsupported file type for thumbnail. Upload a supported image file.");

        try
        {
            using var image = await Image.LoadAsync(sourcePath, cancellationToken);
            image.Mutate(operation => operation.Resize(new ResizeOptions
            {
                Size = new Size(300, 300),
                Mode = ResizeMode.Max
            }));
            var outputName = $"{Path.GetFileNameWithoutExtension(originalFileName)}_thumbnail.jpg";
            return await storage.SaveResultAsync(jobId, outputName,
                (target, token) => image.SaveAsJpegAsync(target, cancellationToken: token), cancellationToken);
        }
        catch (UnknownImageFormatException exception)
        {
            throw new InvalidOperationException("Unsupported file type for thumbnail. The uploaded file is not a valid image.", exception);
        }
    }
}
