using System.Diagnostics.Metrics;

namespace Processor.FileReader.Services;

/// <summary>
/// Service for collecting and exposing metrics specific to file processing operations.
/// Provides OpenTelemetry-compatible metrics for monitoring processor performance and health.
/// </summary>
public interface IFileReaderProcessorMetricsService
{
    /// <summary>
    /// Counter for total number of files processed
    /// </summary>
    Counter<long> FilesProcessed { get; }

    /// <summary>
    /// Histogram for file processing duration in milliseconds
    /// </summary>
    Histogram<double> FileProcessingDuration { get; }

    /// <summary>
    /// Histogram for file size measurements in bytes
    /// </summary>
    Histogram<long> FileSize { get; }

    /// <summary>
    /// Counter for processing errors by type
    /// </summary>
    Counter<long> ProcessingErrors { get; }

    /// <summary>
    /// Gauge for current number of files being processed
    /// </summary>
    UpDownCounter<int> ActiveProcessingCount { get; }

    /// <summary>
    /// Records a file processing operation
    /// </summary>
    /// <param name="fileType">Type of file (PDF, DOCX, etc.)</param>
    /// <param name="processingDurationMs">Processing duration in milliseconds</param>
    /// <param name="fileSize">Size of the file in bytes</param>
    void RecordFileProcessed(string fileType, double processingDurationMs, long fileSize);

    /// <summary>
    /// Records a processing error
    /// </summary>
    /// <param name="errorType">Type of error (FileNotFound, AccessDenied, etc.)</param>
    /// <param name="fileType">Type of file being processed</param>
    void RecordProcessingError(string errorType, string fileType);

    /// <summary>
    /// Increments the active processing count
    /// </summary>
    void IncrementActiveProcessing();

    /// <summary>
    /// Decrements the active processing count
    /// </summary>
    void DecrementActiveProcessing();

    // Duration Metrics (Histograms)

    /// <summary>
    /// Histogram for directory scanning duration in milliseconds
    /// </summary>
    Histogram<double> DirectoryScanDuration { get; }

    /// <summary>
    /// Histogram for directory emptying duration in milliseconds
    /// </summary>
    Histogram<double> DirectoryEmptyingDuration { get; }

    /// <summary>
    /// Histogram for individual file read duration in milliseconds
    /// </summary>
    Histogram<double> FileReadDuration { get; }

    /// <summary>
    /// Histogram for file analysis duration in milliseconds (MIME detection, metadata extraction)
    /// </summary>
    Histogram<double> FileAnalysisDuration { get; }

    /// <summary>
    /// Histogram for file post-processing duration in milliseconds (move/delete/rename)
    /// </summary>
    Histogram<double> FilePostProcessingDuration { get; }

    /// <summary>
    /// Counter for files processed successfully
    /// </summary>
    Counter<long> FilesProcessedSuccessfully { get; }

    /// <summary>
    /// Counter for files skipped (already processed)
    /// </summary>
    Counter<long> FilesSkippedAlreadyProcessed { get; }

    /// <summary>
    /// Counter for files that failed to read
    /// </summary>
    Counter<long> FilesFailedToRead { get; }

    /// <summary>
    /// Counter for files that failed during processing
    /// </summary>
    Counter<long> FilesFailedToProcess { get; }

    /// <summary>
    /// Counter for files that failed during post-processing
    /// </summary>
    Counter<long> FilesFailedPostProcessing { get; }

    /// <summary>
    /// UpDownCounter for active directory scan count
    /// </summary>
    UpDownCounter<int> ActiveDirectoryScanCount { get; }

    /// <summary>
    /// Histogram for file size distribution in bytes
    /// </summary>
    Histogram<long> FileSizeBytes { get; }

    /// <summary>
    /// Histogram for file processing throughput in bytes per second
    /// </summary>
    Histogram<double> FileThroughputBytesPerSecond { get; }

    /// <summary>
    /// Counter for total bytes processed
    /// </summary>
    Counter<long> TotalBytesProcessed { get; }

    /// <summary>
    /// Records a directory scan operation
    /// </summary>
    /// <param name="scanDurationMs">Scan duration in milliseconds</param>
    /// <param name="filesFound">Number of files discovered</param>
    /// <param name="folderPath">Path that was scanned</param>
    void RecordDirectoryScan(double scanDurationMs, int filesFound, string folderPath);

