namespace Processor.CompressedFileReader.Utilities;

/// <summary>
/// Utility for classifying compressed file types based on MIME types
/// </summary>
public static class CompressedFileTypeClassifier
{
    public static string DetermineFileType(string mimeType, string fileExtension)
    {
        return mimeType switch
        {
            // Compressed archives
            "application/zip" => "ZIP Archive",
            "application/x-rar-compressed" => "RAR Archive",
            "application/x-7z-compressed" => "7-Zip Archive",
            "application/gzip" => "GZIP Archive",
            "application/x-tar" => "TAR Archive",
            "application/x-bzip2" => "BZIP2 Archive",
            "application/x-xz" => "XZ Archive",
            "application/x-lzip" => "LZIP Archive",
            "application/x-lzma" => "LZMA Archive",
            "application/x-compress" => "Compress Archive",
            
            // Office documents (which are ZIP-based)
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => "Word Document Archive",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => "Excel Spreadsheet Archive",
            "application/vnd.openxmlformats-officedocument.presentationml.presentation" => "PowerPoint Presentation Archive",
            
            _ => "Compressed File"
        };
    }
}
