using FileProcessing.Shared.Enums;

namespace FileProcessing.Shared.DTOs;

public sealed record JobResponse(
    Guid Id,
    Guid FileId,
    ProcessingType ProcessingType,
    JobStatus Status,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    string? ResultFilePath,
    string? ErrorMessage);
