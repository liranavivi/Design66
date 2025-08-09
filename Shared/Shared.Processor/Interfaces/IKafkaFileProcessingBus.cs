using MassTransit;

namespace Shared.Processor.Interfaces;

/// <summary>
/// Marker interface for Kafka file processing bus
/// </summary>
public interface IKafkaFileProcessingBus : IBus
{
}
