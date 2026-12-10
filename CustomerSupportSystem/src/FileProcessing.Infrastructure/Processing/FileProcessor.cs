using System.IO.Compression;
using FileProcessing.Infrastructure.Storage;
using FileProcessing.Shared.Enums;

namespace FileProcessing.Infrastructure.Processing;

public sealed class FileProcessor(ILocalFileStorage storage) : IFileProcessor
{
    public async Task<string> ProcessAsync(Guid jobId, string sourceRelativePath, string originalFileName,
        ProcessingType processingType, CancellationToken cancellationToken)
    {
        if (processingType != ProcessingType.Compress)
            throw new InvalidOperationException("The requested processing type is not supported.");

        var sourcePath = storage.GetAbsolutePath(sourceRelativePath);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("The uploaded source file no longer exists.");

        var outputName = $"{Path.GetFileNameWithoutExtension(originalFileName)}.zip";
        return await storage.SaveResultAsync(jobId, outputName,
            (target, token) => CompressAsync(sourcePath, target, Path.GetFileName(originalFileName), token),
            cancellationToken);
    }

    private static async Task CompressAsync(string source, string target, string entryName,
        CancellationToken cancellationToken)
    {
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            await using var entryStream = entry.Open();
            await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await input.CopyToAsync(entryStream, cancellationToken);
        }
    }
}
