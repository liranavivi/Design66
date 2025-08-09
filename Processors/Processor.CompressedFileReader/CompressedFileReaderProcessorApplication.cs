using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Processor.CompressedFileReader.Consumers;
using Processor.CompressedFileReader.Models;
using Processor.CompressedFileReader.Services;
using Shared.Correlation;
using Shared.Models;
using Shared.Processor.Application;
using Shared.Processor.Extensions;
using Shared.Processor.Interfaces;
using Shared.Processor.Models;
using Shared.Processor.Utilities;
using System.Text.Json;

namespace Processor.CompressedFileReader;

/// <summary>
/// CompressedFileReader processor implementation that handles compressed archives (ZIP, RAR, 7-Zip, GZIP, TAR)
/// Follows the BaseProcessorApplication pattern for console applications
/// </summary>
public class CompressedFileReaderProcessorApplication : BaseProcessorApplication
{
    private IFileProcessingProducer? _fileProcessingProducer;
    private IFileRegistrationService? _fileRegistrationService;

    /// <summary>
    /// Override to add console logging for debugging
    /// </summary>
    protected override void ConfigureLogging(ILoggingBuilder logging)
    {
        // Add console logging for debugging - this will work alongside OpenTelemetry
        logging.AddConsole();
        logging.SetMinimumLevel(LogLevel.Debug);

        // Call base implementation
        base.ConfigureLogging(logging);
    }

    /// <summary>
    /// Override to add CompressedFileReader-specific services
    /// </summary>
    protected override void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Call base implementation
        base.ConfigureServices(services, configuration);

        // Add CompressedFileReader-specific services
        services.AddSingleton<ICompressedFileReaderProcessorMetricsService, CompressedFileReaderProcessorMetricsService>();

