using Shared.Processor.Interfaces;
using Shared.Processor.Models;

namespace Processor.CompressedFileWriter.Models;

/// <summary>
/// Configuration extracted from AddressEntity for compressed file writing operations
/// </summary>
public class CompressedFileWriterConfiguration : IFileProcessingConfiguration
{
    // ========================================
    // 1. OUTPUT CONFIGURATION
    // ========================================
    public string FolderPath { get; set; } = string.Empty;

    // ========================================
    // 2. EXTRACTED FILE SIZE CONFIGURATION
    // ========================================
    public long MinExtractedContentSize { get; set; } = 0; // Filter for each extracted file content
    public long MaxExtractedContentSize { get; set; } = long.MaxValue; // Filter for each extracted file content

    // ========================================
    // 3. CONTENT PROCESSING CONFIGURATION
    // ========================================
    public bool DecodeContentFromBase64 { get; set; } = true; // Always decode from CompressedFileReaderProcessor

    // ========================================
    // 4. FILE PROCESSING CONFIGURATION
    // ========================================
    public FileProcessingMode ProcessingMode { get; set; } = FileProcessingMode.LeaveUnchanged;
    public string ProcessedExtension { get; set; } = ".written";
    public string BackupFolder { get; set; } = string.Empty;

    // ========================================
    // 5. NAMING CONFIGURATION
    // ========================================
    public string TimestampFormat { get; set; } = "yyyyMMdd_HHmmss";
}
