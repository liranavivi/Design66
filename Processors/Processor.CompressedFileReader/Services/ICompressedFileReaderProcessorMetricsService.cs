using System.Diagnostics.Metrics;

namespace Processor.CompressedFileReader.Services;

/// <summary>
/// Service for collecting and exposing metrics specific to compressed file processing operations.
/// Provides OpenTelemetry-compatible metrics for monitoring processor performance and health.
/// </summary>
public interface ICompressedFileReaderProcessorMetricsService
{
    /// <summary>
    /// Counter for total number of compressed files processed
    /// </summary>
    Counter<long> CompressedFilesProcessed { get; }

    /// <summary>
    /// Counter for total number of archive entries analyzed
    /// </summary>
    Counter<long> ArchiveEntriesAnalyzed { get; }

    /// <summary>
    /// Counter for security warnings detected in archives
    /// </summary>
    Counter<long> SecurityWarningsDetected { get; }

    /// <summary>
    /// Histogram for compressed file processing duration in milliseconds
    /// </summary>
    Histogram<double> CompressedFileProcessingDuration { get; }

    /// <summary>
    /// Histogram for archive analysis duration in milliseconds
    /// </summary>
    Histogram<double> ArchiveAnalysisDuration { get; }

    /// <summary>
    /// Histogram for compression ratio measurements
    /// </summary>
    Histogram<double> CompressionRatio { get; }

    /// <summary>
    /// Histogram for archive size measurements in bytes
    /// </summary>
    Histogram<long> ArchiveSize { get; }

    /// <summary>
    /// Histogram for uncompressed size measurements in bytes
    /// </summary>
    Histogram<long> UncompressedSize { get; }

    /// <summary>
    /// Counter for different archive types processed
    /// </summary>
    Counter<long> ArchiveTypeProcessed { get; }

    /// <summary>
    /// Counter for processing errors by type
    /// </summary>
    Counter<long> ProcessingErrors { get; }

    /// <summary>
    /// Gauge for current number of files being processed
    /// </summary>
    UpDownCounter<int> ActiveProcessingCount { get; }

    /// <summary>
    /// Records a compressed file processing operation
    /// </summary>
    /// <param name="archiveType">Type of archive (ZIP, RAR, etc.)</param>
    /// <param name="processingDurationMs">Processing duration in milliseconds</param>
    /// <param name="archiveSize">Size of the archive in bytes</param>
    /// <param name="uncompressedSize">Uncompressed size in bytes</param>
    /// <param name="compressionRatio">Compression ratio (0.0 to 1.0)</param>
    /// <param name="entryCount">Number of entries in the archive</param>
    /// <param name="securityWarningCount">Number of security warnings detected</param>
    void RecordCompressedFileProcessed(
        string archiveType,
        double processingDurationMs,
        long archiveSize,
        long uncompressedSize,
        double compressionRatio,
        int entryCount,
        int securityWarningCount);

    /// <summary>
    /// Records an archive analysis operation
    /// </summary>
    /// <param name="archiveType">Type of archive</param>
    /// <param name="analysisDurationMs">Analysis duration in milliseconds</param>
    /// <param name="entryCount">Number of entries analyzed</param>
    void RecordArchiveAnalysis(string archiveType, double analysisDurationMs, int entryCount);

    /// <summary>
    /// Records a processing error
    /// </summary>
    /// <param name="errorType">Type of error (FileNotFound, AccessDenied, etc.)</param>
    /// <param name="archiveType">Type of archive being processed</param>
    void RecordProcessingError(string errorType, string archiveType);

    /// <summary>
    /// Increments the active processing count
    /// </summary>
    void IncrementActiveProcessing();

    /// <summary>
    /// Decrements the active processing count
    /// </summary>
    void DecrementActiveProcessing();

    // Duration Metrics (same as FileReader)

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

    // Compressed-specific Duration Metrics (additional)

    /// <summary>
    /// Histogram for archive extraction duration in milliseconds
    /// </summary>
    Histogram<double> ArchiveExtractionDuration { get; }

    /// <summary>
    /// Histogram for individual extracted file processing duration in milliseconds
    /// </summary>
    Histogram<double> ExtractedFileProcessingDuration { get; }

    // Counter Metrics (same as FileReader)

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

    // Compressed-specific Counter Metrics (additional)

    /// <summary>
    /// Counter for archives processed successfully
    /// </summary>
    Counter<long> ArchivesProcessedSuccessfully { get; }

    /// <summary>
    /// Counter for archives that failed extraction
    /// </summary>
    Counter<long> ArchivesFailedExtraction { get; }

    /// <summary>
    /// Counter for extracted files processed successfully
    /// </summary>
    Counter<long> ExtractedFilesProcessedSuccessfully { get; }

    /// <summary>
    /// Counter for extracted files that failed processing
    /// </summary>
    Counter<long> ExtractedFilesFailedProcessing { get; }

