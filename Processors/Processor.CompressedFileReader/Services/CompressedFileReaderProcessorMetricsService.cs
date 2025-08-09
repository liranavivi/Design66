using System.Diagnostics.Metrics;

namespace Processor.CompressedFileReader.Services;

/// <summary>
/// Implementation of metrics service for compressed file processing operations.
/// Provides OpenTelemetry-compatible metrics for monitoring processor performance and health.
/// </summary>
public class CompressedFileReaderProcessorMetricsService : ICompressedFileReaderProcessorMetricsService, IDisposable
{
    private readonly Meter _meter;
    private bool _disposed;

    public CompressedFileReaderProcessorMetricsService()
    {
        _meter = new Meter("Processor.CompressedFileReader", "1.0.0");
        InitializeMetrics();
    }

    public Counter<long> CompressedFilesProcessed { get; private set; } = null!;
    public Counter<long> ArchiveEntriesAnalyzed { get; private set; } = null!;
    public Counter<long> SecurityWarningsDetected { get; private set; } = null!;
    public Histogram<double> CompressedFileProcessingDuration { get; private set; } = null!;
    public Histogram<double> ArchiveAnalysisDuration { get; private set; } = null!;
    public Histogram<double> CompressionRatio { get; private set; } = null!;
    public Histogram<long> ArchiveSize { get; private set; } = null!;
    public Histogram<long> UncompressedSize { get; private set; } = null!;
    public Counter<long> ArchiveTypeProcessed { get; private set; } = null!;
    public Counter<long> ProcessingErrors { get; private set; } = null!;
    public UpDownCounter<int> ActiveProcessingCount { get; private set; } = null!;

    // Duration metrics (same as FileReader)
    public Histogram<double> DirectoryScanDuration { get; private set; } = null!;
    public Histogram<double> DirectoryEmptyingDuration { get; private set; } = null!;
    public Histogram<double> FileReadDuration { get; private set; } = null!;
    public Histogram<double> FileAnalysisDuration { get; private set; } = null!;
    public Histogram<double> FilePostProcessingDuration { get; private set; } = null!;

    // Compressed-specific duration metrics (additional)
    public Histogram<double> ArchiveExtractionDuration { get; private set; } = null!;
    public Histogram<double> ExtractedFileProcessingDuration { get; private set; } = null!;

    // Counter metrics (same as FileReader)
    public Counter<long> FilesProcessedSuccessfully { get; private set; } = null!;
    public Counter<long> FilesSkippedAlreadyProcessed { get; private set; } = null!;
    public Counter<long> FilesFailedToRead { get; private set; } = null!;
    public Counter<long> FilesFailedToProcess { get; private set; } = null!;
    public Counter<long> FilesFailedPostProcessing { get; private set; } = null!;

    // Compressed-specific counter metrics (additional)
    public Counter<long> ArchivesProcessedSuccessfully { get; private set; } = null!;
    public Counter<long> ArchivesFailedExtraction { get; private set; } = null!;
    public Counter<long> ExtractedFilesProcessedSuccessfully { get; private set; } = null!;
    public Counter<long> ExtractedFilesFailedProcessing { get; private set; } = null!;
    public Counter<long> ArchiveSecurityWarningsDetected { get; private set; } = null!;

    // Gauge metrics (same as FileReader + compressed-specific)
    public UpDownCounter<int> ActiveDirectoryScanCount { get; private set; } = null!;
    public UpDownCounter<int> ActiveArchiveExtractionCount { get; private set; } = null!;

    // Size/Volume metrics (same as FileReader + compressed-specific)
    public Histogram<long> FileSizeBytes { get; private set; } = null!;
    public Histogram<double> FileThroughputBytesPerSecond { get; private set; } = null!;
    public Counter<long> TotalBytesProcessed { get; private set; } = null!;
    public Histogram<long> ArchiveSizeBytes { get; private set; } = null!;
    public Histogram<long> UncompressedSizeBytes { get; private set; } = null!;
    public Histogram<double> CompressionRatioMeasurements { get; private set; } = null!;
    public Counter<long> TotalExtractedFilesCount { get; private set; } = null!;
    public Counter<long> TotalUncompressedBytesProcessed { get; private set; } = null!;

