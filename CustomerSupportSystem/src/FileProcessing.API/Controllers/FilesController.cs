using FileProcessing.API.Services;
using FileProcessing.Infrastructure.Data;
using FileProcessing.Infrastructure.Storage;
using FileProcessing.Shared.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FileProcessing.API.Controllers;

[ApiController]
[Route("files")]
public sealed class FilesController(FileService files, ApplicationDbContext db, ILocalFileStorage storage) : ControllerBase
{
    private const long MaxUploadBytes = 50 * 1024 * 1024;

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes + 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "A non-empty file is required." });
        if (file.Length > MaxUploadBytes)
            return BadRequest(new ProblemDetails { Title = "The maximum upload size is 50 MiB." });

        var response = await files.UploadAsync(file, cancellationToken);
        return CreatedAtAction(nameof(GetFile), new { id = response.Id }, response);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFile(Guid id, CancellationToken cancellationToken)
    {
        var file = await db.Files.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted, cancellationToken);
        return file is null
            ? NotFound(new ProblemDetails { Title = "File not found." })
            : Ok(new FileProcessing.Shared.DTOs.FileResponse(
                file.Id, file.OriginalFileName, file.ContentType, file.FileSize, file.UploadedAt));
    }

    // The id in this endpoint is a ProcessingJob ID, as specified by the assignment.
    [HttpGet("{id:guid}/result")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadResult(Guid id, CancellationToken cancellationToken)
    {
        var job = await db.ProcessingJobs.AsNoTracking()
            .Include(x => x.File)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (job is null)
            return NotFound(new ProblemDetails { Title = "Processing job not found." });
        if (job.Status != JobStatus.Completed || string.IsNullOrWhiteSpace(job.ResultFilePath))
            return Conflict(new ProblemDetails { Title = "The processing result is not ready." });

        string path;
        try
        {
            path = storage.GetAbsolutePath(job.ResultFilePath);
        }
        catch (InvalidDataException)
        {
            return NotFound(new ProblemDetails { Title = "The result file is unavailable." });
        }
        if (!System.IO.File.Exists(path))
            return NotFound(new ProblemDetails { Title = "The result file is unavailable." });

        var downloadName = job.ProcessingType switch
        {
            ProcessingType.Compress => $"{Path.GetFileNameWithoutExtension(job.File.OriginalFileName)}.zip",
            ProcessingType.Thumbnail => $"{Path.GetFileNameWithoutExtension(job.File.OriginalFileName)}_thumbnail.jpg",
            _ => Path.GetFileName(job.File.OriginalFileName)
        };
        var contentType = job.ProcessingType switch
        {
            ProcessingType.Compress => "application/zip",
            ProcessingType.Thumbnail => "image/jpeg",
            _ => job.File.ContentType
        };
        return PhysicalFile(path, contentType, downloadName);
    }
}
