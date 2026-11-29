namespace FileProcessing.API.Services;

public sealed class QueuePublishException(Exception innerException) : Exception(
    "The job was saved but could not be sent to the processing queue.", innerException);