    private void InitializeMetrics()
    {
        // Basic metrics (existing pattern)
        CompressedFilesProcessed = _meter.CreateCounter<long>(
            "compressed_files_processed_total",
            "files",
            "Total number of compressed files processed");

        ArchiveEntriesAnalyzed = _meter.CreateCounter<long>(
            "archive_entries_analyzed_total",
            "entries",
            "Total number of archive entries analyzed");

        SecurityWarningsDetected = _meter.CreateCounter<long>(
            "security_warnings_detected_total",
            "warnings",
            "Total number of security warnings detected in archives");

        CompressedFileProcessingDuration = _meter.CreateHistogram<double>(
            "compressed_file_processing_duration_ms",
            "ms",
            "Duration of compressed file processing operations");

        ArchiveAnalysisDuration = _meter.CreateHistogram<double>(
            "archive_analysis_duration_ms",
            "ms",
            "Duration of archive analysis operations");

        CompressionRatio = _meter.CreateHistogram<double>(
            "compression_ratio",
            "ratio",
            "Compression ratio of processed archives");

        ArchiveSize = _meter.CreateHistogram<long>(
            "archive_size_bytes",
            "bytes",
            "Size of processed archives in bytes");

        UncompressedSize = _meter.CreateHistogram<long>(
            "uncompressed_size_bytes",
            "bytes",
            "Uncompressed size of processed archives in bytes");

        ArchiveTypeProcessed = _meter.CreateCounter<long>(
            "archive_type_processed_total",
            "archives",
            "Total number of archives processed by type");

        ProcessingErrors = _meter.CreateCounter<long>(
            "processing_errors_total",
            "errors",
            "Total number of processing errors by type");

        ActiveProcessingCount = _meter.CreateUpDownCounter<int>(
            "active_processing_count",
            "files",
            "Current number of files being processed");

        // Duration metrics (same as FileReader)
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

        // Compressed-specific duration metrics (additional)
        ArchiveExtractionDuration = _meter.CreateHistogram<double>(
            "archive_extraction_duration_ms",
            "ms",
            "Duration of archive extraction operations");

        ExtractedFileProcessingDuration = _meter.CreateHistogram<double>(
            "extracted_file_processing_duration_ms",
            "ms",
            "Duration of individual extracted file processing");

        // Counter metrics (same as FileReader)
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

        // Compressed-specific counter metrics (additional)
        ArchivesProcessedSuccessfully = _meter.CreateCounter<long>(
            "archives_processed_successfully_total",
            "archives",
            "Total number of archives processed successfully");

        ArchivesFailedExtraction = _meter.CreateCounter<long>(
            "archives_failed_extraction_total",
            "archives",
            "Total number of archives that failed extraction");

        ExtractedFilesProcessedSuccessfully = _meter.CreateCounter<long>(
            "extracted_files_processed_successfully_total",
            "files",
            "Total number of extracted files processed successfully");

        ExtractedFilesFailedProcessing = _meter.CreateCounter<long>(
            "extracted_files_failed_processing_total",
            "files",
            "Total number of extracted files that failed processing");

        ArchiveSecurityWarningsDetected = _meter.CreateCounter<long>(
            "archive_security_warnings_detected_total",
            "warnings",
            "Total number of security warnings detected in archives");

        // Gauge metrics (same as FileReader + compressed-specific)
        ActiveDirectoryScanCount = _meter.CreateUpDownCounter<int>(
            "active_directory_scan_count",
            "scans",
            "Current number of directory scans in progress");

        ActiveArchiveExtractionCount = _meter.CreateUpDownCounter<int>(
            "active_archive_extraction_count",
            "extractions",
            "Current number of archive extractions in progress");

        // Size/Volume metrics (same as FileReader + compressed-specific)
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

        ArchiveSizeBytes = _meter.CreateHistogram<long>(
            "archive_size_bytes",
            "bytes",
            "Distribution of archive sizes in bytes");

        UncompressedSizeBytes = _meter.CreateHistogram<long>(
            "uncompressed_size_bytes",
            "bytes",
            "Distribution of uncompressed archive sizes in bytes");

        CompressionRatioMeasurements = _meter.CreateHistogram<double>(
            "compression_ratio_measurements",
            "ratio",
            "Compression ratio measurements for archives");

        TotalExtractedFilesCount = _meter.CreateCounter<long>(
            "total_extracted_files_count",
            "files",
            "Total number of files extracted from archives");

        TotalUncompressedBytesProcessed = _meter.CreateCounter<long>(
            "total_uncompressed_bytes_processed",
            "bytes",
            "Total uncompressed bytes processed from archives");
    }

