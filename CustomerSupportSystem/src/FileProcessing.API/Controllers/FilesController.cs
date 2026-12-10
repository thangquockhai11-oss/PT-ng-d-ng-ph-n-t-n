using FileProcessing.API.Services;
using FileProcessing.Infrastructure.Data;
using FileProcessing.Infrastructure.Storage;
using FileProcessing.Shared.Enums;
using FileProcessing.Shared.Models;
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
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "A non-empty file is required." });
        if (file.Length > MaxUploadBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                new ProblemDetails { Title = "The maximum upload size is 50 MiB." });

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

    [HttpGet("{id:guid}/result")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadResult(Guid id, [FromQuery] Guid? jobId,
        CancellationToken cancellationToken)
    {
        var file = await db.Files.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, cancellationToken);
        if (file is null)
            return NotFound(new ProblemDetails { Title = "File not found." });

        var jobsForFile = db.ProcessingJobs.AsNoTracking().Where(x => x.FileId == id);
        ProcessingJob? job;
        if (jobId.HasValue)
        {
            job = await jobsForFile.SingleOrDefaultAsync(x => x.Id == jobId.Value, cancellationToken);
            if (job is null)
                return NotFound(new ProblemDetails { Title = "Processing job not found for this file." });
        }
        else
        {
            job = await jobsForFile.Where(x => x.Status == JobStatus.Completed)
                .OrderByDescending(x => x.CompletedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (job is null)
            {
                var hasJobs = await jobsForFile.AnyAsync(cancellationToken);
                return hasJobs
                    ? Conflict(new ProblemDetails { Title = "The processing result is not ready." })
                    : NotFound(new ProblemDetails { Title = "No processing job exists for this file." });
            }
        }

        if (job.Status != JobStatus.Completed)
            return Conflict(new ProblemDetails { Title = "The processing result is not ready." });
        if (string.IsNullOrWhiteSpace(job.ResultFilePath))
            return NotFound(new ProblemDetails { Title = "The result file is unavailable." });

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

        var downloadName = $"{Path.GetFileNameWithoutExtension(file.OriginalFileName)}.zip";
        return PhysicalFile(path, "application/zip", downloadName);
    }
}
