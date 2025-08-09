using System.Text.Json;
using Shared.Processor.Models;

namespace Shared.Processor.Utilities;

/// <summary>
/// Utility for extracting data from universal cache data objects
/// Provides consistent extraction patterns across all file processors
/// </summary>
public static class CacheDataExtractor
{
    /// <summary>
    /// Extracts ProcessedFileInfo from universal FileCacheDataObject
    /// Works for both FileReader and individual extracted files from CompressedFileReader
    /// </summary>
    /// <param name="cacheDataObject">Cache data object to extract from</param>
    /// <returns>ProcessedFileInfo with file metadata and content</returns>
    public static ProcessedFileInfo ExtractFileInfoFromCacheData(object cacheDataObject)
    {
        if (cacheDataObject == null)
            throw new ArgumentNullException(nameof(cacheDataObject));

        try
        {
            // Parse the cache data structure
            var cacheData = ParseCacheDataStructure(cacheDataObject);
            
            // Extract file metadata
            var fileMetadata = ExtractNestedObject(cacheData, "fileMetadata");
            var fileContent = ExtractNestedObject(cacheData, "fileContent");
            
            // Create ProcessedFileInfo from extracted data
            var fileInfo = new ProcessedFileInfo
            {
                FileName = GetStringValue(fileMetadata, "fileName"),
                FilePath = GetStringValue(fileMetadata, "filePath"),
                FileSize = GetLongValue(fileMetadata, "fileSize"),
                CreatedDate = GetDateTimeValue(fileMetadata, "createdDate"),
                ModifiedDate = GetDateTimeValue(fileMetadata, "modifiedDate"),
                FileExtension = GetStringValue(fileMetadata, "fileExtension"),
                DetectedMimeType = GetStringValue(fileMetadata, "detectedMimeType"),
                FileType = GetStringValue(fileMetadata, "fileType"),
                ContentHash = GetStringValue(fileMetadata, "contentHash")
            };

            // Extract and decode file content
            var binaryDataStr = GetStringValue(fileContent, "binaryData");
            if (!string.IsNullOrEmpty(binaryDataStr))
            {
                fileInfo.FileContent = Convert.FromBase64String(binaryDataStr);
            }

            return fileInfo;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Failed to extract file info from cache data", ex);
        }
    }

    /// <summary>
    /// Extracts original compressed file from CompressedFileReader cache data
    /// </summary>
    /// <param name="cacheDataObject">Compressed file cache data object</param>
    /// <returns>ProcessedFileInfo for the original compressed file</returns>
    public static ProcessedFileInfo ExtractOriginalFileFromCompressedCacheData(object cacheDataObject)
    {
        if (cacheDataObject == null)
            throw new ArgumentNullException(nameof(cacheDataObject));

        try
        {
            var cacheData = ParseCacheDataStructure(cacheDataObject);
            
            // Extract fileCacheDataObject (original compressed file)
            if (!cacheData.TryGetValue("fileCacheDataObject", out var fileCacheDataObj))
            {
                throw new InvalidOperationException("fileCacheDataObject not found in compressed cache data");
            }

            return ExtractFileInfoFromCacheData(fileCacheDataObj);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Failed to extract original file from compressed cache data", ex);
        }
    }

