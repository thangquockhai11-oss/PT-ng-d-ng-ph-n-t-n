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
    private const string AttemptHeader = "x-processing-attempt";
    private const string LastErrorHeader = "x-last-error";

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
        var retryQueue = settings["RetryQueueName"] ?? $"{queue}.retry";
        var deadLetterQueue = settings["DeadLetterQueueName"] ?? $"{queue}.dead-letter";
        var maxAttempts = ReadBoundedInt(settings["MaxAttempts"], fallback: 3, min: 1, max: 10);
        var retryDelayMilliseconds = ReadBoundedInt(settings["RetryDelayMilliseconds"],
            fallback: 5000, min: 1000, max: 60000);
        var prefetchCount = (ushort)ReadBoundedInt(settings["PrefetchCount"], fallback: 1, min: 1, max: 100);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                var channelOptions = new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true);
                await using var channel = await connection.CreateChannelAsync(channelOptions, stoppingToken);

                await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
                    arguments: null, cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(deadLetterQueue, durable: true, exclusive: false, autoDelete: false,
                    arguments: null, cancellationToken: stoppingToken);
                var retryArguments = new Dictionary<string, object?>
                {
                    ["x-message-ttl"] = retryDelayMilliseconds,
                    ["x-dead-letter-exchange"] = string.Empty,
                    ["x-dead-letter-routing-key"] = queue
                };
                await channel.QueueDeclareAsync(retryQueue, durable: true, exclusive: false, autoDelete: false,
                    arguments: retryArguments, cancellationToken: stoppingToken);
                await channel.BasicQosAsync(0, prefetchCount, global: false, cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        ProcessingJobMessage? message;
                        try
                        {
                            message = JsonSerializer.Deserialize<ProcessingJobMessage>(delivery.Body.Span);
                        }
                        catch (JsonException exception)
                        {
                            await MoveToDeadLetterAsync(channel, deadLetterQueue, delivery,
                                $"Invalid JSON message: {exception.Message}", stoppingToken);
                            return;
                        }

                        if (message is null || message.JobId == Guid.Empty)
                        {
                            await MoveToDeadLetterAsync(channel, deadLetterQueue, delivery,
                                "The message does not contain a valid JobId.", stoppingToken);
                            return;
                        }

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
                        try
                        {
                            await RetryOrDeadLetterAsync(channel, retryQueue, deadLetterQueue, delivery,
                                maxAttempts, exception, stoppingToken);
                        }
                        catch (Exception publishException)
                        {
                            logger.LogError(publishException,
                                "Could not publish a retry/dead-letter copy; requeueing the original delivery.");
                            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true,
                                cancellationToken: CancellationToken.None);
                        }
                    }
                };

                await channel.BasicConsumeAsync(queue, autoAck: false, consumer, cancellationToken: stoppingToken);
                logger.LogInformation(
                    "Worker connected to queue {QueueName}. Retry queue: {RetryQueue}; dead-letter queue: {DeadLetterQueue}; max attempts: {MaxAttempts}.",
                    queue, retryQueue, deadLetterQueue, maxAttempts);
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
        if (job.File.IsDeleted)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = "The source file has been deleted.";
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Job {JobId} was rejected because its source file was deleted.", job.Id);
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

    private async Task RetryOrDeadLetterAsync(IChannel channel, string retryQueue, string deadLetterQueue,
        BasicDeliverEventArgs delivery, int maxAttempts, Exception exception, CancellationToken cancellationToken)
    {
        var attempt = ReadAttempt(delivery.BasicProperties.Headers);
        var shouldRetry = attempt < maxAttempts;
        var destination = shouldRetry ? retryQueue : deadLetterQueue;
        var error = exception.GetBaseException().Message;
        await PublishDispositionAsync(channel, destination, delivery, shouldRetry ? attempt + 1 : attempt,
            error, cancellationToken);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: cancellationToken);

        if (shouldRetry)
            logger.LogWarning(exception, "Job message failed on attempt {Attempt}/{MaxAttempts}; scheduled for retry.",
                attempt, maxAttempts);
        else
            logger.LogError(exception, "Job message exhausted {MaxAttempts} attempts and was moved to {DeadLetterQueue}.",
                maxAttempts, deadLetterQueue);
    }

    private async Task MoveToDeadLetterAsync(IChannel channel, string deadLetterQueue,
        BasicDeliverEventArgs delivery, string reason, CancellationToken cancellationToken)
    {
        var attempt = ReadAttempt(delivery.BasicProperties.Headers);
        await PublishDispositionAsync(channel, deadLetterQueue, delivery, attempt, reason, cancellationToken);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: cancellationToken);
        logger.LogError("An invalid message was moved to {DeadLetterQueue}: {Reason}", deadLetterQueue, reason);
    }

    private static async Task PublishDispositionAsync(IChannel channel, string destination,
        BasicDeliverEventArgs delivery, int attempt, string error, CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = delivery.BasicProperties.ContentType ?? "application/json",
            MessageId = delivery.BasicProperties.MessageId,
            Headers = new Dictionary<string, object?>
            {
                [AttemptHeader] = attempt,
                [LastErrorHeader] = error.Length <= 1000 ? error : error[..1000]
            }
        };
        await channel.BasicPublishAsync(string.Empty, destination, mandatory: true, basicProperties: properties,
            body: delivery.Body, cancellationToken: cancellationToken);
    }

    private static int ReadAttempt(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(AttemptHeader, out var value))
            return 1;

        return value switch
        {
            byte number => Math.Max(1, (int)number),
            short number => Math.Max(1, (int)number),
            int number => Math.Max(1, number),
            long number when number is >= 1 and <= int.MaxValue => (int)number,
            byte[] bytes when int.TryParse(System.Text.Encoding.UTF8.GetString(bytes), out var number) => Math.Max(1, number),
            _ => 1
        };
    }

    private static int ReadBoundedInt(string? value, int fallback, int min, int max) =>
        int.TryParse(value, out var parsed) ? Math.Clamp(parsed, min, max) : fallback;
}
