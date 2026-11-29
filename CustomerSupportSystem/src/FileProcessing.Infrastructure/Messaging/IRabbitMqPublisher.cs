using FileProcessing.Shared.DTOs;

namespace FileProcessing.Infrastructure.Messaging;

public interface IRabbitMqPublisher
{
    Task PublishAsync(ProcessingJobMessage message, CancellationToken cancellationToken);
}
