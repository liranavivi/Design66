namespace Processor.CompressedFileReader.Models;

/// <summary>
/// Compressed file metadata and content information
/// </summary>
public class CompressedFileInfo
{
    // Basic file info (same pattern as FileInfo)
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }
    public string FileExtension { get; set; } = string.Empty;
    public string DetectedMimeType { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string ContentHash { get; set; } = string.Empty;
    
    // Compressed-specific info (additional, following same pattern)
    public string ArchiveType { get; set; } = string.Empty;
    public long UncompressedSize { get; set; }
    public double CompressionRatio { get; set; }
    public int TotalEntries { get; set; }
    public List<ArchiveEntry> Entries { get; set; } = new();
    public bool IntegrityValid { get; set; } = true;
    public string[] SecurityWarnings { get; set; } = Array.Empty<string>();
}

/// <summary>
/// Archive entry information
/// </summary>
public class ArchiveEntry
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long CompressedSize { get; set; }
    public long UncompressedSize { get; set; }
    public double CompressionRatio { get; set; }
    public DateTime LastModified { get; set; }
    public string FileType { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public bool IsSuspicious { get; set; }
}
