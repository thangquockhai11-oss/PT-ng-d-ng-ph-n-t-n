using System.ComponentModel.DataAnnotations;

namespace FileProcessing.Shared.DTOs;

public sealed class CreateJobRequest
{
    [Required]
    public Guid FileId { get; init; }

    [Required]
    [RegularExpression("^Compress$")]
    public string ProcessingType { get; init; } = string.Empty;
}
