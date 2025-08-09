using System.Diagnostics.Metrics;

namespace Processor.FileWriter.Services;

/// <summary>
/// Implementation of metrics service for file writing operations.
/// Provides OpenTelemetry-compatible metrics for monitoring processor performance and health.
/// </summary>
public class FileWriterProcessorMetricsService : IFileWriterProcessorMetricsService
{
    private readonly Meter _meter;

    public FileWriterProcessorMetricsService()
    {
        _meter = new Meter("Processor.FileWriter", "1.0.0");
        InitializeMetrics();
    }

    // Basic Metrics
    public Counter<long> FilesWritten { get; private set; } = null!;
    public Histogram<double> FileWritingDuration { get; private set; } = null!;
    public Histogram<long> FileSize { get; private set; } = null!;
    public Counter<long> WritingErrors { get; private set; } = null!;
    public UpDownCounter<int> ActiveWritingCount { get; private set; } = null!;

    // Duration Metrics
    public Histogram<double> DirectoryCreationDuration { get; private set; } = null!;
    public Histogram<double> ContentValidationDuration { get; private set; } = null!;
    public Histogram<double> FileWriteDuration { get; private set; } = null!;
    public Histogram<double> FileMetadataProcessingDuration { get; private set; } = null!;
    public Histogram<double> FilePostProcessingDuration { get; private set; } = null!;

    // Result Counters
    public Counter<long> FilesWrittenSuccessfully { get; private set; } = null!;
    public Counter<long> FilesSkippedAlreadyExists { get; private set; } = null!;
    public Counter<long> FilesFailedToWrite { get; private set; } = null!;
    public Counter<long> FilesFailedValidation { get; private set; } = null!;
    public Counter<long> FilesFailedPostProcessing { get; private set; } = null!;

    // Activity Counters
    public UpDownCounter<int> ActiveDirectoryCreationCount { get; private set; } = null!;

    // Size and Throughput Metrics
    public Histogram<long> FileSizeBytes { get; private set; } = null!;
    public Histogram<double> FileThroughputBytesPerSecond { get; private set; } = null!;
    public Counter<long> TotalBytesWritten { get; private set; } = null!;

    // Enhanced Processing Metrics
    public Counter<long> EnhancedProcessingOperations { get; private set; } = null!;
    public Counter<long> ContentReconstructionOperations { get; private set; } = null!;
    public Histogram<double> EnhancedProcessingDuration { get; private set; } = null!;
    public Histogram<double> ContentReconstructionDuration { get; private set; } = null!;

