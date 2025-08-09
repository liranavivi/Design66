using MassTransit;
using Microsoft.Extensions.Logging;
using Shared.Correlation;
using Shared.Processor.Interfaces;
using Shared.Processor.Messages;

namespace Shared.Processor.Services;

/// <summary>
/// Kafka producer for file processing messages
/// </summary>
public class FileProcessingProducer : IFileProcessingProducer
{
    private readonly ITopicProducer<FileProcessingMessage> _topicProducer;
    private readonly ILogger<FileProcessingProducer> _logger;

    public FileProcessingProducer(
        ITopicProducer<FileProcessingMessage> topicProducer,
        ILogger<FileProcessingProducer> logger)
    {
        _topicProducer = topicProducer;
        _logger = logger;
    }

    public async Task PublishFileForProcessingAsync(FileProcessingMessage message)
    {
        try
        {
            await _topicProducer.Produce(message);
            _logger.LogDebugWithCorrelation(
                "Published file processing message to Kafka topic for: {FilePath}",
                message.FilePath);
        }
        catch (Exception ex)
        {
            _logger.LogErrorWithCorrelation(ex,
                "Failed to publish file processing message to Kafka topic for: {FilePath}", message.FilePath);
            throw;
        }
    }
}
