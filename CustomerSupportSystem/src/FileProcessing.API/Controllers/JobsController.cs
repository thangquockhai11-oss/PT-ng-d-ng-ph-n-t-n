using System.ComponentModel.DataAnnotations;
using FileProcessing.API.Services;
using FileProcessing.Shared.DTOs;
using FileProcessing.Shared.Enums;
using Microsoft.AspNetCore.Mvc;

namespace FileProcessing.API.Controllers;

[ApiController]
[Route("jobs")]
public sealed class JobsController(JobService jobs) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create([FromBody] CreateJobRequest request, CancellationToken cancellationToken)
    {
        if (request.FileId == Guid.Empty)
            return BadRequest(new ProblemDetails { Title = "A valid FileId is required." });
        if (!JobService.TryParseProcessingType(request.ProcessingType, out _))
            return BadRequest(new ProblemDetails { Title = "ProcessingType must be Compress." });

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
        return AcceptedAtAction(nameof(Get), new { id = job.Id }, job);
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] string? status,
        [Range(1, int.MaxValue)] int page = 1,
        [Range(1, 100)] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        JobStatus? parsedStatus = null;
        if (status is not null)
        {
            if (!Enum.TryParse(status, ignoreCase: false, out JobStatus value) ||
                !Enum.IsDefined(value) || !string.Equals(status, value.ToString(), StringComparison.Ordinal))
                return BadRequest(new ProblemDetails { Title = "Status must be Pending, Processing, Completed, or Failed." });
            parsedStatus = value;
        }

        return Ok(await jobs.ListAsync(page, pageSize, parsedStatus, cancellationToken));
    }

    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken) =>
        Ok(await jobs.GetSummaryAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var job = await jobs.GetAsync(id, cancellationToken);
        return job is null ? NotFound(new ProblemDetails { Title = "Processing job not found." }) : Ok(job);
    }
}
