using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Processor.FileReader.Models;
using Processor.FileReader.Services;
using Shared.Correlation;
using Shared.MassTransit.Events;
using Shared.Models;
using Shared.Processor.Interfaces;
using Shared.Processor.Messages;
using Shared.Processor.Models;
using Shared.Processor.Services;
using Shared.Processor.Utilities;
using Shared.Services;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Processor.FileReader.Consumers;

/// <summary>
/// Kafka consumer for FileReader file processing messages
/// </summary>
public class FileReaderProcessingConsumer : IConsumer<FileProcessingMessage>
{
    private readonly ICacheService _cacheService;
    private readonly IFileRegistrationService _fileRegistrationService;
    private readonly IFileReaderProcessorMetricsService _metricsService;
    private readonly IProcessorService _processorService;
    private readonly ILogger<FileReaderProcessingConsumer> _logger;
    private readonly ProcessorActivityDataCacheConfiguration _cacheConfig;

    // Pre-loaded function delegate (set during processor initialization)
    private static Func<string, FileReaderConfiguration, ILogger, Task>? _postProcessFunc;

    public FileReaderProcessingConsumer(
        ICacheService cacheService,
        IFileRegistrationService fileRegistrationService,
        IFileReaderProcessorMetricsService metricsService,
        IProcessorService processorService,
        ILogger<FileReaderProcessingConsumer> logger,
        IOptions<ProcessorActivityDataCacheConfiguration> cacheConfig)
    {
        _cacheService = cacheService;
        _fileRegistrationService = fileRegistrationService;
        _metricsService = metricsService;
        _processorService = processorService;
        _logger = logger;
        _cacheConfig = cacheConfig.Value;
    }

    /// <summary>
    /// Sets the post-processing function delegate (called during processor initialization)
    /// </summary>
    /// <param name="postProcessFunc">Post-processing function</param>
    public static void SetPostProcessingFunction(Func<string, FileReaderConfiguration, ILogger, Task> postProcessFunc)
    {
        _postProcessFunc = postProcessFunc;
    }

    public async Task Consume(ConsumeContext<FileProcessingMessage> context)
    {
        var message = context.Message;

        _logger.LogInformationWithCorrelation(
            "Starting file processing: {FilePath}",
            message.FilePath);

        try
        {
            // Validate file still exists
            if (!File.Exists(message.FilePath))
            {
                _logger.LogWarningWithCorrelation(
                    "File no longer exists: {FilePath}", message.FilePath);
                return;
            }

            // Process the file and get ActivityExecutionResult
            var activityExecutionResult = await ProcessFileInternalAsync(message);

            // Process file data, save to cache, and publish events to orchestrator for next step launch
            await ProcessFileDataAndPublishEventsAsync(activityExecutionResult, context);

            // Update registration status
            await _fileRegistrationService.UpdateFileProcessingStatusAsync(
                message.FilePath,
                new FileProcessingResult { Success = true, ProcessedAt = DateTime.UtcNow });

            _logger.LogInformationWithCorrelation(
                "Successfully processed file: {FilePath}", message.FilePath);
        }
        catch (Exception ex)
        {
            _logger.LogErrorWithCorrelation(ex,
                "Failed to process file: {FilePath}", message.FilePath);

            // Update registration with failure status
            await _fileRegistrationService.UpdateFileProcessingStatusAsync(
                message.FilePath,
                new FileProcessingResult { Success = false, Error = ex.Message, ProcessedAt = DateTime.UtcNow });

            throw; // Let Kafka handle retry logic
        }
    }

