using FileProcessing.Shared.Enums;

namespace FileProcessing.Infrastructure.Processing;

public interface IFileProcessor
{
    Task<string> ProcessAsync(Guid jobId, string sourceRelativePath, string originalFileName,
        ProcessingType processingType, CancellationToken cancellationToken);
}