    // Basic methods (existing pattern)
    public void RecordCompressedFileProcessed(
        string archiveType,
        double processingDurationMs,
        long archiveSize,
        long uncompressedSize,
        double compressionRatio,
        int entryCount,
        int securityWarningCount)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("archive_type", archiveType.ToLowerInvariant())
        };

        CompressedFilesProcessed.Add(1, tags);
        CompressedFileProcessingDuration.Record(processingDurationMs, tags);
        ArchiveSize.Record(archiveSize, tags);
        UncompressedSize.Record(uncompressedSize, tags);
        CompressionRatio.Record(compressionRatio, tags);
        ArchiveEntriesAnalyzed.Add(entryCount, tags);
        ArchiveTypeProcessed.Add(1, tags);

        if (securityWarningCount > 0)
        {
            SecurityWarningsDetected.Add(securityWarningCount, tags);
        }
    }

    public void RecordArchiveAnalysis(string archiveType, double analysisDurationMs, int entryCount)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("archive_type", archiveType.ToLowerInvariant())
        };

        ArchiveAnalysisDuration.Record(analysisDurationMs, tags);
        ArchiveEntriesAnalyzed.Add(entryCount, tags);
    }

    public void RecordProcessingError(string errorType, string archiveType)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("error_type", errorType),
            new("archive_type", archiveType.ToLowerInvariant())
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

    // New detailed methods (same as FileReader + compressed-specific)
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

    public void RecordArchiveExtraction(double extractionDurationMs, string archiveType, int extractedFileCount, long archiveSize, long uncompressedSize, double compressionRatio)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("archive_type", archiveType.ToLowerInvariant())
        };

        ArchiveExtractionDuration.Record(extractionDurationMs, tags);
        ArchiveSizeBytes.Record(archiveSize, tags);
        UncompressedSizeBytes.Record(uncompressedSize, tags);
        CompressionRatioMeasurements.Record(compressionRatio, tags);
        TotalExtractedFilesCount.Add(extractedFileCount, tags);
        TotalUncompressedBytesProcessed.Add(uncompressedSize, tags);
    }

    public void RecordExtractedFileProcessing(double processingDurationMs, string fileType, long fileSizeBytes, string archiveType)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("file_type", fileType),
            new("archive_type", archiveType.ToLowerInvariant())
        };

        ExtractedFileProcessingDuration.Record(processingDurationMs, tags);
        FileSizeBytes.Record(fileSizeBytes, tags);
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

    public void RecordArchiveProcessingSuccess(double totalDurationMs, long archiveSize, long uncompressedSize, int extractedFileCount, string archiveType, string processingMode)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("archive_type", archiveType.ToLowerInvariant()),
            new("processing_mode", processingMode)
        };

        ArchivesProcessedSuccessfully.Add(1, tags);
        ExtractedFilesProcessedSuccessfully.Add(extractedFileCount, tags);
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
            case "extract":
                ExtractedFilesFailedProcessing.Add(1, tags);
                break;
            default:
                FilesFailedToProcess.Add(1, tags); // Default to process failure
                break;
        }
    }

    public void RecordArchiveProcessingFailure(string errorType, string archiveType, string processingMode)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("error_type", errorType),
            new("archive_type", archiveType.ToLowerInvariant()),
            new("processing_mode", processingMode)
        };

        switch (errorType.ToLowerInvariant())
        {
            case "read":
                FilesFailedToRead.Add(1, tags);
                break;
            case "extract":
                ArchivesFailedExtraction.Add(1, tags);
                break;
            case "security":
                ArchiveSecurityWarningsDetected.Add(1, tags);
                break;
            default:
                FilesFailedToProcess.Add(1, tags);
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

    public void RecordArchiveSecurityWarnings(int warningCount, string archiveType, string[] warningTypes)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("archive_type", archiveType.ToLowerInvariant()),
            new("warning_types", string.Join(",", warningTypes))
        };

        ArchiveSecurityWarningsDetected.Add(warningCount, tags);
    }

    public void IncrementActiveDirectoryScan()
    {
        ActiveDirectoryScanCount.Add(1);
    }

    public void DecrementActiveDirectoryScan()
    {
        ActiveDirectoryScanCount.Add(-1);
    }

    public void IncrementActiveArchiveExtraction()
    {
        ActiveArchiveExtractionCount.Add(1);
    }

    public void DecrementActiveArchiveExtraction()
    {
        ActiveArchiveExtractionCount.Add(-1);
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