    /// <summary>
    /// Counter for security warnings detected in archives
    /// </summary>
    Counter<long> ArchiveSecurityWarningsDetected { get; }

    // Gauge Metrics (same as FileReader + compressed-specific)

    /// <summary>
    /// UpDownCounter for active directory scan count
    /// </summary>
    UpDownCounter<int> ActiveDirectoryScanCount { get; }

    /// <summary>
    /// UpDownCounter for active archive extraction count
    /// </summary>
    UpDownCounter<int> ActiveArchiveExtractionCount { get; }

    // Size/Volume Metrics (same as FileReader + compressed-specific)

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
    /// Histogram for archive size distribution in bytes
    /// </summary>
    Histogram<long> ArchiveSizeBytes { get; }

    /// <summary>
    /// Histogram for uncompressed archive size distribution in bytes
    /// </summary>
    Histogram<long> UncompressedSizeBytes { get; }

    /// <summary>
    /// Histogram for compression ratio measurements
    /// </summary>
    Histogram<double> CompressionRatioMeasurements { get; }

    /// <summary>
    /// Counter for total extracted files count
    /// </summary>
    Counter<long> TotalExtractedFilesCount { get; }

    /// <summary>
    /// Counter for total uncompressed bytes processed
    /// </summary>
    Counter<long> TotalUncompressedBytesProcessed { get; }

    // Recording Methods (same as FileReader + compressed-specific)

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
    /// Records an archive extraction operation
    /// </summary>
    /// <param name="extractionDurationMs">Extraction duration in milliseconds</param>
    /// <param name="archiveType">Type of archive (ZIP, GZIP, etc.)</param>
    /// <param name="extractedFileCount">Number of files extracted</param>
    /// <param name="archiveSize">Size of archive in bytes</param>
    /// <param name="uncompressedSize">Uncompressed size in bytes</param>
    /// <param name="compressionRatio">Compression ratio</param>
    void RecordArchiveExtraction(double extractionDurationMs, string archiveType, int extractedFileCount, long archiveSize, long uncompressedSize, double compressionRatio);

    /// <summary>
    /// Records an extracted file processing operation
    /// </summary>
    /// <param name="processingDurationMs">Processing duration in milliseconds</param>
    /// <param name="fileType">Type of extracted file</param>
    /// <param name="fileSizeBytes">Size of extracted file</param>
    /// <param name="archiveType">Type of parent archive</param>
    void RecordExtractedFileProcessing(double processingDurationMs, string fileType, long fileSizeBytes, string archiveType);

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
    /// Records a successful archive processing operation
    /// </summary>
    /// <param name="totalDurationMs">Total processing duration in milliseconds</param>
    /// <param name="archiveSize">Archive size in bytes</param>
    /// <param name="uncompressedSize">Uncompressed size in bytes</param>
    /// <param name="extractedFileCount">Number of files extracted</param>
    /// <param name="archiveType">Type of archive</param>
    /// <param name="processingMode">Processing mode used</param>
    void RecordArchiveProcessingSuccess(double totalDurationMs, long archiveSize, long uncompressedSize, int extractedFileCount, string archiveType, string processingMode);

    /// <summary>
    /// Records a file processing failure
    /// </summary>
    /// <param name="errorType">Type of error (read|process|post_process|extract)</param>
    /// <param name="fileExtension">File extension</param>
    /// <param name="processingMode">Processing mode attempted</param>
    void RecordFileProcessingFailure(string errorType, string fileExtension, string processingMode);

    /// <summary>
    /// Records an archive processing failure
    /// </summary>
    /// <param name="errorType">Type of error (read|extract|security)</param>
    /// <param name="archiveType">Type of archive</param>
    /// <param name="processingMode">Processing mode attempted</param>
    void RecordArchiveProcessingFailure(string errorType, string archiveType, string processingMode);

    /// <summary>
    /// Records a skipped file
    /// </summary>
    /// <param name="fileExtension">File extension</param>
    /// <param name="processingMode">Processing mode</param>
    void RecordFileSkipped(string fileExtension, string processingMode);

    /// <summary>
    /// Records security warnings detected in an archive
    /// </summary>
    /// <param name="warningCount">Number of warnings detected</param>
    /// <param name="archiveType">Type of archive</param>
    /// <param name="warningTypes">Types of warnings detected</param>
    void RecordArchiveSecurityWarnings(int warningCount, string archiveType, string[] warningTypes);

    /// <summary>
    /// Increments the active directory scan count
    /// </summary>
    void IncrementActiveDirectoryScan();

    /// <summary>
    /// Decrements the active directory scan count
    /// </summary>
    void DecrementActiveDirectoryScan();

    /// <summary>
    /// Increments the active archive extraction count
    /// </summary>
    void IncrementActiveArchiveExtraction();

    /// <summary>
    /// Decrements the active archive extraction count
    /// </summary>
    void DecrementActiveArchiveExtraction();
}
