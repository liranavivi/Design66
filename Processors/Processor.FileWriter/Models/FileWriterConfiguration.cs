using Shared.Processor.Interfaces;
using Shared.Processor.Models;

namespace Processor.FileWriter.Models;

/// <summary>
/// Configuration extracted from AddressEntity for file writing operations
/// </summary>
public class FileWriterConfiguration : IFileProcessingConfiguration
{
    // ========================================
    // 1. OUTPUT CONFIGURATION
    // ========================================
    public string FolderPath { get; set; } = string.Empty;

    // ========================================
    // 2. FILE CREATION CONFIGURATION
    // ========================================
    public long MinContentSize { get; set; } = 0;
    public long MaxContentSize { get; set; } = long.MaxValue;

    // ========================================
    // 3. PROCESSING CONFIGURATION
    // ========================================
    public FileProcessingMode ProcessingMode { get; set; } = FileProcessingMode.LeaveUnchanged;
    public string ProcessedExtension { get; set; } = ".written";
    public string BackupFolder { get; set; } = string.Empty;
    public bool DecodeContentFromBase64 { get; set; } = false;

    // ========================================
    // 4. FILE WRITING SPECIFIC CONFIGURATION
    // ========================================
    public string TimestampFormat { get; set; } = "yyyyMMdd_HHmmss";
}
