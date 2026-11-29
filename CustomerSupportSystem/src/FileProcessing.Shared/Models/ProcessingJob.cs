using FileProcessing.Shared.Enums;

namespace FileProcessing.Shared.Models;

public sealed class ProcessingJob
{
    public Guid Id { get; set; }
    public Guid FileId { get; set; }
    public FileRecord File { get; set; } = null!;
    public ProcessingType ProcessingType { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ResultFilePath { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Parameters { get; set; }
}
