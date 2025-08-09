using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Processor.CompressedFileReader.Models;
using Processor.CompressedFileReader.Services;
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

namespace Processor.CompressedFileReader.Consumers;

/// <summary>
/// Kafka consumer for processing compressed file messages
/// Handles the actual file processing when a message is received
/// </summary>
public class CompressedFileReaderProcessingConsumer : IConsumer<FileProcessingMessage>
{
    private readonly ICacheService _cacheService;
    private readonly IFileRegistrationService _fileRegistrationService;
    private readonly ICompressedFileReaderProcessorMetricsService _metricsService;
    private readonly IProcessorService _processorService;
    private readonly ILogger<CompressedFileReaderProcessingConsumer> _logger;
    private readonly ProcessorActivityDataCacheConfiguration _cacheConfig;

    /// <summary>
    /// Pre-loaded PostProcessFileAsync function delegate for performance
    /// This is loaded once per activity instead of per file
    /// </summary>
    private static Func<string, CompressedFileReaderConfiguration, ILogger, Task>? _postProcessFunc;

    public CompressedFileReaderProcessingConsumer(
        ICacheService cacheService,
        IFileRegistrationService fileRegistrationService,
        ICompressedFileReaderProcessorMetricsService metricsService,
        IProcessorService processorService,
        ILogger<CompressedFileReaderProcessingConsumer> logger,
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
    /// Set the PostProcessFileAsync function delegate (called once per activity)
    /// </summary>
    public static void SetPostProcessFunction(Func<string, CompressedFileReaderConfiguration, ILogger, Task> postProcessFunc)
    {
        _postProcessFunc = postProcessFunc;
    }



    public async Task Consume(ConsumeContext<FileProcessingMessage> context)
    {
        var message = context.Message;

        _logger.LogInformationWithCorrelation(
            "Starting compressed file processing: {FilePath}",
            message.FilePath);

        try
        {
            // Validate file still exists
            if (!File.Exists(message.FilePath))
            {
                _logger.LogWarningWithCorrelation(
                    "Compressed file no longer exists: {FilePath}", message.FilePath);
                return;
            }

            // Process the file and get ProcessedActivityData
            var processedActivityData = await ProcessFileInternalAsync(message);

            // Process file data, save to cache, and publish events to orchestrator for next step launch
            await ProcessFileDataAndPublishEventsAsync(processedActivityData, context);

            // Update registration status
            await _fileRegistrationService.UpdateFileProcessingStatusAsync(
                message.FilePath,
                new FileProcessingResult { Success = true, ProcessedAt = DateTime.UtcNow });

            _logger.LogInformationWithCorrelation(
                "Successfully processed compressed file: {FilePath}", message.FilePath);
        }
        catch (Exception ex)
        {
            _logger.LogErrorWithCorrelation(ex,
                "Failed to process compressed file: {FilePath}", message.FilePath);

            // Update registration with failure status
            await _fileRegistrationService.UpdateFileProcessingStatusAsync(
                message.FilePath,
                new FileProcessingResult { Success = false, Error = ex.Message, ProcessedAt = DateTime.UtcNow });

            throw; // Let Kafka handle retry logic
        }
    }

    private async Task<ProcessedActivityData> ProcessFileInternalAsync(FileProcessingMessage message)
    {
        var processingStart = DateTime.UtcNow;
        var filePath = message.FilePath;

        try
        {
            // Deserialize configuration
            var config = JsonSerializer.Deserialize<CompressedFileReaderConfiguration>(message.ConfigurationData)
                        ?? new CompressedFileReaderConfiguration();

            // Check if file is already registered (duplicate prevention)
            var isRegistered = await _fileRegistrationService.IsFileRegisteredAsync(filePath);
            if (isRegistered)
            {
                _logger.LogDebugWithCorrelation(
                    "File already registered, skipping: {FilePath}", filePath);

                // Return skipped result for already registered file
                return new ProcessedActivityData
                {
                    Result = "File already registered, skipping processing",
                    Status = ActivityExecutionStatus.Completed,
                    Data = new { }, // Empty data for skipped files
                    ProcessorName = "CompressedFileReaderProcessor",
                    Version = "1.0",
                    ExecutionId = message.ExecutionId
                };
            }

            // Register file as being processed
            await _fileRegistrationService.RegisterFileAsync(filePath, message.ProcessorId, message.ExecutionId, message.CorrelationId);

            // Create FileInfo object
            var fileInfo = await CreateFileInfoAsync(filePath);

            // Apply compressed file size filtering
            if (fileInfo.FileSize < config.MinFileSize)
            {
                _logger.LogInformationWithCorrelation(
                    "Skipping compressed file due to size filter - File: {FilePath}, Size: {FileSize}, MinSize: {MinFileSize}",
                    filePath, fileInfo.FileSize, config.MinFileSize);

                // Return skipped result
                return new ProcessedActivityData
                {
                    Result = $"File skipped due to size filter - Size: {fileInfo.FileSize}, MinSize: {config.MinFileSize}",
                    Status = ActivityExecutionStatus.Completed,
                    Data = new { }, // Empty data for skipped files
                    ProcessorName = "CompressedFileReaderProcessor",
                    Version = "1.0",
                    ExecutionId = message.ExecutionId
                };
            }

            if (fileInfo.FileSize > config.MaxFileSize)
            {
                _logger.LogInformationWithCorrelation(
                    "Skipping compressed file due to size filter - File: {FilePath}, Size: {FileSize}, MaxSize: {MaxFileSize}",
                    filePath, fileInfo.FileSize, config.MaxFileSize);

                // Return skipped result
                return new ProcessedActivityData
                {
                    Result = $"File skipped due to size filter - Size: {fileInfo.FileSize}, MaxSize: {config.MaxFileSize}",
                    Status = ActivityExecutionStatus.Completed,
                    Data = new { }, // Empty data for skipped files
                    ProcessorName = "CompressedFileReaderProcessor",
                    Version = "1.0",
                    ExecutionId = message.ExecutionId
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

            // Set content encoding (compressed files are always binary)
            fileInfo.ContentEncoding = "binary";

            // Detect MIME type and file type
            var analysisStart = DateTime.UtcNow;
            fileInfo.DetectedMimeType = DetectMimeType(fileInfo.FileContent, fileInfo.FileExtension);
            fileInfo.FileType = DetermineFileType(fileInfo.FileExtension);
            var analysisDuration = DateTime.UtcNow - analysisStart;
            _metricsService.RecordFileAnalysis(analysisDuration.TotalMilliseconds, fileInfo.FileType, fileInfo.FileExtension);

            // Extract files from archive
            var extractedFiles = await ExtractFilesFromArchiveAsync(fileInfo, config);

            // Create cache data object using factory pattern for compressed file with extracted files
            var cacheData = CacheDataFactory.CreateCompressedFileCacheDataObject(
                fileInfo,
                extractedFiles,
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
            _metricsService.RecordCompressedFileProcessed(
                fileInfo.FileType,
                processingDuration.TotalMilliseconds,
                fileInfo.FileSize,
                fileInfo.FileSize, // uncompressed size (same as archive size for basic processing)
                1.0, // compression ratio (default)
                1, // entry count (default)
                0); // security warning count

            _logger.LogInformationWithCorrelation(
                "Successfully processed compressed file: {FilePath}, Size: {FileSize}, Duration: {Duration}ms",
                filePath, fileInfo.FileSize, processingDuration.TotalMilliseconds);

            // Return ProcessedActivityData with the cache data
            return new ProcessedActivityData
            {
                Result = "Compressed file processed successfully",
                Status = ActivityExecutionStatus.Completed,
                Data = cacheData, // The processed file cache data
                ProcessorName = "CompressedFileReaderProcessor",
                Version = "1.0",
                ExecutionId = message.ExecutionId
            };
        }
        catch (Exception ex)
        {
            var processingDuration = DateTime.UtcNow - processingStart;
            _metricsService.RecordProcessingError("kafka_processing_error", Path.GetExtension(filePath));

            _logger.LogErrorWithCorrelation(ex,
                "Failed to process compressed file: {FilePath}, Duration: {Duration}ms",
                filePath, processingDuration.TotalMilliseconds);

            // Return error result instead of throwing
            return new ProcessedActivityData
            {
                Result = $"Error processing compressed file: {ex.Message}",
                Status = ActivityExecutionStatus.Failed,
                Data = new { }, // Empty data for failed processing
                ProcessorName = "CompressedFileReaderProcessor",
                Version = "1.0",
                ExecutionId = message.ExecutionId
            };
        }
    }

    /// <summary>
    /// Processes file data following the ProcessorService.ProcessActivityAsync pattern.
    /// Validates output data, saves to cache, and publishes orchestration events.
    /// </summary>
    /// <param name="processedActivityData">The ProcessedActivityData from ProcessFileInternalAsync</param>
    /// <param name="context">MassTransit consume context for publishing events (contains the message)</param>
    /// <returns>Task representing the async operation</returns>
    public async Task ProcessFileDataAndPublishEventsAsync(
        ProcessedActivityData processedActivityData,
        ConsumeContext<FileProcessingMessage> context)
    {
        var stopwatch = Stopwatch.StartNew();
        var message = context.Message; // Get message from context

        try
        {
            // Serialize only the Data property to JSON for this item
            var serializedData = JsonSerializer.Serialize(processedActivityData.Data, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            // Create ActivityExecutionResult
            var activityExecutionResult = new ActivityExecutionResult
            {
                Result = processedActivityData.Result ?? string.Empty,
                Status = processedActivityData.Status ?? ActivityExecutionStatus.Completed,
                Duration = stopwatch.Elapsed,
                ProcessorName = processedActivityData.ProcessorName ?? "CompressedFileReaderProcessor",
                Version = processedActivityData.Version ?? "1.0",
                ExecutionId = processedActivityData.ExecutionId,
                SerializedData = serializedData
            };

            ProcessorActivityResponse response;

            // Process result item following ProcessorService.ProcessActivityAsync pattern
            try
            {
                // Handle effectively empty SerializedData from failed activity execution
                if (DataValidationUtilities.IsEffectivelyEmptyData(serializedData))
                {
                    _logger.LogWarning(
                        "Compressed file processing produced effectively empty output data. Skipping validation and cache save. " +
                        "FilePath: {FilePath}, ExecutionId: {ExecutionId}, Data: '{Data}'",
                        message.FilePath, processedActivityData.ExecutionId, serializedData ?? "null");
                }
                else
                {
                    // ValidateOutputDataAsync conditions
                    if (!await _processorService.ValidateOutputDataAsync(serializedData))
                    {
                        var errorMessage = "Output data validation failed against OutputSchema";
                        _logger.LogError(
                            "{ErrorMessage}. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                            errorMessage, message.FilePath, processedActivityData.ExecutionId);

                        throw new InvalidOperationException($"{errorMessage} for ExecutionId: {processedActivityData.ExecutionId}");
                    }

                    // SaveCachedDataAsync conditions
                    if (processedActivityData.ExecutionId != Guid.Empty)
                    {
                        await _processorService.SaveCachedDataAsync(
                            message.OrchestratedFlowEntityId,
                            message.CorrelationId,
                            processedActivityData.ExecutionId,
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

                // Create ProcessorActivityResponse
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
                    "Successfully processed compressed file data. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                    message.FilePath, processedActivityData.ExecutionId);
            }
            catch (Exception itemEx)
            {
                _logger.LogError(itemEx,
                    "Error processing compressed file data. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                    message.FilePath, processedActivityData.ExecutionId);

                // Create failed response
                response = new ProcessorActivityResponse
                {
                    ProcessorId = message.ProcessorId,
                    OrchestratedFlowEntityId = message.OrchestratedFlowEntityId,
                    StepId = message.StepId,
                    ExecutionId = processedActivityData.ExecutionId,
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
                    "Published ActivityExecutedEvent for compressed file processing. FilePath: {FilePath}, ExecutionId: {ExecutionId}, Duration: {Duration}ms",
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
                    "Published ActivityFailedEvent for compressed file processing. FilePath: {FilePath}, ExecutionId: {ExecutionId}, Error: {Error}",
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
                "Failed to process compressed file data and publish events. FilePath: {FilePath}, ExecutionId: {ExecutionId}",
                message.FilePath, message.ExecutionId);

            throw;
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
            ContentEncoding = "binary" // Compressed files are always binary
        });
    }

    private string DetectMimeType(byte[] content, string extension)
    {
        // Use existing MimeTypeDetector for consistency with FileReader
        return MimeTypeDetector.DetectMimeType(content, extension);
    }

    private static string DetermineFileType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".zip" => "ZIP Archive",
            ".rar" => "RAR Archive",
            ".7z" => "7-Zip Archive",
            ".tar" => "TAR Archive",
            ".gz" => "GZIP Archive",
            ".bz2" => "BZIP2 Archive",
            _ => "Compressed File"
        };
    }

    private async Task<List<ProcessedFileInfo>> ExtractFilesFromArchiveAsync(ProcessedFileInfo archiveFile, CompressedFileReaderConfiguration config)
    {
        var extractedFiles = new List<ProcessedFileInfo>();

        try
        {
            _logger.LogInformationWithCorrelation(
                "Starting archive extraction - File: {FilePath}, Type: {FileType}",
                archiveFile.FilePath, archiveFile.FileType);

            var extractionStart = DateTime.UtcNow;

            // Extract files based on archive type
            var rawExtractedFiles = await ExtractFilesByTypeAsync(archiveFile);

            // Apply filtering and processing
            var filteredFiles = ApplyExtractedFileFiltering(rawExtractedFiles, config);

            // Apply entry count limits
            var limitedFiles = ApplyEntryCountLimits(filteredFiles, config);

            // Process each extracted file
            foreach (var extractedFile in limitedFiles)
            {
                var processedFile = await ProcessExtractedFileAsync(extractedFile, config);
                if (processedFile != null)
                {
                    extractedFiles.Add(processedFile);
                }
            }

            var extractionDuration = DateTime.UtcNow - extractionStart;

            _logger.LogInformationWithCorrelation(
                "Archive extraction completed - File: {FilePath}, ExtractedFiles: {ExtractedCount}, Duration: {Duration}ms",
                archiveFile.FilePath, extractedFiles.Count, extractionDuration.TotalMilliseconds);

            // Record metrics
            _metricsService.RecordArchiveExtraction(
                extractionDuration.TotalMilliseconds,
                archiveFile.FileType,
                extractedFiles.Count,
                archiveFile.FileSize,
                extractedFiles.Sum(f => f.FileSize),
                archiveFile.FileSize > 0 ? (double)extractedFiles.Sum(f => f.FileSize) / archiveFile.FileSize : 0);

            return extractedFiles;
        }
        catch (Exception ex)
        {
            _logger.LogErrorWithCorrelation(ex,
                "Failed to extract files from archive: {FilePath}", archiveFile.FilePath);

            _metricsService.RecordProcessingError("archive_extraction_error", archiveFile.FileExtension);
            throw;
        }
    }

    private async Task<List<ProcessedFileInfo>> ExtractFilesByTypeAsync(ProcessedFileInfo archiveFile)
    {
        // For now, return a mock extracted file list
        // In a real implementation, this would use libraries like SharpCompress, System.IO.Compression, etc.
        await Task.Delay(1); // Simulate async operation

        var extractedFiles = new List<ProcessedFileInfo>();

        // Mock extraction - in real implementation, extract actual files from archive
        var mockFile = new ProcessedFileInfo
        {
            FileName = "extracted_file.txt",
            FilePath = $"{archiveFile.FilePath}/extracted_file.txt",
            FileSize = 1024,
            CreatedDate = DateTime.UtcNow,
            ModifiedDate = DateTime.UtcNow,
            FileExtension = ".txt",
            FileContent = System.Text.Encoding.UTF8.GetBytes("Mock extracted file content"),
            ContentEncoding = "binary",
            DetectedMimeType = "text/plain",
            FileType = "Text File",
            ContentHash = "mock_hash"
        };

        extractedFiles.Add(mockFile);
        return extractedFiles;
    }

    private List<ProcessedFileInfo> ApplyExtractedFileFiltering(List<ProcessedFileInfo> files, CompressedFileReaderConfiguration config)
    {
        var filteredFiles = new List<ProcessedFileInfo>();

        foreach (var file in files)
        {
            // Apply size filtering
            if (file.FileSize < config.MinExtractedSize)
            {
                _logger.LogDebugWithCorrelation(
                    "Skipping extracted file due to size filter - File: {FileName}, Size: {FileSize}, MinSize: {MinSize}",
                    file.FileName, file.FileSize, config.MinExtractedSize);
                continue;
            }

            if (file.FileSize > config.MaxExtractedSize)
            {
                _logger.LogDebugWithCorrelation(
                    "Skipping extracted file due to size filter - File: {FileName}, Size: {FileSize}, MaxSize: {MaxSize}",
                    file.FileName, file.FileSize, config.MaxExtractedSize);
                continue;
            }

            filteredFiles.Add(file);
        }

        _logger.LogInformationWithCorrelation(
            "Applied extracted file filtering - Original: {OriginalCount}, Filtered: {FilteredCount}",
            files.Count, filteredFiles.Count);

        return filteredFiles;
    }

    private List<ProcessedFileInfo> ApplyEntryCountLimits(List<ProcessedFileInfo> files, CompressedFileReaderConfiguration config)
    {
        if (files.Count < config.MinEntriesToList)
        {
            _logger.LogInformationWithCorrelation(
                "Archive has too few entries - Found: {FoundCount}, Required: {MinCount}",
                files.Count, config.MinEntriesToList);
            return new List<ProcessedFileInfo>(); // Return empty list if below minimum
        }

        if (files.Count > config.MaxEntriesToList)
        {
            var limitedFiles = files.Take(config.MaxEntriesToList).ToList();
            _logger.LogInformationWithCorrelation(
                "Limited extracted files to maximum - Found: {FoundCount}, Limited: {LimitedCount}",
                files.Count, limitedFiles.Count);
            return limitedFiles;
        }

        return files;
    }

    private Task<ProcessedFileInfo?> ProcessExtractedFileAsync(ProcessedFileInfo extractedFile, CompressedFileReaderConfiguration config)
    {
        try
        {
            // Apply Base64 encoding if requested
            if (config.EncodeContentToBase64)
            {
                var originalSize = extractedFile.FileContent.Length;
                var base64Content = Convert.ToBase64String(extractedFile.FileContent);
                extractedFile.FileContent = System.Text.Encoding.UTF8.GetBytes(base64Content);
                extractedFile.ContentEncoding = "base64";

                _logger.LogDebugWithCorrelation(
                    "Encoded extracted file content to Base64 - File: {FileName}, OriginalSize: {OriginalSize}, EncodedSize: {EncodedSize}",
                    extractedFile.FileName, originalSize, extractedFile.FileContent.Length);
            }
            else
            {
                extractedFile.ContentEncoding = "binary";
            }

            // Recalculate hash if content was modified
            if (config.EncodeContentToBase64)
            {
                using var sha256 = System.Security.Cryptography.SHA256.Create();
                var hashBytes = sha256.ComputeHash(extractedFile.FileContent);
                extractedFile.ContentHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            return Task.FromResult<ProcessedFileInfo?>(extractedFile);
        }
        catch (Exception ex)
        {
            _logger.LogErrorWithCorrelation(ex,
                "Failed to process extracted file: {FileName}", extractedFile.FileName);
            return Task.FromResult<ProcessedFileInfo?>(null);
        }
    }
}

/// <summary>
/// Data structure for returning processed activity data
/// Mirrors the structure from BaseProcessorApplication.ProcessedActivityData
/// </summary>
public class ProcessedActivityData
{
    public string? Result { get; set; }
    public ActivityExecutionStatus? Status { get; set; }
    public object? Data { get; set; }
    public string? ProcessorName { get; set; }
    public string? Version { get; set; }
    public Guid ExecutionId { get; set; }
}
