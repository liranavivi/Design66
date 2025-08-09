using System.Diagnostics.Metrics;

namespace Processor.FileReader.Services;

/// <summary>
/// Implementation of metrics service for file processing operations.
/// Provides OpenTelemetry-compatible metrics for monitoring processor performance and health.
/// </summary>
public class FileReaderProcessorMetricsService : IFileReaderProcessorMetricsService, IDisposable
{
    private readonly Meter _meter;
    private bool _disposed;

    public FileReaderProcessorMetricsService()
    {
        _meter = new Meter("Processor.FileReader", "1.0.0");
        InitializeMetrics();
    }

    // Basic metrics (existing)
    public Counter<long> FilesProcessed { get; private set; } = null!;
    public Histogram<double> FileProcessingDuration { get; private set; } = null!;
    public Histogram<long> FileSize { get; private set; } = null!;
    public Counter<long> ProcessingErrors { get; private set; } = null!;
    public UpDownCounter<int> ActiveProcessingCount { get; private set; } = null!;

    // Duration metrics (new)
    public Histogram<double> DirectoryScanDuration { get; private set; } = null!;
    public Histogram<double> DirectoryEmptyingDuration { get; private set; } = null!;
    public Histogram<double> FileReadDuration { get; private set; } = null!;
    public Histogram<double> FileAnalysisDuration { get; private set; } = null!;
    public Histogram<double> FilePostProcessingDuration { get; private set; } = null!;

    // Counter metrics (new)
    public Counter<long> FilesProcessedSuccessfully { get; private set; } = null!;
    public Counter<long> FilesSkippedAlreadyProcessed { get; private set; } = null!;
    public Counter<long> FilesFailedToRead { get; private set; } = null!;
    public Counter<long> FilesFailedToProcess { get; private set; } = null!;
    public Counter<long> FilesFailedPostProcessing { get; private set; } = null!;

    // Gauge metrics (new)
    public UpDownCounter<int> ActiveDirectoryScanCount { get; private set; } = null!;

    // Size/Volume metrics (new)
    public Histogram<long> FileSizeBytes { get; private set; } = null!;
    public Histogram<double> FileThroughputBytesPerSecond { get; private set; } = null!;
    public Counter<long> TotalBytesProcessed { get; private set; } = null!;

    // Enhanced Processing Metrics (new)
    public Counter<long> EnhancedProcessingOperations { get; private set; } = null!;
    public Counter<long> ContentAnalysisOperations { get; private set; } = null!;
    public Histogram<double> EnhancedProcessingDuration { get; private set; } = null!;
    public Histogram<double> ContentAnalysisDuration { get; private set; } = null!;

    private void InitializeMetrics()
    {
        // Basic metrics (existing pattern)
        FilesProcessed = _meter.CreateCounter<long>(
            "files_processed_total",
            "files",
            "Total number of files processed");

        FileProcessingDuration = _meter.CreateHistogram<double>(
            "file_processing_duration_ms",
            "ms",
            "Duration of file processing operations");

        FileSize = _meter.CreateHistogram<long>(
            "file_size_bytes",
            "bytes",
            "Size of processed files in bytes");

        ProcessingErrors = _meter.CreateCounter<long>(
            "processing_errors_total",
            "errors",
            "Total number of processing errors by type");

        ActiveProcessingCount = _meter.CreateUpDownCounter<int>(
            "active_processing_count",
            "files",
            "Current number of files being processed");

        // Duration metrics (new)
        DirectoryScanDuration = _meter.CreateHistogram<double>(
            "directory_scan_duration_ms",
            "ms",
            "Duration of directory scanning operations");

        DirectoryEmptyingDuration = _meter.CreateHistogram<double>(
            "directory_emptying_duration_ms",
            "ms",
            "Duration of directory emptying operations");

        FileReadDuration = _meter.CreateHistogram<double>(
            "file_read_duration_ms",
            "ms",
            "Duration of file read operations");

        FileAnalysisDuration = _meter.CreateHistogram<double>(
            "file_analysis_duration_ms",
            "ms",
            "Duration of file analysis operations");

        FilePostProcessingDuration = _meter.CreateHistogram<double>(
            "file_post_processing_duration_ms",
            "ms",
            "Duration of file post-processing operations");

        // Counter metrics (new)
        FilesProcessedSuccessfully = _meter.CreateCounter<long>(
            "files_processed_successfully_total",
            "files",
            "Total number of files processed successfully");

        FilesSkippedAlreadyProcessed = _meter.CreateCounter<long>(
            "files_skipped_already_processed_total",
            "files",
            "Total number of files skipped (already processed)");

        FilesFailedToRead = _meter.CreateCounter<long>(
            "files_failed_to_read_total",
            "files",
            "Total number of files that failed to read");

        FilesFailedToProcess = _meter.CreateCounter<long>(
            "files_failed_to_process_total",
            "files",
            "Total number of files that failed during processing");

        FilesFailedPostProcessing = _meter.CreateCounter<long>(
            "files_failed_post_processing_total",
            "files",
            "Total number of files that failed during post-processing");

        // Gauge metrics (new)
        ActiveDirectoryScanCount = _meter.CreateUpDownCounter<int>(
            "active_directory_scan_count",
            "scans",
            "Current number of directory scans in progress");

        // Size/Volume metrics (new)
        FileSizeBytes = _meter.CreateHistogram<long>(
            "file_size_bytes",
            "bytes",
            "Distribution of file sizes in bytes");

        FileThroughputBytesPerSecond = _meter.CreateHistogram<double>(
            "file_throughput_bytes_per_second",
            "bytes/sec",
            "File processing throughput in bytes per second");

        TotalBytesProcessed = _meter.CreateCounter<long>(
            "total_bytes_processed",
            "bytes",
            "Total bytes processed across all files");

        // Enhanced Processing Metrics (new)
        EnhancedProcessingOperations = _meter.CreateCounter<long>(
            "enhanced_processing_operations_total",
            "operations",
            "Total number of enhanced processing operations performed");

        ContentAnalysisOperations = _meter.CreateCounter<long>(
            "content_analysis_operations_total",
            "operations",
            "Total number of content analysis operations performed");

        EnhancedProcessingDuration = _meter.CreateHistogram<double>(
            "enhanced_processing_duration_ms",
            "ms",
            "Duration of enhanced processing operations");

        ContentAnalysisDuration = _meter.CreateHistogram<double>(
            "content_analysis_duration_ms",
            "ms",
            "Duration of content analysis operations");
    }

