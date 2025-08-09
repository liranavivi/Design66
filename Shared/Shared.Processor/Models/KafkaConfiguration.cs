namespace Shared.Processor.Models;

/// <summary>
/// Kafka configuration for internal file processing across all file processors
/// </summary>
public class KafkaConfiguration
{
    /// <summary>
    /// Kafka bootstrap servers - matches docker-compose setup
    /// </summary>
    public string BootstrapServers { get; set; } = "localhost:9092";
    
    /// <summary>
    /// Whether to enable auto commit for consumers
    /// </summary>
    public bool EnableAutoCommit { get; set; } = false;
    
    /// <summary>
    /// Auto offset reset strategy
    /// </summary>
    public string AutoOffsetReset { get; set; } = "Earliest";
    
    /// <summary>
    /// Consumer session timeout in milliseconds
    /// </summary>
    public int SessionTimeoutMs { get; set; } = 30000;
    
    /// <summary>
    /// Maximum poll interval in milliseconds
    /// </summary>
    public int MaxPollIntervalMs { get; set; } = 300000;
    
    /// <summary>
    /// Number of concurrent consumers
    /// </summary>
    public int ConsumerConcurrency { get; set; } = 5;
    
    /// <summary>
    /// Producer retry attempts
    /// </summary>
    public int ProducerRetries { get; set; } = 3;
    
    /// <summary>
    /// Producer retry backoff in milliseconds
    /// </summary>
    public int ProducerRetryBackoffMs { get; set; } = 100;

    /// <summary>
    /// Kafka topic name for file processing messages
    /// </summary>
    public string TopicName { get; set; } = "file-processing";

    /// <summary>
    /// Consumer group name for file processors
    /// </summary>
    public string ConsumerGroupName { get; set; } = "file-processors";
}