    /// <summary>
    /// Records a directory emptying operation
    /// </summary>
    /// <param name="emptyingDurationMs">Emptying duration in milliseconds</param>
    /// <param name="filesProcessed">Number of files processed</param>
    /// <param name="folderPath">Path that was emptied</param>
    void RecordDirectoryEmptying(double emptyingDurationMs, int filesProcessed, string folderPath);

    /// <summary>
    /// Records a file read operation
    /// </summary>
    /// <param name="readDurationMs">Read duration in milliseconds</param>
    /// <param name="fileSizeBytes">Size of file read</param>
    /// <param name="fileExtension">File extension</param>
    void RecordFileRead(double readDurationMs, long fileSizeBytes, string fileExtension);

    /// <summary>
    /// Records a file analysis operation
    /// </summary>
    /// <param name="analysisDurationMs">Analysis duration in milliseconds</param>
    /// <param name="fileType">Detected file type</param>
    /// <param name="fileExtension">File extension</param>
    void RecordFileAnalysis(double analysisDurationMs, string fileType, string fileExtension);

    /// <summary>
    /// Records a file post-processing operation
    /// </summary>
    /// <param name="postProcessDurationMs">Post-processing duration in milliseconds</param>
    /// <param name="processingMode">Processing mode used</param>
    /// <param name="fileExtension">File extension</param>
    void RecordFilePostProcessing(double postProcessDurationMs, string processingMode, string fileExtension);

    /// <summary>
    /// Records a successful file processing operation
    /// </summary>
    /// <param name="totalDurationMs">Total processing duration in milliseconds</param>
    /// <param name="fileSizeBytes">File size in bytes</param>
    /// <param name="throughputBytesPerSecond">Processing throughput</param>
    /// <param name="fileType">File type</param>
    /// <param name="processingMode">Processing mode used</param>
    void RecordFileProcessingSuccess(double totalDurationMs, long fileSizeBytes, double throughputBytesPerSecond, string fileType, string processingMode);

    /// <summary>
    /// Records a file processing failure
    /// </summary>
    /// <param name="errorType">Type of error (read|process|post_process)</param>
    /// <param name="fileExtension">File extension</param>
    /// <param name="processingMode">Processing mode attempted</param>
    void RecordFileProcessingFailure(string errorType, string fileExtension, string processingMode);

    /// <summary>
    /// Records a skipped file
    /// </summary>
    /// <param name="fileExtension">File extension</param>
    /// <param name="processingMode">Processing mode</param>
    void RecordFileSkipped(string fileExtension, string processingMode);

    /// <summary>
    /// Increments the active directory scan count
    /// </summary>
    void IncrementActiveDirectoryScan();

    /// <summary>
    /// Decrements the active directory scan count
    /// </summary>
    void DecrementActiveDirectoryScan();

    // Enhanced Processing Metrics (for individual file processing features)

    /// <summary>
    /// Counter for enhanced processing operations performed
    /// </summary>
    Counter<long> EnhancedProcessingOperations { get; }

    /// <summary>
    /// Counter for content analysis operations performed
    /// </summary>
    Counter<long> ContentAnalysisOperations { get; }



    /// <summary>
    /// Histogram for enhanced processing duration in milliseconds
    /// </summary>
    Histogram<double> EnhancedProcessingDuration { get; }

    /// <summary>
    /// Histogram for content analysis duration in milliseconds
    /// </summary>
    Histogram<double> ContentAnalysisDuration { get; }



    /// <summary>
    /// Records an enhanced processing operation
    /// </summary>
    /// <param name="processingDurationMs">Processing duration in milliseconds</param>
    /// <param name="fileType">File type processed</param>
    /// <param name="fileExtension">File extension</param>
    void RecordEnhancedProcessing(double processingDurationMs, string fileType, string fileExtension);

    /// <summary>
    /// Records a content analysis operation
    /// </summary>
    /// <param name="analysisDurationMs">Analysis duration in milliseconds</param>
    /// <param name="fileType">File type analyzed</param>
    /// <param name="featuresExtracted">Number of features extracted</param>
    void RecordContentAnalysis(double analysisDurationMs, string fileType, int featuresExtracted);


}
