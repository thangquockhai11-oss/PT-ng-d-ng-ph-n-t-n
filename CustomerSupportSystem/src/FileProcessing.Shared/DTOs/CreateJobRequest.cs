using System.ComponentModel.DataAnnotations;

namespace FileProcessing.Shared.DTOs;

public sealed class CreateJobRequest
{
    [Required]
    public Guid FileId { get; init; }

    [Required]
    [RegularExpression("^(Copy|Compress|Thumbnail)$")]
    public string ProcessingType { get; init; } = string.Empty;
}
