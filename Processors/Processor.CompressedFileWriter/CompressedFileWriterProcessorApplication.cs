using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Processor.CompressedFileWriter.Models;
using Processor.CompressedFileWriter.Services;
using Shared.Correlation;
using Shared.Models;
using Shared.Processor.Application;
using Shared.Processor.Models;
using Shared.Processor.Utilities;

namespace Processor.CompressedFileWriter;

/// <summary>
/// CompressedFileWriter processor application that writes extracted files from compressed archives to disk
/// Processes cache data from CompressedFileReaderProcessor containing compressed file metadata and extracted files
/// </summary>
public class CompressedFileWriterProcessorApplication : BaseProcessorApplication
{
    /// <summary>
    /// Configure processor-specific services
    /// </summary>
    protected override void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Call base implementation
        base.ConfigureServices(services, configuration);

        // Register processor-specific services
        services.AddSingleton<ICompressedFileWriterProcessorMetricsService, CompressedFileWriterProcessorMetricsService>();
    }

    /// <summary>
    /// Concrete implementation of the activity processing logic for compressed file writing
    /// This is where the specific compressed file writing business logic is implemented
    /// </summary>
    protected override async Task<IEnumerable<ProcessedActivityData>> ProcessActivityDataAsync(
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
         Guid publishId,
        List<AssignmentModel> entities,
        string inputData, // Contains cacheData from CompressedFileReaderProcessor
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var logger = ServiceProvider.GetRequiredService<ILogger<CompressedFileWriterProcessorApplication>>();
        var processingStart = DateTime.UtcNow;
        
        logger.LogInformationWithCorrelation(
            "Starting compressed file writing process - ProcessorId: {ProcessorId}, StepId: {StepId}, ExecutionId: {ExecutionId}",
            processorId, stepId, executionId);
        
        try
        {
            // 1. Extract configuration from AddressEntity
            var config = await ExtractConfigurationFromAddressEntityAsync(entities, logger);
            
            // 2. Validate configuration
            await ValidateConfigurationAsync(config, logger);
            
            // 3. Parse input data (compressed file cache data from CompressedFileReaderProcessor)
            var cacheData = await ParseInputCacheDataAsync(inputData, logger);

            // 4. Process and write all extracted files from the compressed archive
            var result = await ProcessCompressedFileCacheDataWithExceptionHandlingAsync(
                cacheData, config, processorId, orchestratedFlowEntityId, stepId,
                executionId, correlationId, logger, cancellationToken);

            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogInformationWithCorrelation(
                "Completed compressed file writing process in {Duration}ms - ProcessorId: {ProcessorId}, StepId: {StepId}, ExecutionId: {ExecutionId}",
                processingDuration.TotalMilliseconds, processorId, stepId, executionId);

            return new[] { result };
        }
        catch (Exception ex)
        {
            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogErrorWithCorrelation(ex,
                "Error in compressed file writing process after {Duration}ms - ProcessorId: {ProcessorId}, StepId: {StepId}, ExecutionId: {ExecutionId}",
                processingDuration.TotalMilliseconds, processorId, stepId, executionId);

            // Return error result
            return new[]
            {
                new ProcessedActivityData
                {
                    Result = $"Error processing compressed file cache data: {ex.Message}",
                    Status = ActivityExecutionStatus.Failed,
                    Data = new { }, // No cache data output for CompressedFileWriter
                    ProcessorName = "CompressedFileWriterProcessor",
                    Version = "1.0",
                    ExecutionId = Guid.NewGuid()
                }
            };
        }
    }

    /// <summary>
    /// Extract configuration from AddressEntity
    /// </summary>
    private async Task<CompressedFileWriterConfiguration> ExtractConfigurationFromAddressEntityAsync(List<AssignmentModel> entities, ILogger logger)
    {
        logger.LogDebugWithCorrelation("Extracting configuration from {EntityCount} entities", entities.Count);

        // Find the AddressAssignmentModel (should be the first one based on processor patterns)
        var addressAssignment = entities.OfType<AddressAssignmentModel>().FirstOrDefault();
        if (addressAssignment == null)
        {
            throw new InvalidOperationException("No AddressAssignmentModel found in entities collection");
        }

        var addressModel = addressAssignment.Address;
        logger.LogDebugWithCorrelation("Found AddressAssignmentModel - ConnectionString: {ConnectionString}",
            addressModel.ConnectionString);

        // Parse JSON using consistent JsonElement pattern
        JsonElement root;
        try
        {
            root = JsonSerializer.Deserialize<JsonElement>(addressModel.Payload ?? "{}");
            logger.LogDebugWithCorrelation("Successfully parsed Payload JSON");
        }
        catch (JsonException ex)
        {
            logger.LogWarningWithCorrelation(ex, "Failed to parse Payload JSON, using defaults");
            root = JsonSerializer.Deserialize<JsonElement>("{}");
        }

        // Extract configuration using shared utilities
        var config = new CompressedFileWriterConfiguration
        {
            // From ConnectionString
            FolderPath = addressModel.ConnectionString,

            // From Payload JSON using shared utilities
            ProcessingMode = JsonConfigurationExtractor.GetEnumValue<FileProcessingMode>(root, "processingMode", FileProcessingMode.LeaveUnchanged),
            ProcessedExtension = JsonConfigurationExtractor.GetStringValue(root, "processedExtension", ".written"),
            BackupFolder = JsonConfigurationExtractor.GetStringValue(root, "backupFolder", string.Empty),
            MinExtractedContentSize = JsonConfigurationExtractor.GetLongValue(root, "minExtractedContentSize", 0),
            MaxExtractedContentSize = JsonConfigurationExtractor.GetLongValue(root, "maxExtractedContentSize", long.MaxValue),
            DecodeContentFromBase64 = JsonConfigurationExtractor.GetBoolValue(root, "decodeContentFromBase64", true),

            TimestampFormat = JsonConfigurationExtractor.GetStringValue(root, "timestampFormat", "yyyyMMdd_HHmmss")
        };

        logger.LogInformationWithCorrelation(
            "Extracted configuration - FolderPath: {FolderPath}, ProcessingMode: {ProcessingMode}",
            config.FolderPath, config.ProcessingMode);

        return await Task.FromResult(config);
    }

    /// <summary>
    /// Validate the extracted configuration
    /// </summary>
    private async Task ValidateConfigurationAsync(CompressedFileWriterConfiguration config, ILogger logger)
    {
        logger.LogDebugWithCorrelation("Validating configuration");

        if (string.IsNullOrWhiteSpace(config.FolderPath))
        {
            throw new InvalidOperationException("FolderPath cannot be empty");
        }

        // Validate backup folder if needed for backup modes (aligned with other processors)
        var backupModes = new[]
        {
            FileProcessingMode.MoveToBackup,
            FileProcessingMode.CopyToBackup,
            FileProcessingMode.BackupAndMarkProcessed,
            FileProcessingMode.BackupAndDelete
        };

        if (backupModes.Contains(config.ProcessingMode) && string.IsNullOrWhiteSpace(config.BackupFolder))
        {
            throw new InvalidOperationException($"BackupFolder is required for processing mode: {config.ProcessingMode}");
        }

        logger.LogDebugWithCorrelation("Configuration validation completed successfully");
        await Task.CompletedTask;
    }

    /// <summary>
    /// Parse input data containing compressed file cache data from CompressedFileReaderProcessor
    /// </summary>
    private async Task<object> ParseInputCacheDataAsync(string inputData, ILogger logger)
    {
        logger.LogDebugWithCorrelation("Parsing input compressed file cache data");

        if (string.IsNullOrWhiteSpace(inputData))
        {
            throw new InvalidOperationException("Input data is empty - CompressedFileWriter expects cache data from CompressedFileReaderProcessor");
        }

        try
        {
            // Parse as single JSON object (CompressedFileWriter processes one compressed file cache data at a time)
            var jsonElement = JsonSerializer.Deserialize<JsonElement>(inputData);

            logger.LogInformationWithCorrelation("Successfully parsed compressed file cache data item");
            return await Task.FromResult(jsonElement);
        }
        catch (JsonException ex)
        {
            logger.LogErrorWithCorrelation(ex, "Failed to parse input cache data as JSON");
            throw new InvalidOperationException("Invalid JSON format in input data", ex);
        }
    }

    /// <summary>
    /// Process compressed file cache data with exception handling
    /// </summary>
    private async Task<ProcessedActivityData> ProcessCompressedFileCacheDataWithExceptionHandlingAsync(
        object cacheDataItem,
        CompressedFileWriterConfiguration config,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
        Guid correlationId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var metricsService = ServiceProvider.GetRequiredService<ICompressedFileWriterProcessorMetricsService>();
        var processingStart = DateTime.UtcNow;

        try
        {
            metricsService.IncrementActiveWriting();

            var result = await ProcessCompressedFileCacheDataAsync(
                cacheDataItem, config, processorId, orchestratedFlowEntityId, stepId,
                executionId, correlationId, logger, cancellationToken);

            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogDebugWithCorrelation(
                "Successfully processed compressed file cache data item in {Duration}ms",
                processingDuration.TotalMilliseconds);

            return result;
        }
        catch (Exception ex)
        {
            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogErrorWithCorrelation(ex,
                "Error processing compressed file cache data item after {Duration}ms",
                processingDuration.TotalMilliseconds);

            metricsService.RecordArchiveProcessingError("ProcessingError", "unknown");

            // Return error result
            return new ProcessedActivityData
            {
                Result = $"Error processing compressed file cache data: {ex.Message}",
                Status = ActivityExecutionStatus.Failed,
                Data = new { }, // No cache data output for CompressedFileWriter
                ProcessorName = "CompressedFileWriterProcessor",
                Version = "1.0",
                ExecutionId = Guid.NewGuid()
            };
        }
        finally
        {
            metricsService.DecrementActiveWriting();
        }
    }

    /// <summary>
    /// Process compressed file cache data and write all extracted files
    /// </summary>
    private async Task<ProcessedActivityData> ProcessCompressedFileCacheDataAsync(
        object cacheDataItem,
        CompressedFileWriterConfiguration config,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
        Guid correlationId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var metricsService = ServiceProvider.GetRequiredService<ICompressedFileWriterProcessorMetricsService>();
        var processingStart = DateTime.UtcNow;

        // Extract compressed file data directly from JsonElement using consistent pattern
        var cacheDataElement = (JsonElement)cacheDataItem;
        var originalFile = ExtractOriginalFileFromCompressedCacheData(cacheDataElement, logger);
        var extractedFiles = ExtractExtractedFilesFromCompressedCacheData(cacheDataElement, logger);

        logger.LogInformationWithCorrelation(
            "Processing compressed file cache data - Archive: {ArchiveName}, Type: {ArchiveType}, ExtractedFiles: {FileCount}",
            originalFile.FileName,
            originalFile.FileType,
            extractedFiles.Count);

        // Write original compressed file (same approach as FileWriterProcessor)
        var result = await WriteOriginalCompressedFileAsync(
            originalFile, config, processorId, orchestratedFlowEntityId,
            stepId, executionId, correlationId, logger, cancellationToken);

        var writtenFiles = new List<object> { result };
        var totalBytesWritten = (long)(result.GetType().GetProperty("fileSize")?.GetValue(result) ?? 0L);
        var filesProcessed = 1;

        var processingDuration = DateTime.UtcNow - processingStart;

        // Record archive processing metrics
        var archiveType = originalFile.FileType ?? "unknown";
        metricsService.RecordArchiveProcessing(processingDuration.TotalMilliseconds, writtenFiles.Count, archiveType);
        metricsService.RecordThroughput(totalBytesWritten, processingDuration.TotalMilliseconds);

        logger.LogInformationWithCorrelation(
            "Successfully processed compressed file cache data - Archive: {ArchiveName}, WrittenFiles: {WrittenCount}/{ProcessedCount}, Duration: {Duration}ms, Throughput: {Throughput:F2} MB/s",
            originalFile.FileName,
            writtenFiles.Count, filesProcessed, processingDuration.TotalMilliseconds,
            totalBytesWritten > 0 ? (totalBytesWritten / (1024.0 * 1024.0)) / (processingDuration.TotalMilliseconds / 1000.0) : 0);

        // Return success result (CompressedFileWriter doesn't produce cache data output)
        return new ProcessedActivityData
        {
            Result = $"Successfully wrote {writtenFiles.Count} files from compressed archive",
            Status = ActivityExecutionStatus.Completed,
            Data = new { }, // No cache data output for CompressedFileWriter
            ProcessorName = "CompressedFileWriterProcessor",
            Version = "1.0",
            ExecutionId = executionId
        };
    }

    /// <summary>
    /// Write original compressed file (same approach as FileWriterProcessor)
    /// </summary>
    private async Task<object> WriteOriginalCompressedFileAsync(
        ProcessedFileInfo originalFile,
        CompressedFileWriterConfiguration config,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid executionId,
        Guid correlationId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var metricsService = ServiceProvider.GetRequiredService<ICompressedFileWriterProcessorMetricsService>();
        var processingStart = DateTime.UtcNow;

        try
        {
            // Use the original file directly (already extracted using universal structure)
            var fileInfo = originalFile;

            // Generate output file path
            var outputFilePath = GenerateOutputFilePath(fileInfo, config, logger);

            // Always ensure output directory exists (same as FileWriterProcessorApplication)
            var outputDirectory = Path.GetDirectoryName(outputFilePath);
            if (!string.IsNullOrEmpty(outputDirectory) && !Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
                logger.LogDebugWithCorrelation("Created output directory: {Directory}", outputDirectory);
            }

            // Write the file (same pattern as FileWriterProcessor)
            var writeStart = DateTime.UtcNow;
            await WriteFileAsync(outputFilePath, fileInfo, config, logger, cancellationToken);
            var writeDuration = DateTime.UtcNow - writeStart;
            metricsService.RecordExtractedFileWrite(writeDuration.TotalMilliseconds, fileInfo.FileContent.Length, fileInfo.FileExtension, fileInfo.FileType);

            // Validate written file
            await ValidateWrittenFileAsync(outputFilePath, fileInfo, logger);

            // Post-process the file using shared utilities
            var postProcessStart = DateTime.UtcNow;
            await FilePostProcessingUtilities.PostProcessFileAsync(outputFilePath, config, logger);
            var postProcessDuration = DateTime.UtcNow - postProcessStart;
            metricsService.RecordFilePostProcessing(postProcessDuration.TotalMilliseconds, config.ProcessingMode.ToString(), fileInfo.FileExtension);

            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogInformationWithCorrelation(
                "Successfully wrote compressed file - Path: {FilePath}, Size: {Size} bytes, Duration: {Duration}ms",
                outputFilePath, fileInfo.FileContent.Length, processingDuration.TotalMilliseconds);

            // Return file information (same pattern as FileWriterProcessor)
            return new
            {
                fileName = Path.GetFileName(outputFilePath),
                filePath = outputFilePath,
                fileSize = fileInfo.FileContent.Length,
                fileType = fileInfo.FileType,
                fileExtension = fileInfo.FileExtension,
                writtenAt = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            var processingDuration = DateTime.UtcNow - processingStart;
            logger.LogErrorWithCorrelation(ex, "Failed to write compressed file after {Duration}ms", processingDuration.TotalMilliseconds);
            metricsService.RecordWritingError("FileWriteError", originalFile.FileType ?? "unknown");
            throw;
        }
    }



    /// <summary>
    /// Generate output file path (same pattern as FileWriterProcessor)
    /// </summary>
    private string GenerateOutputFilePath(ProcessedFileInfo fileInfo, CompressedFileWriterConfiguration config, ILogger logger)
    {
        try
        {
            var outputFolder = config.FolderPath;
            var fileName = fileInfo.FileName;

            // Always include timestamp in filename
            var timestamp = DateTime.UtcNow.ToString(config.TimestampFormat);
            var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);
            fileName = $"{nameWithoutExt}_{timestamp}{extension}";

            var outputPath = Path.Combine(outputFolder, fileName);
            outputPath = Path.GetFullPath(outputPath);

            logger.LogDebugWithCorrelation("Generated output file path: {OutputPath}", outputPath);
            return outputPath;
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "Failed to generate output file path");
            throw new InvalidOperationException("Failed to generate output file path", ex);
        }
    }

    /// <summary>
    /// Write file content to disk (same pattern as FileWriterProcessor)
    /// </summary>
    private async Task WriteFileAsync(string filePath, ProcessedFileInfo fileInfo, CompressedFileWriterConfiguration config, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            await File.WriteAllBytesAsync(filePath, fileInfo.FileContent, cancellationToken);

            // Preserve original metadata (same pattern as FileWriterProcessor)
            var fileInfo_system = new FileInfo(filePath);
            fileInfo_system.CreationTime = fileInfo.CreatedDate;
            fileInfo_system.LastWriteTime = fileInfo.ModifiedDate;

            logger.LogDebugWithCorrelation(
                "Successfully wrote file - Path: {FilePath}, Size: {Size} bytes",
                filePath, fileInfo.FileContent.Length);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarningWithCorrelation("File write operation was cancelled - Path: {FilePath}", filePath);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "Failed to write file - Path: {FilePath}", filePath);
            throw;
        }
    }

    /// <summary>
    /// Validate written file (same pattern as FileWriterProcessor)
    /// </summary>
    private async Task ValidateWrittenFileAsync(string filePath, ProcessedFileInfo originalFileInfo, ILogger logger)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                throw new InvalidOperationException($"Written file does not exist: {filePath}");
            }

            var writtenFileInfo = new FileInfo(filePath);
            if (writtenFileInfo.Length != originalFileInfo.FileContent.Length)
            {
                throw new InvalidOperationException($"Written file size mismatch - Expected: {originalFileInfo.FileContent.Length}, Actual: {writtenFileInfo.Length}");
            }

            logger.LogDebugWithCorrelation("File validation successful - Path: {FilePath}", filePath);
            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "File validation failed - Path: {FilePath}", filePath);
            throw;
        }
    }

    /// <summary>
    /// Extract original compressed file from cache data JsonElement using consistent pattern
    /// </summary>
    private ProcessedFileInfo ExtractOriginalFileFromCompressedCacheData(JsonElement cacheDataElement, ILogger logger)
    {
        try
        {
            // Extract original file from FileCacheDataObject using dot notation
            var fileInfo = new ProcessedFileInfo
            {
                FileName = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileMetadata.fileName", "unknown_file"),
                FilePath = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileMetadata.filePath", ""),
                FileSize = JsonConfigurationExtractor.GetLongValue(cacheDataElement, "FileCacheDataObject.fileMetadata.fileSize", 0),
                CreatedDate = JsonConfigurationExtractor.GetDateTimeValue(cacheDataElement, "FileCacheDataObject.fileMetadata.createdDate", DateTime.UtcNow) ?? DateTime.UtcNow,
                ModifiedDate = JsonConfigurationExtractor.GetDateTimeValue(cacheDataElement, "FileCacheDataObject.fileMetadata.modifiedDate", DateTime.UtcNow) ?? DateTime.UtcNow,
                FileExtension = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileMetadata.fileExtension", ""),
                DetectedMimeType = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileMetadata.detectedMimeType", "application/octet-stream"),
                FileType = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileMetadata.fileType", "unknown"),
                ContentHash = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileMetadata.contentHash", "")
            };

            // Extract file content
            var binaryData = JsonConfigurationExtractor.GetStringValue(cacheDataElement, "FileCacheDataObject.fileContent.binaryData", "");
            if (!string.IsNullOrEmpty(binaryData))
            {
                fileInfo.FileContent = Convert.FromBase64String(binaryData);
            }
            else
            {
                fileInfo.FileContent = Array.Empty<byte>();
            }

            logger.LogDebugWithCorrelation("Extracted original compressed file - Name: {FileName}, Size: {FileSize}",
                fileInfo.FileName, fileInfo.FileSize);

            return fileInfo;
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "Failed to extract original file from compressed cache data");
            throw new InvalidOperationException("Invalid original file data in compressed cache", ex);
        }
    }

    /// <summary>
    /// Extract extracted files from cache data JsonElement using consistent pattern
    /// </summary>
    private List<ProcessedFileInfo> ExtractExtractedFilesFromCompressedCacheData(JsonElement cacheDataElement, ILogger logger)
    {
        try
        {
            var extractedFiles = new List<ProcessedFileInfo>();

            // Check if ExtractedFileCacheDataObject exists and is an array
            if (JsonConfigurationExtractor.TryGetElement(cacheDataElement, "ExtractedFileCacheDataObject", out var extractedArray) &&
                extractedArray.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var extractedElement in extractedArray.EnumerateArray())
                {
                    var fileInfo = new ProcessedFileInfo
                    {
                        FileName = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileMetadata.fileName", $"extracted_file_{index}"),
                        FilePath = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileMetadata.filePath", ""),
                        FileSize = JsonConfigurationExtractor.GetLongValue(extractedElement, "fileMetadata.fileSize", 0),
                        CreatedDate = JsonConfigurationExtractor.GetDateTimeValue(extractedElement, "fileMetadata.createdDate", DateTime.UtcNow) ?? DateTime.UtcNow,
                        ModifiedDate = JsonConfigurationExtractor.GetDateTimeValue(extractedElement, "fileMetadata.modifiedDate", DateTime.UtcNow) ?? DateTime.UtcNow,
                        FileExtension = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileMetadata.fileExtension", ""),
                        DetectedMimeType = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileMetadata.detectedMimeType", "application/octet-stream"),
                        FileType = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileMetadata.fileType", "unknown"),
                        ContentHash = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileMetadata.contentHash", "")
                    };

                    // Extract file content
                    var binaryData = JsonConfigurationExtractor.GetStringValue(extractedElement, "fileContent.binaryData", "");
                    if (!string.IsNullOrEmpty(binaryData))
                    {
                        fileInfo.FileContent = Convert.FromBase64String(binaryData);
                    }
                    else
                    {
                        fileInfo.FileContent = Array.Empty<byte>();
                    }

                    extractedFiles.Add(fileInfo);
                    index++;
                }
            }

            logger.LogDebugWithCorrelation("Extracted {FileCount} files from compressed cache data", extractedFiles.Count);
            return extractedFiles;
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "Failed to extract extracted files from compressed cache data");
            throw new InvalidOperationException("Invalid extracted files data in compressed cache", ex);
        }
    }

}
