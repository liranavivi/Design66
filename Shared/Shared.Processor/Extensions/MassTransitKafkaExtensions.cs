using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shared.Processor.Interfaces;
using Shared.Processor.Messages;
using Shared.Processor.Models;
using Shared.Processor.Services;

namespace Shared.Processor.Extensions;

/// <summary>
/// MassTransit extensions for Kafka file processing
/// Used only by processors that need file processing capabilities
/// </summary>
public static class MassTransitKafkaExtensions
{
    /// <summary>
    /// Adds Kafka-based file processing with MassTransit configuration
    /// This configures a separate Kafka bus for file processing
    /// </summary>
    /// <typeparam name="TConsumer">File processing consumer type</typeparam>
    /// <param name="services">Service collection</param>
    /// <param name="configuration">Configuration</param>
    /// <returns>Service collection for chaining</returns>
    public static IServiceCollection AddKafkaFileProcessing<TConsumer>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TConsumer : class, IConsumer<FileProcessingMessage>
    {
        services.Configure<KafkaConfiguration>(configuration.GetSection("Kafka"));
        services.Configure<ProcessorActivityDataCacheConfiguration>(configuration.GetSection("ProcessorActivityDataCache"));

        // Add MassTransit with Kafka Rider for file processing
        services.AddMassTransit<IKafkaFileProcessingBus>(x =>
        {
            // Add the file processing consumer
            x.AddConsumer<TConsumer>();

            // Configure Kafka using Rider
            x.AddRider(rider =>
            {
                rider.AddConsumer<TConsumer>();

                rider.UsingKafka((context, k) =>
                {
                    var kafkaConfig = context.GetRequiredService<IOptions<KafkaConfiguration>>().Value;

                    // Add producer for the topic using configured topic name
                    rider.AddProducer<FileProcessingMessage>(kafkaConfig.TopicName);

                    k.Host(kafkaConfig.BootstrapServers);

                    // Configure the topic and consumer group for file processing
                    k.TopicEndpoint<FileProcessingMessage>(kafkaConfig.TopicName, kafkaConfig.ConsumerGroupName, e =>
                    {
                        e.AutoOffsetReset = kafkaConfig.AutoOffsetReset.ToLowerInvariant() switch
                        {
                            "earliest" => Confluent.Kafka.AutoOffsetReset.Earliest,
                            "latest" => Confluent.Kafka.AutoOffsetReset.Latest,
                            _ => Confluent.Kafka.AutoOffsetReset.Earliest
                        };

                        // Set concurrency limit
                        e.ConcurrentMessageLimit = kafkaConfig.ConsumerConcurrency;

                        // Configure the consumer
                        e.ConfigureConsumer<TConsumer>(context);
                    });
                });
            });

            // Use in-memory for the main bus (since we only need Kafka for file processing)
            x.UsingInMemory((context, cfg) =>
            {
                cfg.ConfigureEndpoints(context);
            });
        });

        // Register shared services
        services.AddScoped<IFileProcessingProducer, FileProcessingProducer>();
        services.AddScoped<IFileRegistrationService, FileRegistrationService>();

        return services;
    }
}