    private async Task<ActivityExecutionResult> ProcessFileInternalAsync(FileProcessingMessage message)
    {
        var processingStart = DateTime.UtcNow;
        var filePath = message.FilePath;

        try
        {
            _metricsService.IncrementActiveProcessing();

            // Deserialize configuration
            var config = JsonSerializer.Deserialize<FileReaderConfiguration>(message.ConfigurationData)
                        ?? new FileReaderConfiguration();

            // Create FileInfo object
            var fileInfo = await CreateFileInfoAsync(filePath);

            // Apply file size filtering
            if (fileInfo.FileSize < config.MinFileSize)
            {
                _logger.LogInformationWithCorrelation(
                    "Skipping file due to size filter - File: {FilePath}, Size: {FileSize}, MinSize: {MinFileSize}",
                    filePath, fileInfo.FileSize, config.MinFileSize);

                // Return skipped result
                return new ActivityExecutionResult
                {
                    Result = $"File skipped due to size filter - Size: {fileInfo.FileSize}, MinSize: {config.MinFileSize}",
                    Status = ActivityExecutionStatus.Completed,
                    SerializedData = "{}", // Empty JSON for skipped files
                    ProcessorName = "FileReaderProcessor",
                    Version = "1.0",
                    ExecutionId = message.ExecutionId,
                    Duration = DateTime.UtcNow - processingStart
                };
            }

            if (fileInfo.FileSize > config.MaxFileSize)
            {
                _logger.LogInformationWithCorrelation(
                    "Skipping file due to size filter - File: {FilePath}, Size: {FileSize}, MaxSize: {MaxFileSize}",
                    filePath, fileInfo.FileSize, config.MaxFileSize);

                // Return skipped result
                return new ActivityExecutionResult
                {
                    Result = $"File skipped due to size filter - Size: {fileInfo.FileSize}, MaxSize: {config.MaxFileSize}",
                    Status = ActivityExecutionStatus.Completed,
                    SerializedData = "{}", // Empty JSON for skipped files
                    ProcessorName = "FileReaderProcessor",
                    Version = "1.0",
                    ExecutionId = message.ExecutionId,
                    Duration = DateTime.UtcNow - processingStart
                };
            }

            // Read file content with metrics
            var readStart = DateTime.UtcNow;
            fileInfo.FileContent = await File.ReadAllBytesAsync(fileInfo.FilePath);
            var readDuration = DateTime.UtcNow - readStart;
            _metricsService.RecordFileRead(readDuration.TotalMilliseconds, fileInfo.FileContent.Length, fileInfo.FileExtension);

            // Calculate content hash
            using var sha256 = SHA256.Create();
            var hashBytes = sha256.ComputeHash(fileInfo.FileContent);
            fileInfo.ContentHash = Convert.ToHexString(hashBytes).ToLowerInvariant();

            // Encode content to Base64 if requested
            if (config.EncodeContentToBase64)
            {
                var originalSize = fileInfo.FileContent.Length;
                var base64Content = Convert.ToBase64String(fileInfo.FileContent);
                fileInfo.FileContent = System.Text.Encoding.UTF8.GetBytes(base64Content);
                fileInfo.ContentEncoding = "base64"; // Mark as Base64 encoded

                _logger.LogDebugWithCorrelation(
                    "Encoded file content to Base64 - File: {FilePath}, OriginalSize: {OriginalSize}, EncodedSize: {EncodedSize}",
                    filePath, originalSize, fileInfo.FileContent.Length);
            }
            else
            {
                fileInfo.ContentEncoding = "binary"; // Mark as binary content
            }

            // Detect MIME type and file type
            var analysisStart = DateTime.UtcNow;
            fileInfo.DetectedMimeType = DetectMimeType(fileInfo.FileContent, fileInfo.FileExtension);
            fileInfo.FileType = DetermineFileType(fileInfo.DetectedMimeType, fileInfo.FileExtension);
            var analysisDuration = DateTime.UtcNow - analysisStart;
            _metricsService.RecordFileAnalysis(analysisDuration.TotalMilliseconds, fileInfo.FileType, fileInfo.FileExtension);

            // Create cache data object
            var cacheData = CacheDataFactory.CreateFileCacheDataObject(
                fileInfo,
                message.ProcessorId,
                message.OrchestratedFlowEntityId,
                message.StepId,
                message.CorrelationId);

            // Post-process the file using pre-loaded function
            if (_postProcessFunc != null)
            {
                var postProcessStart = DateTime.UtcNow;
                await _postProcessFunc(filePath, config, _logger);
                var postProcessDuration = DateTime.UtcNow - postProcessStart;
                _metricsService.RecordFilePostProcessing(postProcessDuration.TotalMilliseconds, config.ProcessingMode.ToString(), fileInfo.FileExtension);
            }

            var processingDuration = DateTime.UtcNow - processingStart;
            _metricsService.RecordFileProcessed(fileInfo.FileType, processingDuration.TotalMilliseconds, fileInfo.FileSize);

            _logger.LogInformationWithCorrelation(
                "Successfully processed file: {FilePath}, Size: {FileSize}, Duration: {Duration}ms",
                filePath, fileInfo.FileSize, processingDuration.TotalMilliseconds);

            // Return ActivityExecutionResult with the cache data
            var serializedData = JsonSerializer.Serialize(cacheData, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            return new ActivityExecutionResult
            {
                Result = "File processed successfully",
                Status = ActivityExecutionStatus.Completed,
                SerializedData = serializedData, // The serialized processed file cache data
                ProcessorName = "FileReaderProcessor",
                Version = "1.0",
                ExecutionId = message.ExecutionId,
                Duration = processingDuration
            };
        }
        catch (Exception ex)
        {
            var processingDuration = DateTime.UtcNow - processingStart;
            _metricsService.RecordProcessingError("kafka_processing_error", Path.GetExtension(filePath));

            _logger.LogErrorWithCorrelation(ex,
                "Failed to process file: {FilePath}, Duration: {Duration}ms",
                filePath, processingDuration.TotalMilliseconds);

            // Return error result instead of throwing
            return new ActivityExecutionResult
            {
                Result = $"Error processing file: {ex.Message}",
                Status = ActivityExecutionStatus.Failed,
                SerializedData = "{}", // Empty JSON for failed processing
                ProcessorName = "FileReaderProcessor",
                Version = "1.0",
                ExecutionId = message.ExecutionId,
                Duration = processingDuration
            };
        }
        finally
        {
            _metricsService.DecrementActiveProcessing();
        }
    }

    private Task<ProcessedFileInfo> CreateFileInfoAsync(string filePath)
    {
        var fileInfo = new FileInfo(filePath);

        return Task.FromResult(new ProcessedFileInfo
        {
            FileName = fileInfo.Name,
            FilePath = fileInfo.FullName,
            FileSize = fileInfo.Length,
            CreatedDate = fileInfo.CreationTimeUtc,
            ModifiedDate = fileInfo.LastWriteTimeUtc,
            FileExtension = fileInfo.Extension.ToLowerInvariant(),
            FileContent = Array.Empty<byte>(), // Will be populated later
            ContentEncoding = "binary" // Default to binary, will be updated if Base64 encoded
        });
    }

    private string DetectMimeType(byte[] content, string extension)
    {
        // Use existing FileReader MIME type detection logic
        return MimeTypeDetector.DetectMimeType(content, extension);
    }

    private string DetermineFileType(string mimeType, string extension)
    {
        // Use existing FileReader file type classification logic
        return FileTypeClassifier.DetermineFileType(mimeType, extension);
    }



    /// <summary>
    /// Processes file data following the ProcessorService.ProcessActivityAsync pattern.
    /// Validates output data, saves to cache, and publishes orchestration events.
    /// </summary>
    /// <param name="activityExecutionResult">The ActivityExecutionResult from ProcessFileInternalAsync</param>
    /// <param name="context">MassTransit consume context for publishing events (contains the message)</param>
    /// <returns>Task representing the async operation</returns>
    public async Task ProcessFileDataAndPublishEventsAsync(
        ActivityExecutionResult activityExecutionResult,
        ConsumeContext<FileProcessingMessage> context)
    {
        var stopwatch = Stopwatch.StartNew();
        var message = context.Message; // Get message from context

        try
        {
            ProcessorActivityResponse response;

            // Process result item following ProcessorService.ProcessActivityAsync pattern
            try
            {
                var serializedData = activityExecutionResult.SerializedData;

                // Handle effectively empty data - skip validation and cache save
                if (DataValidationUtilities.IsEffectivelyEmptyData(serializedData))
                {
                    _logger.LogWarning(
                        "File processing produced effectively empty output data. Skipping validation and cache save. " +
                        "FilePath: {FilePath}, ExecutionId: {ExecutionId}, Data: '{Data}'",
                        message.FilePath, activityExecutionResult.ExecutionId, serializedData ?? "null");
                }
                else
                {
                    // Validate output data against schema
                    if (!await _processorService.ValidateOutputDataAsync(serializedData))
                    {
                        var errorMessage = "Output data validation failed against OutputSchema";
                        _logger.LogError(
                            "{ErrorMessage}. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                            errorMessage, message.FilePath, activityExecutionResult.ExecutionId);

                        throw new InvalidOperationException($"{errorMessage} for ExecutionId: {activityExecutionResult.ExecutionId}");
                    }

                    // Save validated data to cache
                    if (activityExecutionResult.ExecutionId != Guid.Empty)
                    {
                        await _processorService.SaveCachedDataAsync(
                            message.OrchestratedFlowEntityId,
                            message.CorrelationId,
                            activityExecutionResult.ExecutionId,
                            message.StepId,
                            message.PublishId, // Use PublishId from message
                            serializedData);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "ExecutionId is empty - skipping cache save. FilePath: {FilePath}, OriginalExecutionId: {OriginalExecutionId}",
                            message.FilePath, message.ExecutionId);
                    }
                }

                // Create successful response
                response = new ProcessorActivityResponse
                {
                    ProcessorId = message.ProcessorId,
                    OrchestratedFlowEntityId = message.OrchestratedFlowEntityId,
                    StepId = message.StepId,
                    ExecutionId = activityExecutionResult.ExecutionId,
                    Status = activityExecutionResult.Status,
                    CorrelationId = message.CorrelationId,
                    ErrorMessage = activityExecutionResult.Status == ActivityExecutionStatus.Failed ? activityExecutionResult.Result : null,
                    Duration = stopwatch.Elapsed
                };

                _logger.LogInformation(
                    "Successfully processed file data. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                    message.FilePath, activityExecutionResult.ExecutionId);
            }
            catch (Exception itemEx)
            {
                _logger.LogError(itemEx,
                    "Error processing file data. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                    message.FilePath, activityExecutionResult.ExecutionId);

                // Create failed response
                response = new ProcessorActivityResponse
                {
                    ProcessorId = message.ProcessorId,
                    OrchestratedFlowEntityId = message.OrchestratedFlowEntityId,
                    StepId = message.StepId,
                    ExecutionId = activityExecutionResult.ExecutionId,
                    Status = ActivityExecutionStatus.Failed,
                    CorrelationId = message.CorrelationId,
                    ErrorMessage = itemEx.Message,
                    Duration = stopwatch.Elapsed
                };
            }

            stopwatch.Stop();

            // Publish orchestration events
            if (response.Status == ActivityExecutionStatus.Completed)
            {
                await context.Publish(new ActivityExecutedEvent
                {
                    ProcessorId = message.ProcessorId,
                    OrchestratedFlowEntityId = message.OrchestratedFlowEntityId,
                    StepId = message.StepId,
                    ExecutionId = response.ExecutionId,
                    CorrelationId = message.CorrelationId,
                    PublishId = message.PublishId,
                    Duration = response.Duration,
                    Status = response.Status,
                    EntitiesProcessed = 1,
                });

                _logger.LogInformation(
                    "Published ActivityExecutedEvent for file processing. FilePath: {FilePath}, ExecutionId: {ExecutionId}, Duration: {Duration}ms",
                    message.FilePath, response.ExecutionId, stopwatch.ElapsedMilliseconds);
            }
            else
            {
                await context.Publish(new ActivityFailedEvent
                {
                    ProcessorId = message.ProcessorId,
                    OrchestratedFlowEntityId = message.OrchestratedFlowEntityId,
                    StepId = message.StepId,
                    ExecutionId = response.ExecutionId,
                    CorrelationId = message.CorrelationId,
                    PublishId = message.PublishId,
                    Duration = response.Duration,
                    ErrorMessage = response.ErrorMessage ?? "Unknown error",
                    EntitiesBeingProcessed = 1,
                });

                _logger.LogWarning(
                    "Published ActivityFailedEvent for file processing. FilePath: {FilePath}, ExecutionId: {ExecutionId}, Error: {Error}",
                    message.FilePath, response.ExecutionId, response.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            // Publish failure event for unhandled exceptions
            await context.Publish(new ActivityFailedEvent
            {
                ProcessorId = message.ProcessorId,
                OrchestratedFlowEntityId = message.OrchestratedFlowEntityId,
                StepId = message.StepId,
                ExecutionId = message.ExecutionId,
                CorrelationId = message.CorrelationId,
                PublishId = message.PublishId,
                Duration = stopwatch.Elapsed,
                ErrorMessage = ex.Message,
                EntitiesBeingProcessed = 1,
            });

            _logger.LogError(ex,
                "Failed to process file data and publish events. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                message.FilePath, message.ExecutionId);

            throw;
        }
    }
}
