using FileProcessing.Infrastructure.Data;
using FileProcessing.Infrastructure.Messaging;
using FileProcessing.Shared.DTOs;
using FileProcessing.Shared.Enums;
using FileProcessing.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace FileProcessing.API.Services;

public sealed class JobService(ApplicationDbContext db, IRabbitMqPublisher publisher)
{
    public async Task<JobResponse?> CreateAsync(CreateJobRequest request, CancellationToken cancellationToken)
    {
        if (request.FileId == Guid.Empty || !TryParseProcessingType(request.ProcessingType, out var processingType))
            throw new ArgumentException("A valid file ID and processing type are required.");

        var file = await db.Files.SingleOrDefaultAsync(
            x => x.Id == request.FileId && !x.IsDeleted, cancellationToken);
        if (file is null)
            return null;

        var job = new ProcessingJob
        {
            Id = Guid.NewGuid(),
            FileId = file.Id,
            File = file,
            ProcessingType = processingType,
            Status = JobStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        db.ProcessingJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await publisher.PublishAsync(new ProcessingJobMessage(job.Id), cancellationToken);
        }
        catch (Exception exception)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = "Unable to publish the job to RabbitMQ. Check the RabbitMQ service and retry.";
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(CancellationToken.None);
            throw new QueuePublishException(exception);
        }

        return ToResponse(job);
    }

    public async Task<JobResponse?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await db.ProcessingJobs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        return job is null ? null : ToResponse(job);
    }

    public async Task<IReadOnlyList<JobResponse>> ListAsync(int page, int pageSize, JobStatus? status,
        CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var query = db.ProcessingJobs.AsNoTracking();
        if (status.HasValue)
            query = query.Where(x => x.Status == status.Value);

        var jobs = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return jobs.Select(ToResponse).ToArray();
    }

    public static JobResponse ToResponse(ProcessingJob job) => new(
        job.Id, job.FileId, job.ProcessingType, job.Status, job.CreatedAt, job.StartedAt,
        job.CompletedAt, job.ResultFilePath, job.ErrorMessage);

    public static bool TryParseProcessingType(string value, out ProcessingType processingType)
    {
        processingType = default;
        if (!Enum.TryParse(value, ignoreCase: false, out processingType))
            return false;
        return Enum.IsDefined(processingType) &&
            string.Equals(value, processingType.ToString(), StringComparison.Ordinal);
    }
}