    /// <summary>
    /// Extracts all extracted files from CompressedFileReader cache data
    /// </summary>
    /// <param name="cacheDataObject">Compressed file cache data object</param>
    /// <returns>List of ProcessedFileInfo for all extracted files</returns>
    public static List<ProcessedFileInfo> ExtractExtractedFilesFromCompressedCacheData(object cacheDataObject)
    {
        if (cacheDataObject == null)
            throw new ArgumentNullException(nameof(cacheDataObject));

        try
        {
            var cacheData = ParseCacheDataStructure(cacheDataObject);
            
            // Extract extractedFileCacheDataObject array
            if (!cacheData.TryGetValue("extractedFileCacheDataObject", out var extractedFilesObj))
            {
                throw new InvalidOperationException("extractedFileCacheDataObject not found in compressed cache data");
            }

            var extractedFiles = new List<ProcessedFileInfo>();
            
            if (extractedFilesObj is JsonElement jsonArray && jsonArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var fileElement in jsonArray.EnumerateArray())
                {
                    var fileInfo = ExtractFileInfoFromCacheData(fileElement);
                    extractedFiles.Add(fileInfo);
                }
            }
            else if (extractedFilesObj is object[] objectArray)
            {
                foreach (var fileObj in objectArray)
                {
                    var fileInfo = ExtractFileInfoFromCacheData(fileObj);
                    extractedFiles.Add(fileInfo);
                }
            }
            else
            {
                throw new InvalidOperationException("extractedFileCacheDataObject is not a valid array");
            }

            return extractedFiles;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Failed to extract extracted files from compressed cache data", ex);
        }
    }

    /// <summary>
    /// Parse cache data structure from various input types
    /// </summary>
    private static Dictionary<string, object> ParseCacheDataStructure(object cacheDataObject)
    {
        try
        {
            if (cacheDataObject is JsonElement jsonElement)
            {
                var jsonString = jsonElement.GetRawText();
                var result = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonString);
                return result ?? new Dictionary<string, object>();
            }

            if (cacheDataObject is Dictionary<string, object> dict)
            {
                return dict;
            }

            // Try to serialize and deserialize to normalize the structure
            var serialized = JsonSerializer.Serialize(cacheDataObject);
            var deserialized = JsonSerializer.Deserialize<Dictionary<string, object>>(serialized);
            return deserialized ?? new Dictionary<string, object>();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Failed to parse cache data structure", ex);
        }
    }

    /// <summary>
    /// Extract nested object from cache data
    /// </summary>
    private static Dictionary<string, object> ExtractNestedObject(Dictionary<string, object> source, string key)
    {
        if (!source.TryGetValue(key, out var value))
        {
            throw new InvalidOperationException($"Key '{key}' not found in cache data");
        }

        if (value is JsonElement jsonElement && jsonElement.ValueKind == JsonValueKind.Object)
        {
            var result = new Dictionary<string, object>();
            foreach (var property in jsonElement.EnumerateObject())
            {
                result[property.Name] = property.Value;
            }
            return result;
        }

        if (value is Dictionary<string, object> dict)
        {
            return dict;
        }

        // Try to deserialize as object
        try
        {
            var serialized = JsonSerializer.Serialize(value);
            var deserialized = JsonSerializer.Deserialize<Dictionary<string, object>>(serialized);
            return deserialized ?? new Dictionary<string, object>();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to extract nested object for key '{key}'", ex);
        }
    }

    /// <summary>
    /// Get string value from dictionary with JsonElement handling
    /// </summary>
    private static string GetStringValue(Dictionary<string, object> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value))
            return string.Empty;

        if (value is JsonElement jsonElement)
        {
            return jsonElement.ValueKind == JsonValueKind.String ? jsonElement.GetString() ?? string.Empty : string.Empty;
        }

        return value?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// Get long value from dictionary with JsonElement handling
    /// </summary>
    private static long GetLongValue(Dictionary<string, object> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value))
            return 0;

        if (value is JsonElement jsonElement)
        {
            return jsonElement.ValueKind == JsonValueKind.Number ? jsonElement.GetInt64() : 0;
        }

        if (long.TryParse(value?.ToString(), out var result))
            return result;

        return 0;
    }

    /// <summary>
    /// Get DateTime value from dictionary with JsonElement handling
    /// </summary>
    private static DateTime GetDateTimeValue(Dictionary<string, object> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value))
            return DateTime.MinValue;

        if (value is JsonElement jsonElement)
        {
            if (jsonElement.ValueKind == JsonValueKind.String)
            {
                var dateStr = jsonElement.GetString();
                if (DateTime.TryParse(dateStr, out var result))
                    return result;
            }
        }

        if (DateTime.TryParse(value?.ToString(), out var dateResult))
            return dateResult;

        return DateTime.MinValue;
    }
}
