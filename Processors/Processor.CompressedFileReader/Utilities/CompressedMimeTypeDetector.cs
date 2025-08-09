namespace Processor.CompressedFileReader.Utilities;

/// <summary>
/// Utility for detecting MIME types from compressed file content and extensions
/// </summary>
public static class CompressedMimeTypeDetector
{
    public static string DetectMimeType(byte[] fileContent, string fileExtension)
    {
        // Compressed file signature detection
        if (fileContent.Length >= 8)
        {
            var signature = fileContent.Take(8).ToArray();
            
            // ZIP files (including DOCX, XLSX, etc.)
            if (signature.Take(2).SequenceEqual(new byte[] { 0x50, 0x4B }))
            {
                // Check if it's Office format based on extension
                return fileExtension.ToLowerInvariant() switch
                {
                    ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                    _ => "application/zip"
                };
            }
            
            // RAR files
            if (signature.Take(4).SequenceEqual(new byte[] { 0x52, 0x61, 0x72, 0x21 }))
                return "application/x-rar-compressed";
            
            // 7-Zip files
            if (signature.Take(6).SequenceEqual(new byte[] { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C }))
                return "application/x-7z-compressed";
            
            // GZIP files
            if (signature.Take(2).SequenceEqual(new byte[] { 0x1F, 0x8B }))
                return "application/gzip";
            
            // TAR files (check at offset 257)
            if (fileContent.Length >= 262)
            {
                var tarSignature = fileContent.Skip(257).Take(5).ToArray();
                if (System.Text.Encoding.ASCII.GetString(tarSignature) == "ustar")
                    return "application/x-tar";
            }
        }
        
        // Extension-based fallback
        return fileExtension.ToLowerInvariant() switch
        {
            ".zip" => "application/zip",
            ".rar" => "application/x-rar-compressed",
            ".7z" => "application/x-7z-compressed",
            ".gz" => "application/gzip",
            ".tar" => "application/x-tar",
            ".bz2" => "application/x-bzip2",
            ".xz" => "application/x-xz",
            ".lz" => "application/x-lzip",
            ".lzma" => "application/x-lzma",
            ".z" => "application/x-compress",
            _ => "application/octet-stream"
        };
    }
}
