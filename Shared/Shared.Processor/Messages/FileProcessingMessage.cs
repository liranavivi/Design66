namespace Shared.Processor.Messages;

/// <summary>
/// Message contract for file processing via Kafka
/// Used across all file processors for consistent messaging
/// </summary>
public class FileProcessingMessage
{
    /// <summary>
    /// Full path to the file to be processed
    /// </summary>
    public string FilePath { get; set; } = string.Empty;
    
    /// <summary>
    /// Execution ID for tracking
    /// </summary>
    public Guid ExecutionId { get; set; }
    
    /// <summary>
    /// Correlation ID for logging and tracing
    /// </summary>
    public Guid CorrelationId { get; set; }
    
    /// <summary>
    /// Processor ID that discovered the file
    /// </summary>
    public Guid ProcessorId { get; set; }
    
    /// <summary>
    /// Orchestrated flow entity ID
    /// </summary>
    public Guid OrchestratedFlowEntityId { get; set; }
    
    /// <summary>
    /// Step ID in the orchestrated flow
    /// </summary>
    public Guid StepId { get; set; }

    /// <summary>
    /// Publish ID for tracking activity publishing and cache operations
    /// </summary>
    public Guid PublishId { get; set; }

    /// <summary>
    /// When the file was discovered
    /// </summary>
    public DateTime DiscoveredAt { get; set; }

    /// <summary>
    /// Configuration data needed for processing (serialized JSON)
    /// </summary>
    public string ConfigurationData { get; set; } = string.Empty;
}
