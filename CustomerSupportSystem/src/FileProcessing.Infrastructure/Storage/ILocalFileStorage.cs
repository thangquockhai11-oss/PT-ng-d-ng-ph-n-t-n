namespace FileProcessing.Infrastructure.Storage;

public interface ILocalFileStorage
{
    Task<(string RelativePath, string StoredFileName)> SaveUploadAsync(
        Stream content, string originalFileName, CancellationToken cancellationToken);
    Task<string> SaveResultAsync(Guid jobId, string fileName, Func<string, CancellationToken, Task> writeFile,
        CancellationToken cancellationToken);
    string GetAbsolutePath(string relativePath);
    bool Exists(string relativePath);
    void Delete(string relativePath);
}
