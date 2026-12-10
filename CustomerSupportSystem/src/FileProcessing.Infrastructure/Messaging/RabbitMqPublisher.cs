using System.Text;
using System.Text.Json;
using FileProcessing.Shared.DTOs;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace FileProcessing.Infrastructure.Messaging;

public sealed class RabbitMqPublisher(IConfiguration configuration) : IRabbitMqPublisher
{
    public async Task PublishAsync(ProcessingJobMessage message, CancellationToken cancellationToken)
    {
        var settings = configuration.GetSection("RabbitMQ");
        var factory = new ConnectionFactory
        {
            HostName = settings["HostName"] ?? "localhost",
            Port = int.TryParse(settings["Port"], out var port) ? port : 5672,
            UserName = settings["UserName"] ?? "guest",
            Password = settings["Password"] ?? "guest"
        };
        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);
        var queue = settings["QueueName"] ?? "file-processing";
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
            arguments: null, cancellationToken: cancellationToken);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(string.Empty, queue, mandatory: true, basicProperties: properties,
            body: body, cancellationToken: cancellationToken);
    }
}
