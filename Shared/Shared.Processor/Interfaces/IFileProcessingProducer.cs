using Shared.Processor.Messages;

namespace Shared.Processor.Interfaces;

/// <summary>
/// Interface for producing file processing messages to Kafka
/// </summary>
public interface IFileProcessingProducer
{
    /// <summary>
    /// Publishes a file for processing via Kafka
    /// </summary>
    /// <param name="message">File processing message</param>
    /// <returns>Task representing the operation</returns>
    Task PublishFileForProcessingAsync(FileProcessingMessage message);
}
