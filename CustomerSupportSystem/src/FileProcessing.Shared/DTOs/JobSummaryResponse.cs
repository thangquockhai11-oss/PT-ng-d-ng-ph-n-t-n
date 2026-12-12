namespace FileProcessing.Shared.DTOs;

public sealed record JobSummaryResponse(
    int Total,
    int Pending,
    int Processing,
    int Completed,
    int Failed);
