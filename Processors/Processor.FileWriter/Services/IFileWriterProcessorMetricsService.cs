using System.Diagnostics.Metrics;

namespace Processor.FileWriter.Services;

/// <summary>
/// Service for collecting and exposing metrics specific to file writing operations.
/// Provides OpenTelemetry-compatible metrics for monitoring processor performance and health.
/// </summary>
public interface IFileWriterProcessorMetricsService
{
    /// <summary>
    /// Counter for total number of files written
    /// </summary>
    Counter<long> FilesWritten { get; }

    /// <summary>
    /// Histogram for file writing duration in milliseconds
    /// </summary>
    Histogram<double> FileWritingDuration { get; }

    /// <summary>
    /// Histogram for file size measurements in bytes
    /// </summary>
    Histogram<long> FileSize { get; }

    /// <summary>
    /// Counter for writing errors by type
    /// </summary>
    Counter<long> WritingErrors { get; }

    /// <summary>
    /// Gauge for current number of files being written
    /// </summary>
    UpDownCounter<int> ActiveWritingCount { get; }

    /// <summary>
    /// Records a file writing operation
    /// </summary>
    /// <param name="fileType">Type of file (PDF, DOCX, etc.)</param>
    /// <param name="writingDurationMs">Writing duration in milliseconds</param>
    /// <param name="fileSize">Size of the file in bytes</param>
    void RecordFileWritten(string fileType, double writingDurationMs, long fileSize);

    /// <summary>
    /// Records a writing error
    /// </summary>
    /// <param name="errorType">Type of error (DirectoryNotFound, AccessDenied, etc.)</param>
    /// <param name="fileType">Type of file being written</param>
    void RecordWritingError(string errorType, string fileType);

    /// <summary>
    /// Increments the active writing count
    /// </summary>
    void IncrementActiveWriting();

    /// <summary>
    /// Decrements the active writing count
    /// </summary>
    void DecrementActiveWriting();

    // Duration Metrics (Histograms)

    /// <summary>
    /// Histogram for directory creation duration in milliseconds
    /// </summary>
    Histogram<double> DirectoryCreationDuration { get; }

    /// <summary>
    /// Histogram for content validation duration in milliseconds
    /// </summary>
    Histogram<double> ContentValidationDuration { get; }

    /// <summary>
    /// Histogram for individual file write duration in milliseconds
    /// </summary>
    Histogram<double> FileWriteDuration { get; }

    /// <summary>
    /// Histogram for file metadata processing duration in milliseconds
    /// </summary>
    Histogram<double> FileMetadataProcessingDuration { get; }

    /// <summary>
    /// Histogram for file post-processing duration in milliseconds (validation, backup)
    /// </summary>
    Histogram<double> FilePostProcessingDuration { get; }

    /// <summary>
    /// Counter for files written successfully
    /// </summary>
    Counter<long> FilesWrittenSuccessfully { get; }

    /// <summary>
    /// Counter for files skipped (already exists)
    /// </summary>
    Counter<long> FilesSkippedAlreadyExists { get; }

    /// <summary>
    /// Counter for files that failed to write
    /// </summary>
    Counter<long> FilesFailedToWrite { get; }

    /// <summary>
    /// Counter for files that failed during validation
    /// </summary>
    Counter<long> FilesFailedValidation { get; }

    /// <summary>
    /// Counter for files that failed during post-processing
    /// </summary>
    Counter<long> FilesFailedPostProcessing { get; }

    /// <summary>
    /// UpDownCounter for active directory creation count
    /// </summary>
    UpDownCounter<int> ActiveDirectoryCreationCount { get; }

    /// <summary>
    /// Histogram for file size distribution in bytes
    /// </summary>
    Histogram<long> FileSizeBytes { get; }

    /// <summary>
    /// Histogram for file writing throughput in bytes per second
    /// </summary>
    Histogram<double> FileThroughputBytesPerSecond { get; }

    /// <summary>
    /// Counter for total bytes written
    /// </summary>
    Counter<long> TotalBytesWritten { get; }

    /// <summary>
    /// Records a directory creation operation
    /// </summary>
    /// <param name="creationDurationMs">Creation duration in milliseconds</param>
    /// <param name="directoryPath">Path that was created</param>
    void RecordDirectoryCreation(double creationDurationMs, string directoryPath);