    private void InitializeMetrics()
    {
        // Basic Metrics
        FilesWritten = _meter.CreateCounter<long>(
            "filewriter_files_written_total",
            "files",
            "Total number of files written");

        FileWritingDuration = _meter.CreateHistogram<double>(
            "filewriter_file_writing_duration_ms",
            "ms",
            "Duration of file writing operations");

        FileSize = _meter.CreateHistogram<long>(
            "filewriter_file_size_bytes",
            "bytes",
            "Size of files being written");

        WritingErrors = _meter.CreateCounter<long>(
            "filewriter_writing_errors_total",
            "errors",
            "Total number of writing errors");

        ActiveWritingCount = _meter.CreateUpDownCounter<int>(
            "filewriter_active_writing_count",
            "files",
            "Current number of files being written");

        // Duration Metrics
        DirectoryCreationDuration = _meter.CreateHistogram<double>(
            "filewriter_directory_creation_duration_ms",
            "ms",
            "Duration of directory creation operations");

        ContentValidationDuration = _meter.CreateHistogram<double>(
            "filewriter_content_validation_duration_ms",
            "ms",
            "Duration of content validation operations");

        FileWriteDuration = _meter.CreateHistogram<double>(
            "filewriter_file_write_duration_ms",
            "ms",
            "Duration of individual file write operations");

        FileMetadataProcessingDuration = _meter.CreateHistogram<double>(
            "filewriter_file_metadata_processing_duration_ms",
            "ms",
            "Duration of file metadata processing operations");

        FilePostProcessingDuration = _meter.CreateHistogram<double>(
            "filewriter_file_post_processing_duration_ms",
            "ms",
            "Duration of file post-processing operations");

        // Result Counters
        FilesWrittenSuccessfully = _meter.CreateCounter<long>(
            "filewriter_files_written_successfully_total",
            "files",
            "Total number of files written successfully");

        FilesSkippedAlreadyExists = _meter.CreateCounter<long>(
            "filewriter_files_skipped_already_exists_total",
            "files",
            "Total number of files skipped because they already exist");

        FilesFailedToWrite = _meter.CreateCounter<long>(
            "filewriter_files_failed_to_write_total",
            "files",
            "Total number of files that failed to write");

        FilesFailedValidation = _meter.CreateCounter<long>(
            "filewriter_files_failed_validation_total",
            "files",
            "Total number of files that failed validation");

        FilesFailedPostProcessing = _meter.CreateCounter<long>(
            "filewriter_files_failed_post_processing_total",
            "files",
            "Total number of files that failed post-processing");

        // Activity Counters
        ActiveDirectoryCreationCount = _meter.CreateUpDownCounter<int>(
            "filewriter_active_directory_creation_count",
            "operations",
            "Current number of directory creation operations");

        // Size and Throughput Metrics
        FileSizeBytes = _meter.CreateHistogram<long>(
            "filewriter_file_size_distribution_bytes",
            "bytes",
            "Distribution of file sizes being written");

        FileThroughputBytesPerSecond = _meter.CreateHistogram<double>(
            "filewriter_file_throughput_bytes_per_second",
            "bytes/s",
            "File writing throughput in bytes per second");

        TotalBytesWritten = _meter.CreateCounter<long>(
            "filewriter_total_bytes_written",
            "bytes",
            "Total number of bytes written");

        // Enhanced Processing Metrics
        EnhancedProcessingOperations = _meter.CreateCounter<long>(
            "filewriter_enhanced_processing_operations_total",
            "operations",
            "Total number of enhanced processing operations");

        ContentReconstructionOperations = _meter.CreateCounter<long>(
            "filewriter_content_reconstruction_operations_total",
            "operations",
            "Total number of content reconstruction operations");

        EnhancedProcessingDuration = _meter.CreateHistogram<double>(
            "filewriter_enhanced_processing_duration_ms",
            "ms",
            "Duration of enhanced processing operations");

        ContentReconstructionDuration = _meter.CreateHistogram<double>(
            "filewriter_content_reconstruction_duration_ms",
            "ms",
            "Duration of content reconstruction operations");
    }

    // Implementation methods
    public void RecordFileWritten(string fileType, double writingDurationMs, long fileSize)
    {
        FilesWritten.Add(1, new KeyValuePair<string, object?>("file_type", fileType));
        FileWritingDuration.Record(writingDurationMs, new KeyValuePair<string, object?>("file_type", fileType));
        FileSize.Record(fileSize, new KeyValuePair<string, object?>("file_type", fileType));
    }

    public void RecordWritingError(string errorType, string fileType)
    {
        WritingErrors.Add(1,
            new KeyValuePair<string, object?>("error_type", errorType),
            new KeyValuePair<string, object?>("file_type", fileType));
    }

    public void IncrementActiveWriting() => ActiveWritingCount.Add(1);
    public void DecrementActiveWriting() => ActiveWritingCount.Add(-1);

    public void RecordDirectoryCreation(double creationDurationMs, string directoryPath)
    {
        DirectoryCreationDuration.Record(creationDurationMs,
            new KeyValuePair<string, object?>("directory_path", directoryPath));
    }

    public void RecordContentValidation(double validationDurationMs, long contentSize, string fileExtension)
    {
        ContentValidationDuration.Record(validationDurationMs,
            new KeyValuePair<string, object?>("file_extension", fileExtension),
            new KeyValuePair<string, object?>("content_size", contentSize));
    }