    // Basic methods (existing pattern)
    public void RecordFileProcessed(string fileType, double processingDurationMs, long fileSize)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_type", fileType.ToLowerInvariant())
        };

        FilesProcessed.Add(1, tags);
        FileProcessingDuration.Record(processingDurationMs, tags);
        FileSize.Record(fileSize, tags);
    }

    public void RecordProcessingError(string errorType, string fileType)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("error_type", errorType),
            new("file_type", fileType.ToLowerInvariant())
        };

        ProcessingErrors.Add(1, tags);
    }

    public void IncrementActiveProcessing()
    {
        ActiveProcessingCount.Add(1);
    }

    public void DecrementActiveProcessing()
    {
        ActiveProcessingCount.Add(-1);
    }

    // New detailed methods
    public void RecordDirectoryScan(double scanDurationMs, int filesFound, string folderPath)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("folder_path", folderPath),
            new("files_found", filesFound)
        };

        DirectoryScanDuration.Record(scanDurationMs, tags);
    }

    public void RecordDirectoryEmptying(double emptyingDurationMs, int filesProcessed, string folderPath)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("folder_path", folderPath),
            new("files_processed", filesProcessed)
        };

        DirectoryEmptyingDuration.Record(emptyingDurationMs, tags);
    }

    public void RecordFileRead(double readDurationMs, long fileSizeBytes, string fileExtension)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_extension", fileExtension.ToLowerInvariant())
        };

        FileReadDuration.Record(readDurationMs, tags);
        FileSizeBytes.Record(fileSizeBytes, tags);
    }

    public void RecordFileAnalysis(double analysisDurationMs, string fileType, string fileExtension)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_type", fileType),
            new("file_extension", fileExtension.ToLowerInvariant())
        };

        FileAnalysisDuration.Record(analysisDurationMs, tags);
    }

    public void RecordFilePostProcessing(double postProcessDurationMs, string processingMode, string fileExtension)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("processing_mode", processingMode),
            new("file_extension", fileExtension.ToLowerInvariant())
        };

        FilePostProcessingDuration.Record(postProcessDurationMs, tags);
    }

    public void RecordFileProcessingSuccess(double totalDurationMs, long fileSizeBytes, double throughputBytesPerSecond, string fileType, string processingMode)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_type", fileType),
            new("processing_mode", processingMode)
        };

        FilesProcessedSuccessfully.Add(1, tags);
        TotalBytesProcessed.Add(fileSizeBytes, tags);
        FileThroughputBytesPerSecond.Record(throughputBytesPerSecond, tags);
    }

    public void RecordFileProcessingFailure(string errorType, string fileExtension, string processingMode)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("error_type", errorType),
            new("file_extension", fileExtension.ToLowerInvariant()),
            new("processing_mode", processingMode)
        };

        switch (errorType.ToLowerInvariant())
        {
            case "read":
                FilesFailedToRead.Add(1, tags);
                break;
            case "process":
                FilesFailedToProcess.Add(1, tags);
                break;
            case "post_process":
                FilesFailedPostProcessing.Add(1, tags);
                break;
            default:
                FilesFailedToProcess.Add(1, tags); // Default to process failure
                break;
        }
    }

    public void RecordFileSkipped(string fileExtension, string processingMode)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_extension", fileExtension.ToLowerInvariant()),
            new("processing_mode", processingMode)
        };

        FilesSkippedAlreadyProcessed.Add(1, tags);
    }

    public void IncrementActiveDirectoryScan()
    {
        ActiveDirectoryScanCount.Add(1);
    }

    public void DecrementActiveDirectoryScan()
    {
        ActiveDirectoryScanCount.Add(-1);
    }

    // Enhanced Processing Methods (new)
    public void RecordEnhancedProcessing(double processingDurationMs, string fileType, string fileExtension)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_type", fileType.ToLowerInvariant()),
            new("file_extension", fileExtension.ToLowerInvariant())
        };

        EnhancedProcessingOperations.Add(1, tags);
        EnhancedProcessingDuration.Record(processingDurationMs, tags);
    }

    public void RecordContentAnalysis(double analysisDurationMs, string fileType, int featuresExtracted)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_type", fileType.ToLowerInvariant()),
            new("features_extracted", featuresExtracted)
        };

        ContentAnalysisOperations.Add(1, tags);
        ContentAnalysisDuration.Record(analysisDurationMs, tags);
    }



    public void Dispose()
    {
        if (!_disposed)
        {
            _meter?.Dispose();
            _disposed = true;
        }
    }
}