    /// <summary>
    /// Records a content validation operation
    /// </summary>
    /// <param name="validationDurationMs">Validation duration in milliseconds</param>
    /// <param name="contentSize">Size of content validated</param>
    /// <param name="fileExtension">File extension</param>
    void RecordContentValidation(double validationDurationMs, long contentSize, string fileExtension);

    /// <summary>
    /// Records a file write operation
    /// </summary>
    /// <param name="writeDurationMs">Write duration in milliseconds</param>
    /// <param name="fileSizeBytes">Size of file written</param>
    /// <param name="fileExtension">File extension</param>
    void RecordFileWrite(double writeDurationMs, long fileSizeBytes, string fileExtension);

    /// <summary>
    /// Records a file metadata processing operation
    /// </summary>
    /// <param name="processingDurationMs">Processing duration in milliseconds</param>
    /// <param name="fileType">File type being processed</param>
    /// <param name="fileExtension">File extension</param>
    void RecordFileMetadataProcessing(double processingDurationMs, string fileType, string fileExtension);

    /// <summary>
    /// Records a file post-processing operation
    /// </summary>
    /// <param name="postProcessDurationMs">Post-processing duration in milliseconds</param>
    /// <param name="processingMode">Processing mode used</param>
    /// <param name="fileExtension">File extension</param>
    void RecordFilePostProcessing(double postProcessDurationMs, string processingMode, string fileExtension);

    /// <summary>
    /// Records a successful file writing operation
    /// </summary>
    /// <param name="totalDurationMs">Total writing duration in milliseconds</param>
    /// <param name="fileSizeBytes">File size in bytes</param>
    /// <param name="throughputBytesPerSecond">Writing throughput</param>
    /// <param name="fileType">File type</param>
    /// <param name="processingMode">Processing mode used</param>
    void RecordFileWritingSuccess(double totalDurationMs, long fileSizeBytes, double throughputBytesPerSecond, string fileType, string processingMode);

    /// <summary>
    /// Records a file writing failure
    /// </summary>
    /// <param name="errorType">Type of error (write|validate|post_process)</param>
    /// <param name="fileExtension">File extension</param>
    /// <param name="processingMode">Processing mode attempted</param>
    void RecordFileWritingFailure(string errorType, string fileExtension, string processingMode);

    /// <summary>
    /// Records a skipped file
    /// </summary>
    /// <param name="fileExtension">File extension</param>
    /// <param name="processingMode">Processing mode</param>
    void RecordFileSkipped(string fileExtension, string processingMode);

    /// <summary>
    /// Increments the active directory creation count
    /// </summary>
    void IncrementActiveDirectoryCreation();

    /// <summary>
    /// Decrements the active directory creation count
    /// </summary>
    void DecrementActiveDirectoryCreation();

    // Enhanced Processing Metrics (for individual file processing features)

    /// <summary>
    /// Counter for enhanced processing operations performed
    /// </summary>
    Counter<long> EnhancedProcessingOperations { get; }

    /// <summary>
    /// Counter for content reconstruction operations performed
    /// </summary>
    Counter<long> ContentReconstructionOperations { get; }

    /// <summary>
    /// Histogram for enhanced processing duration in milliseconds
    /// </summary>
    Histogram<double> EnhancedProcessingDuration { get; }

    /// <summary>
    /// Histogram for content reconstruction duration in milliseconds
    /// </summary>
    Histogram<double> ContentReconstructionDuration { get; }

    /// <summary>
    /// Records an enhanced processing operation
    /// </summary>
    /// <param name="processingDurationMs">Processing duration in milliseconds</param>
    /// <param name="fileType">File type processed</param>
    /// <param name="fileExtension">File extension</param>
    void RecordEnhancedProcessing(double processingDurationMs, string fileType, string fileExtension);

    /// <summary>
    /// Records a content reconstruction operation
    /// </summary>
    /// <param name="reconstructionDurationMs">Reconstruction duration in milliseconds</param>
    /// <param name="fileType">File type reconstructed</param>
    /// <param name="contentSize">Size of content reconstructed</param>
    void RecordContentReconstruction(double reconstructionDurationMs, string fileType, long contentSize);
}