    public void RecordFileWrite(double writeDurationMs, long fileSizeBytes, string fileExtension)
    {
        FileWriteDuration.Record(writeDurationMs,
            new KeyValuePair<string, object?>("file_extension", fileExtension));
        FileSizeBytes.Record(fileSizeBytes,
            new KeyValuePair<string, object?>("file_extension", fileExtension));
    }

    public void RecordFileMetadataProcessing(double processingDurationMs, string fileType, string fileExtension)
    {
        FileMetadataProcessingDuration.Record(processingDurationMs,
            new KeyValuePair<string, object?>("file_type", fileType),
            new KeyValuePair<string, object?>("file_extension", fileExtension));
    }

    public void RecordFilePostProcessing(double postProcessDurationMs, string processingMode, string fileExtension)
    {
        FilePostProcessingDuration.Record(postProcessDurationMs,
            new KeyValuePair<string, object?>("processing_mode", processingMode),
            new KeyValuePair<string, object?>("file_extension", fileExtension));
    }

    public void RecordFileWritingSuccess(double totalDurationMs, long fileSizeBytes, double throughputBytesPerSecond, string fileType, string processingMode)
    {
        FilesWrittenSuccessfully.Add(1,
            new KeyValuePair<string, object?>("file_type", fileType),
            new KeyValuePair<string, object?>("processing_mode", processingMode));

        FileThroughputBytesPerSecond.Record(throughputBytesPerSecond,
            new KeyValuePair<string, object?>("file_type", fileType));

        TotalBytesWritten.Add(fileSizeBytes,
            new KeyValuePair<string, object?>("file_type", fileType));
    }

    public void RecordFileWritingFailure(string errorType, string fileExtension, string processingMode)
    {
        switch (errorType.ToLowerInvariant())
        {
            case "write":
                FilesFailedToWrite.Add(1,
                    new KeyValuePair<string, object?>("file_extension", fileExtension),
                    new KeyValuePair<string, object?>("processing_mode", processingMode));
                break;
            case "validate":
                FilesFailedValidation.Add(1,
                    new KeyValuePair<string, object?>("file_extension", fileExtension),
                    new KeyValuePair<string, object?>("processing_mode", processingMode));
                break;
            case "post_process":
                FilesFailedPostProcessing.Add(1,
                    new KeyValuePair<string, object?>("file_extension", fileExtension),
                    new KeyValuePair<string, object?>("processing_mode", processingMode));
                break;
        }
    }

    public void RecordFileSkipped(string fileExtension, string processingMode)
    {
        FilesSkippedAlreadyExists.Add(1,
            new KeyValuePair<string, object?>("file_extension", fileExtension),
            new KeyValuePair<string, object?>("processing_mode", processingMode));
    }

    public void IncrementActiveDirectoryCreation() => ActiveDirectoryCreationCount.Add(1);
    public void DecrementActiveDirectoryCreation() => ActiveDirectoryCreationCount.Add(-1);

    public void RecordEnhancedProcessing(double processingDurationMs, string fileType, string fileExtension)
    {
        EnhancedProcessingOperations.Add(1,
            new KeyValuePair<string, object?>("file_type", fileType),
            new KeyValuePair<string, object?>("file_extension", fileExtension));

        EnhancedProcessingDuration.Record(processingDurationMs,
            new KeyValuePair<string, object?>("file_type", fileType),
            new KeyValuePair<string, object?>("file_extension", fileExtension));
    }

    public void RecordContentReconstruction(double reconstructionDurationMs, string fileType, long contentSize)
    {
        ContentReconstructionOperations.Add(1,
            new KeyValuePair<string, object?>("file_type", fileType));

        ContentReconstructionDuration.Record(reconstructionDurationMs,
            new KeyValuePair<string, object?>("file_type", fileType),
            new KeyValuePair<string, object?>("content_size", contentSize));
    }

    public void Dispose()
    {
        _meter?.Dispose();
    }
}
