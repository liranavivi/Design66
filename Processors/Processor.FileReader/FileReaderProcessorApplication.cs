using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Processor.FileReader.Consumers;
using Processor.FileReader.Models;
using Processor.FileReader.Services;
using Shared.Correlation;
using Shared.Models;
using Shared.Processor.Application;
using Shared.Processor.Extensions;
using Shared.Processor.Interfaces;
using Shared.Processor.Models;
using Shared.Processor.Utilities;
using System.Text.Json;

namespace Processor.FileReader;

/// <summary>
/// FileReader processor implementation that handles regular files (documents, images, text files, etc.)
/// Follows the BaseProcessorApplication pattern for console applications
/// </summary>
public class FileReaderProcessorApplication : BaseProcessorApplication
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
    /// Override to add FileReader-specific services
    /// </summary>
    protected override void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Call base implementation
        base.ConfigureServices(services, configuration);
        services.AddSingleton<IFileReaderProcessorMetricsService, FileReaderProcessorMetricsService>();

        // Add Kafka file processing (always enabled)
        services.AddKafkaFileProcessing<FileReaderProcessingConsumer>(configuration);
    }

    /// <summary>
    /// Override to initialize file-specific metrics services
    /// </summary>
    protected override async Task InitializeCustomMetricsServicesAsync()
    {
        // Initialize file metrics service to ensure meters are registered with OpenTelemetry
        var fileMetricsService = ServiceProvider.GetRequiredService<IFileReaderProcessorMetricsService>();

        // Initialize Kafka services (always enabled)
        _fileProcessingProducer = ServiceProvider.GetRequiredService<IFileProcessingProducer>();
        _fileRegistrationService = ServiceProvider.GetRequiredService<IFileRegistrationService>();

        // Call base implementation
        await base.InitializeCustomMetricsServicesAsync();
    }

    /// <summary>
    /// Concrete implementation of the activity processing logic for file reading
    /// This is where the specific file reading business logic is implemented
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
        var logger = ServiceProvider.GetRequiredService<ILogger<FileReaderProcessorApplication>>();
        var processingStart = DateTime.UtcNow;
        
        logger.LogInformationWithCorrelation(
            "Starting file reading process - ProcessorId: {ProcessorId}, StepId: {StepId}, ExecutionId: {ExecutionId}",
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
            logger.LogErrorWithCorrelation(ex, 
                "File reading process failed - ProcessorId: {ProcessorId}, StepId: {StepId}", 
                processorId, stepId);
            
            return new List<ProcessedActivityData>
            {
                new ProcessedActivityData
                {
                    Result = $"File reading process failed: {ex.Message}",
                    Status = ActivityExecutionStatus.Failed,
                    Data = new { }, // Empty data as specified
                    ProcessorName = "FileReaderProcessor",
                    Version = "1.0",
                    ExecutionId = Guid.NewGuid()
                }
            };
        }
    }

    /// <summary>
    /// Process files using the new Kafka-based approach
    /// </summary>
    private async Task<IEnumerable<ProcessedActivityData>> ProcessFilesWithKafkaAsync(
        FileReaderConfiguration config,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
        Guid correlationId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        logger.LogInformationWithCorrelation(
            "Using Kafka-based approach for file processing");

        try
        {
            // Load PostProcessFileAsync as Func<> delegate using shared utilities (ONCE per activity)
            var postProcessFunc = FileProcessingHelper.CreatePostProcessingDelegate<FileReaderConfiguration>(FilePostProcessingUtilities.PostProcessFileAsync);

            // Set the function in the consumer (static method)
            FileReaderProcessingConsumer.SetPostProcessingFunction(postProcessFunc);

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
                "Kafka-based file processing initiated - Registered {RegisteredFiles} files for processing",
                registeredFiles);

            // Return empty result - actual processing happens via Kafka consumer
            return new List<ProcessedActivityData>();
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex,
                "Failed to process files with Kafka-based approach");
            throw;
        }
    }

    private Task<FileReaderConfiguration> ExtractConfigurationFromAddressEntityAsync(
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
        var config = new FileReaderConfiguration
        {
            // From ConnectionString
            FolderPath = addressEntity.ConnectionString,

            // From Payload JSON using shared utilities
            SearchPattern = JsonConfigurationExtractor.GetStringValue(root, "searchPattern", "*.*"),
            ProcessingMode = JsonConfigurationExtractor.GetEnumValue<FileProcessingMode>(root, "processingMode", FileProcessingMode.LeaveUnchanged),
            ProcessedExtension = JsonConfigurationExtractor.GetStringValue(root, "processedExtension", ".processed"),
            BackupFolder = JsonConfigurationExtractor.GetStringValue(root, "backupFolder", string.Empty),

            // File filters (flattened)
            MinFileSize = JsonConfigurationExtractor.GetLongValue(root, "minFileSize", 0),
            MaxFileSize = JsonConfigurationExtractor.GetLongValue(root, "maxFileSize", 50 * 1024 * 1024), // 50MB

            // Processing options (flattened)
            EncodeContentToBase64 = JsonConfigurationExtractor.GetBoolValue(root, "encodeContentToBase64", false),

            // Performance options (flattened)
            MaxFilesToProcess = JsonConfigurationExtractor.GetIntValue(root, "maxFilesToProcess", 100),

            // Backup configuration (flattened)
            TimestampFormat = JsonConfigurationExtractor.GetStringValue(root, "timestampFormat", "yyyyMMdd_HHmmss")
        };

        logger.LogInformationWithCorrelation(
            "Configuration extracted from AddressEntity - EntityId: {EntityId}, FolderPath: {FolderPath}, SearchPattern: {SearchPattern}, MaxFiles: {MaxFiles}, ProcessingMode: {ProcessingMode}",
            addressAssignment.EntityId, config.FolderPath, config.SearchPattern, config.MaxFilesToProcess, config.ProcessingMode);

        return Task.FromResult(config);
    }

    private async Task ValidateConfigurationAsync(FileReaderConfiguration config, ILogger logger)
    {
        try
        {
            if (!Directory.Exists(config.FolderPath))
            {
                throw new DirectoryNotFoundException($"Folder path does not exist: {config.FolderPath}");
            }

            var testFile = Path.Combine(config.FolderPath, $"test_write_{Guid.NewGuid()}.tmp");
            await File.WriteAllTextAsync(testFile, "test");
            File.Delete(testFile);

            logger.LogInformationWithCorrelation("Folder validation successful: {FolderPath}", config.FolderPath);
        }
        catch (DirectoryNotFoundException ex)
        {
            logger.LogErrorWithCorrelation(ex, "Folder not found: {FolderPath}", config.FolderPath);
            throw;
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogErrorWithCorrelation(ex, "No write permission for folder: {FolderPath}", config.FolderPath);
            throw new InvalidOperationException($"No write permission for folder: {config.FolderPath}", ex);
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "Unexpected error validating folder: {FolderPath}", config.FolderPath);
            throw;
        }

        // Validate backup folder if needed for backup modes
        var backupModes = new[]
        {
            FileProcessingMode.MoveToBackup,
            FileProcessingMode.CopyToBackup,
            FileProcessingMode.BackupAndMarkProcessed,
            FileProcessingMode.BackupAndDelete
        };

        if (backupModes.Contains(config.ProcessingMode))
        {
            if (string.IsNullOrEmpty(config.BackupFolder))
            {
                throw new InvalidOperationException($"BackupFolder is required for ProcessingMode: {config.ProcessingMode}");
            }

            try
            {
                if (!Directory.Exists(config.BackupFolder))
                {
                    Directory.CreateDirectory(config.BackupFolder);
                    logger.LogInformationWithCorrelation("Created backup folder: {BackupFolder}", config.BackupFolder);
                }
            }
            catch (Exception ex)
            {
                logger.LogErrorWithCorrelation(ex, "Error creating backup folder: {BackupFolder}", config.BackupFolder);
                throw;
            }
        }

        // Validate processed extension for rename modes
        var renameModes = new[]
        {
            FileProcessingMode.MarkAsProcessed,
            FileProcessingMode.BackupAndMarkProcessed
        };

        if (renameModes.Contains(config.ProcessingMode))
        {
            if (string.IsNullOrEmpty(config.ProcessedExtension))
            {
                throw new InvalidOperationException($"ProcessedExtension is required for ProcessingMode: {config.ProcessingMode}");
            }
        }
    }



}
