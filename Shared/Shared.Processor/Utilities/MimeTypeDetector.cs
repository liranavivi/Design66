namespace Shared.Processor.Utilities;

/// <summary>
/// Utility for detecting MIME types from file content and extensions
/// </summary>
public static class MimeTypeDetector
{
    public static string DetectMimeType(byte[] fileContent, string fileExtension)
    {
        // Basic MIME type detection based on file signatures
        if (fileContent.Length >= 4)
        {
            var signature = fileContent.Take(4).ToArray();
            
            // PDF
            if (signature.Take(4).SequenceEqual(new byte[] { 0x25, 0x50, 0x44, 0x46 }))
                return "application/pdf";
            
            // PNG
            if (signature.Take(4).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }))
                return "image/png";
            
            // JPEG
            if (signature.Take(2).SequenceEqual(new byte[] { 0xFF, 0xD8 }))
                return "image/jpeg";
            
            // ZIP
            if (signature.Take(2).SequenceEqual(new byte[] { 0x50, 0x4B }))
                return "application/zip";
            
            // GIF
            if (signature.Take(3).SequenceEqual(new byte[] { 0x47, 0x49, 0x46 }))
                return "image/gif";
            
            // BMP
            if (signature.Take(2).SequenceEqual(new byte[] { 0x42, 0x4D }))
                return "image/bmp";
        }
        
        // Fallback to extension-based detection
        return fileExtension.ToLowerInvariant() switch
        {
            ".txt" => "text/plain",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".csv" => "text/csv",
            ".html" => "text/html",
            ".htm" => "text/html",
            ".css" => "text/css",
            ".js" => "application/javascript",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".doc" => "application/msword",
            ".xls" => "application/vnd.ms-excel",
            ".ppt" => "application/vnd.ms-powerpoint",
            ".rtf" => "application/rtf",
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            ".mp4" => "video/mp4",
            ".avi" => "video/x-msvideo",
            ".mov" => "video/quicktime",
            _ => "application/octet-stream"
        };
    }
}
