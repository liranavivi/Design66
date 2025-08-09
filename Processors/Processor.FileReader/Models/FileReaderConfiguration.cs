using Shared.Processor.Interfaces;
using Shared.Processor.Models;

namespace Processor.FileReader.Models;

/// <summary>
/// Configuration extracted from AddressEntity for file reading operations
/// </summary>
public class FileReaderConfiguration : IFileProcessingConfiguration
{
    // ========================================
    // 1. DISCOVERY CONFIGURATION
    // ========================================
    public string FolderPath { get; set; } = string.Empty;
    public string SearchPattern { get; set; } = "*.*";

    // ========================================
    // 2. FILTERING CONFIGURATION
    // ========================================
    public long MinFileSize { get; set; } = 0; // Filter in ProcessFileAsync on consume
    public long MaxFileSize { get; set; } = 50 * 1024 * 1024; // 50MB - Filter in ProcessFileAsync on consume

    // ========================================
    // 3. PROCESSING CONFIGURATION
    // ========================================
    public FileProcessingMode ProcessingMode { get; set; } = FileProcessingMode.LeaveUnchanged;
    public string ProcessedExtension { get; set; } = ".processed";
    public string BackupFolder { get; set; } = string.Empty;
    public bool EncodeContentToBase64 { get; set; } = false; // Encode file content to Base64

    // ========================================
    // 4. PERFORMANCE CONFIGURATION
    // ========================================
    public int MaxFilesToProcess { get; set; } = 100; // Number of files to enumerate

    // ========================================
    // 5. BACKUP CONFIGURATION
    // ========================================
    public string TimestampFormat { get; set; } = "yyyyMMdd_HHmmss";
}