        // Add Kafka file processing services
        services.AddKafkaFileProcessing<CompressedFileReaderProcessingConsumer>(configuration);
    }

    /// <summary>
    /// Override to initialize compressed file reader-specific metrics services
    /// </summary>
    protected override async Task InitializeCustomMetricsServicesAsync()
    {
        // Initialize compressed file reader metrics service to ensure meters are registered with OpenTelemetry
        var compressedFileReaderMetricsService = ServiceProvider.GetRequiredService<ICompressedFileReaderProcessorMetricsService>();

        // Initialize Kafka services
        _fileProcessingProducer = ServiceProvider.GetRequiredService<IFileProcessingProducer>();
        _fileRegistrationService = ServiceProvider.GetRequiredService<IFileRegistrationService>();

        // Call base implementation
        await base.InitializeCustomMetricsServicesAsync();
    }

    /// <summary>
    /// Concrete implementation of the activity processing logic for compressed file reading
    /// This is where the specific compressed file reading business logic is implemented
    /// </summary>
    protected override async Task<IEnumerable<ProcessedActivityData>> ProcessActivityDataAsync(
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
        Guid publishId,
        List<AssignmentModel> entities,
        string inputData, // IGNORED per requirements
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var logger = ServiceProvider.GetRequiredService<ILogger<CompressedFileReaderProcessorApplication>>();
        var processingStart = DateTime.UtcNow;
        
        logger.LogInformationWithCorrelation(
            "Starting compressed file reading process - ProcessorId: {ProcessorId}, StepId: {StepId}, ExecutionId: {ExecutionId}",
            processorId, stepId, executionId);
        
        try
        {
            // 1. Extract configuration from AddressEntity
            var config = await ExtractConfigurationFromAddressEntityAsync(entities, logger);

            // 2. Validate configuration
            await ValidateConfigurationAsync(config, logger);

            // 3. Process files using Kafka approach
            return await ProcessFilesWithKafkaAsync(
                config, processorId, orchestratedFlowEntityId, stepId,
                executionId, correlationId, logger, cancellationToken);
        }
        catch (Exception ex)
        {
            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogErrorWithCorrelation(ex, 
                "Compressed file reading process failed - ProcessorId: {ProcessorId}, StepId: {StepId}, Duration: {Duration}ms", 
                processorId, stepId, processingDuration.TotalMilliseconds);
            
            throw;
        }
    }

    /// <summary>
    /// Process compressed files using the new Kafka-based approach
    /// </summary>
    private async Task<IEnumerable<ProcessedActivityData>> ProcessFilesWithKafkaAsync(
        CompressedFileReaderConfiguration config,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
        Guid correlationId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        logger.LogInformationWithCorrelation(
            "Using Kafka-based approach for compressed file processing");

        try
        {
            // Load PostProcessFileAsync as Func<> delegate using shared utilities (ONCE per activity)
            var postProcessFunc = FileProcessingHelper.CreatePostProcessingDelegate<CompressedFileReaderConfiguration>(FilePostProcessingUtilities.PostProcessFileAsync);

            // Set the function in the consumer (static method)
            CompressedFileReaderProcessingConsumer.SetPostProcessFunction(postProcessFunc);

            // Serialize configuration for passing to consumer
            var configurationData = JsonSerializer.Serialize(config);

            // Use shared discovery and registration logic
            var registeredFiles = await FileProcessingHelper.DiscoverAndRegisterFilesAsync(
                config.FolderPath,
                config.SearchPattern,
                _fileRegistrationService!,
                _fileProcessingProducer!,
                processorId,
                executionId,
                correlationId,
                orchestratedFlowEntityId,
                stepId,
                configurationData,
                logger,
                config.MaxFilesToProcess);

            logger.LogInformationWithCorrelation(
                "Kafka-based compressed file processing initiated - Registered {RegisteredFiles} files for processing",
                registeredFiles);

            // Return empty result - actual processing happens via Kafka consumer
            return new List<ProcessedActivityData>();
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex,
                "Failed to process compressed files with Kafka-based approach");
            throw;
        }
    }

    
    private Task<CompressedFileReaderConfiguration> ExtractConfigurationFromAddressEntityAsync(
        List<AssignmentModel> entities,
        ILogger logger)
    {
        var addressAssignments = entities.OfType<AddressAssignmentModel>().ToList();

        if (addressAssignments.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly 1 AddressAssignmentModel entity, but received {addressAssignments.Count}");
        }

        var addressAssignment = addressAssignments.First();
        var addressEntity = addressAssignment.Address;

        if (string.IsNullOrEmpty(addressEntity.ConnectionString))
        {
            throw new InvalidOperationException("AddressEntity.ConnectionString (folder path) cannot be empty");
        }

        if (string.IsNullOrEmpty(addressEntity.Payload))
        {
            throw new InvalidOperationException("AddressEntity.Payload (configuration JSON) cannot be empty");
        }

        // Parse JSON using consistent JsonElement pattern
        JsonElement root;
        try
        {
            root = JsonSerializer.Deserialize<JsonElement>(addressEntity.Payload ?? "{}");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Invalid JSON in AddressEntity.Payload", ex);
        }

        // Extract configuration using shared utilities
        var config = new CompressedFileReaderConfiguration
        {
            // From ConnectionString
            FolderPath = addressEntity.ConnectionString,

            // From Payload JSON using shared utilities
            SearchPattern = JsonConfigurationExtractor.GetStringValue(root, "searchPattern", "*.{zip,rar,7z,gz,tar}"),
            MaxFilesToProcess = JsonConfigurationExtractor.GetIntValue(root, "maxFilesToProcess", 50),
            ProcessingMode = JsonConfigurationExtractor.GetEnumValue<FileProcessingMode>(root, "processingMode", FileProcessingMode.LeaveUnchanged),
            ProcessedExtension = JsonConfigurationExtractor.GetStringValue(root, "processedExtension", ".processed"),
            BackupFolder = JsonConfigurationExtractor.GetStringValue(root, "backupFolder", ""),

            // File size filters
            MinFileSize = JsonConfigurationExtractor.GetLongValue(root, "minFileSize", 0),
            MaxFileSize = JsonConfigurationExtractor.GetLongValue(root, "maxFileSize", 100 * 1024 * 1024), // 100MB
            MinExtractedSize = JsonConfigurationExtractor.GetLongValue(root, "minExtractedSize", 0),
            MaxExtractedSize = JsonConfigurationExtractor.GetLongValue(root, "maxExtractedSize", 50 * 1024 * 1024), // 50MB

            // Processing options
            EncodeContentToBase64 = JsonConfigurationExtractor.GetBoolValue(root, "encodeContentToBase64", false),

            // Archive analysis
            MinEntriesToList = JsonConfigurationExtractor.GetIntValue(root, "minEntriesToList", 1),
            MaxEntriesToList = JsonConfigurationExtractor.GetIntValue(root, "maxEntriesToList", 100)
        };

        logger.LogInformationWithCorrelation(
            "Extracted CompressedFileReader configuration - FolderPath: {FolderPath}, SearchPattern: {SearchPattern}, MaxFiles: {MaxFiles}",
            config.FolderPath, config.SearchPattern, config.MaxFilesToProcess);

        return Task.FromResult(config);
    }

    private Task ValidateConfigurationAsync(CompressedFileReaderConfiguration config, ILogger logger)
    {
        logger.LogInformationWithCorrelation("Validating CompressedFileReader configuration");

        if (string.IsNullOrWhiteSpace(config.FolderPath))
        {
            throw new InvalidOperationException("FolderPath cannot be empty");
        }

        if (!Directory.Exists(config.FolderPath))
        {
            throw new DirectoryNotFoundException($"Folder does not exist: {config.FolderPath}");
        }

        if (config.MaxFilesToProcess <= 0)
        {
            throw new InvalidOperationException($"MaxFilesToProcess must be greater than 0, but was {config.MaxFilesToProcess}");
        }

        if (config.MaxFileSize <= 0)
        {
            throw new InvalidOperationException($"MaxFileSize must be greater than 0, but was {config.MaxFileSize}");
        }

        if (config.MaxExtractedSize <= 0)
        {
            throw new InvalidOperationException($"MaxExtractedSize must be greater than 0, but was {config.MaxExtractedSize}");
        }

        if (config.MinExtractedSize < 0)
        {
            throw new InvalidOperationException($"MinExtractedSize must be greater than or equal to 0, but was {config.MinExtractedSize}");
        }

        if (config.MinExtractedSize > config.MaxExtractedSize)
        {
            throw new InvalidOperationException($"MinExtractedSize ({config.MinExtractedSize}) cannot be greater than MaxExtractedSize ({config.MaxExtractedSize})");
        }

        if (config.MinEntriesToList <= 0)
        {
            throw new InvalidOperationException($"MinEntriesToList must be greater than 0, but was {config.MinEntriesToList}");
        }

        if (config.MaxEntriesToList <= 0)
        {
            throw new InvalidOperationException($"MaxEntriesToList must be greater than 0, but was {config.MaxEntriesToList}");
        }

        if (config.MinEntriesToList > config.MaxEntriesToList)
        {
            throw new InvalidOperationException($"MinEntriesToList ({config.MinEntriesToList}) cannot be greater than MaxEntriesToList ({config.MaxEntriesToList})");
        }

        return Task.CompletedTask;
    }

}
