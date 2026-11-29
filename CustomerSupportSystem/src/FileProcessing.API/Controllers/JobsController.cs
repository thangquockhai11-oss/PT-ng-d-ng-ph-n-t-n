using System.ComponentModel.DataAnnotations;
using FileProcessing.API.Services;
using FileProcessing.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace FileProcessing.API.Controllers;

[ApiController]
[Route("jobs")]
public sealed class JobsController(JobService jobs) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create([FromBody] CreateJobRequest request, CancellationToken cancellationToken)
    {
        if (request.FileId == Guid.Empty)
            return BadRequest(new ProblemDetails { Title = "A valid FileId is required." });
        if (!JobService.TryParseProcessingType(request.ProcessingType, out _))
            return BadRequest(new ProblemDetails { Title = "ProcessingType must be Copy, Compress, or Thumbnail." });

        JobResponse? job;
        try
        {
            job = await jobs.CreateAsync(request, cancellationToken);
        }
        catch (QueuePublishException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "The job could not be queued. It was marked Failed." });
        }
        if (job is null)
            return NotFound(new ProblemDetails { Title = "File not found or deleted." });
        return CreatedAtAction(nameof(Get), new { id = job.Id }, job);
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([Range(1, int.MaxValue)] int page = 1,
        [Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await jobs.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var job = await jobs.GetAsync(id, cancellationToken);
        return job is null ? NotFound(new ProblemDetails { Title = "Processing job not found." }) : Ok(job);
    }
}
