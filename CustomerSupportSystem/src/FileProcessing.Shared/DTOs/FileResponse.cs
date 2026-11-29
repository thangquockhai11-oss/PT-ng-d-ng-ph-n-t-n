namespace FileProcessing.Shared.DTOs;

public sealed record FileResponse(
    Guid Id,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    DateTime UploadedAt);
