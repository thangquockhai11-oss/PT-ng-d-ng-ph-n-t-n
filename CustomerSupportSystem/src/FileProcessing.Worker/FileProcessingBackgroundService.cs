using System.Text.Json;
using FileProcessing.Infrastructure.Data;
using FileProcessing.Infrastructure.Processing;
using FileProcessing.Shared.DTOs;
using FileProcessing.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FileProcessing.Worker;

public sealed class FileProcessingBackgroundService(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<FileProcessingBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = configuration.GetSection("RabbitMQ");
        var factory = new ConnectionFactory
        {
            HostName = settings["HostName"] ?? "localhost",
            Port = int.TryParse(settings["Port"], out var port) ? port : 5672,
            UserName = settings["UserName"] ?? "guest",
            Password = settings["Password"] ?? "guest",
            AutomaticRecoveryEnabled = true
        };
        var queue = settings["QueueName"] ?? "file-processing";

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
                    arguments: null, cancellationToken: stoppingToken);
                await channel.BasicQosAsync(0, 1, global: false, cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    ProcessingJobMessage? message;
                    try
                    {
                        message = JsonSerializer.Deserialize<ProcessingJobMessage>(delivery.Body.Span);
                    }
                    catch (JsonException exception)
                    {
                        logger.LogError(exception, "Discarding an invalid processing queue message.");
                        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false,
                            cancellationToken: stoppingToken);
                        return;
                    }

                    if (message is null || message.JobId == Guid.Empty || message.FileId == Guid.Empty)
                    {
                        logger.LogError("Discarding a processing queue message with missing identifiers.");
                        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false,
                            cancellationToken: stoppingToken);
                        return;
                    }

                    try
                    {
                        await ProcessMessageAsync(message, stoppingToken);
                        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false,
                            cancellationToken: stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true,
                            cancellationToken: CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        logger.LogError(exception, "Could not safely complete job {JobId}; requeueing it.", message.JobId);
                        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true,
                            cancellationToken: stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(queue, autoAck: false, consumer, cancellationToken: stoppingToken);
                logger.LogInformation("Worker connected to RabbitMQ queue {QueueName}.", queue);
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning("RabbitMQ is unavailable: {Reason}. Retrying in five seconds.",
                    exception.GetBaseException().Message);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ProcessMessageAsync(ProcessingJobMessage message, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var processor = scope.ServiceProvider.GetRequiredService<IFileProcessor>();
        var job = await db.ProcessingJobs.Include(x => x.File)
            .SingleOrDefaultAsync(x => x.Id == message.JobId, cancellationToken);

        if (job is null)
        {
            logger.LogWarning("Queue message refers to missing job {JobId}; acknowledging it.", message.JobId);
            return;
        }
        if (job.Status is JobStatus.Completed or JobStatus.Failed)
        {
            logger.LogInformation("Job {JobId} is already terminal ({Status}); skipping duplicate.", job.Id, job.Status);
            return;
        }
        if (job.FileId != message.FileId || job.ProcessingType != message.ProcessingType || job.File.IsDeleted)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = "Queue message does not match the stored job or its source file is deleted.";
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Job {JobId} was rejected because its queue message does not match stored data.", job.Id);
            return;
        }

        job.Status = JobStatus.Processing;
        job.StartedAt = DateTime.UtcNow;
        job.ErrorMessage = null;
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var resultPath = await processor.ProcessAsync(job.Id, job.File.FilePath, job.File.OriginalFileName,
                job.ProcessingType, cancellationToken);
            job.ResultFilePath = resultPath;
            job.Status = JobStatus.Completed;
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Job {JobId} completed; result stored at {ResultFilePath}.", job.Id, resultPath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = exception.Message.Length <= 2000 ? exception.Message : exception.Message[..2000];
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning(exception, "Job {JobId} failed.", job.Id);
        }
    }
}
