using FileProcessing.Shared.Enums;

namespace FileProcessing.Shared.DTOs;

public sealed record ProcessingJobMessage(
    Guid JobId,
    Guid FileId,
    ProcessingType ProcessingType,
    string SourceFilePath,
    string OriginalFileName);
