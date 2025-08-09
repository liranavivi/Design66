namespace Shared.Processor.Utilities;

/// <summary>
/// Utility for classifying file types based on MIME types
/// </summary>
public static class FileTypeClassifier
{
    public static string DetermineFileType(string mimeType, string fileExtension)
    {
        return mimeType switch
        {
            // Images
            var mime when mime.StartsWith("image/") => "Image",
            
            // Text files
            var mime when mime.StartsWith("text/") => "Text",
            
            // Documents
            "application/pdf" => "PDF Document",
            "application/msword" => "Word Document",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => "Word Document",
            "application/vnd.ms-excel" => "Excel Spreadsheet",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => "Excel Spreadsheet",
            "application/vnd.ms-powerpoint" => "PowerPoint Presentation",
            "application/vnd.openxmlformats-officedocument.presentationml.presentation" => "PowerPoint Presentation",
            "application/rtf" => "Rich Text Document",
            
            // Archives
            "application/zip" => "Archive",
            
            // Audio
            var mime when mime.StartsWith("audio/") => "Audio",
            
            // Video
            var mime when mime.StartsWith("video/") => "Video",
            
            // Web
            "text/html" => "Web Page",
            "text/css" => "Stylesheet",
            "application/javascript" => "JavaScript",
            
            // Data
            "application/json" => "JSON Data",
            "application/xml" => "XML Data",
            "text/csv" => "CSV Data",
            
            _ => "Binary File"
        };
    }
}
