using Microsoft.Extensions.Configuration;

namespace FileProcessing.Infrastructure.Storage;

public sealed class LocalFileStorageService : ILocalFileStorage
{
    private readonly string _rootPath;
    private readonly string _uploadsPath;
    private readonly string _resultsPath;

    public LocalFileStorageService(IConfiguration configuration)
    {
        var configuredRoot = configuration["Storage:RootPath"];
        _rootPath = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredRoot) ? "storage" : configuredRoot,
            AppContext.BaseDirectory);
        _uploadsPath = Path.Combine(_rootPath, "uploads");
        _resultsPath = Path.Combine(_rootPath, "results");
        Directory.CreateDirectory(_uploadsPath);
        Directory.CreateDirectory(_resultsPath);
    }

    public async Task<(string RelativePath, string StoredFileName)> SaveUploadAsync(
        Stream content, string originalFileName, CancellationToken cancellationToken)
    {
        var safeName = SanitizeFileName(originalFileName);
        var storedName = $"{Guid.NewGuid():N}_{safeName}";
        var target = Path.Combine(_uploadsPath, storedName);
        try
        {
            await using var destination = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await content.CopyToAsync(destination, cancellationToken);
        }
        catch
        {
            File.Delete(target);
            throw;
        }
        return ($"uploads/{storedName}", storedName);
    }

    public async Task<string> SaveResultAsync(Guid jobId, string fileName,
        Func<string, CancellationToken, Task> writeFile, CancellationToken cancellationToken)
    {
        var safeName = SanitizeFileName(fileName);
        var jobDirectory = Path.Combine(_resultsPath, jobId.ToString("D"));
        Directory.CreateDirectory(jobDirectory);
        var target = Path.Combine(jobDirectory, $"{Guid.NewGuid():N}_{safeName}");
        try
        {
            await writeFile(target, cancellationToken);
        }
        catch
        {
            File.Delete(target);
            throw;
        }
        return Path.GetRelativePath(_rootPath, target).Replace('\\', '/');
    }

    public string GetAbsolutePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
            throw new InvalidDataException("Stored file path is invalid.");

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath,
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootPrefix = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Stored file path is outside the storage directory.");
        return fullPath;
    }

    public bool Exists(string relativePath) => File.Exists(GetAbsolutePath(relativePath));

    public void Delete(string relativePath) => File.Delete(GetAbsolutePath(relativePath));

    private static string SanitizeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName.Trim());
        foreach (var invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');
        name = name.Replace("..", "_").Trim(' ', '.');
        if (string.IsNullOrWhiteSpace(name))
            return "file";
        return name.Length <= 180 ? name : name[..180];
    }
}
