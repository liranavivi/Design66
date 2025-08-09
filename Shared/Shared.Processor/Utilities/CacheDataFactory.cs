using Shared.Processor.Models;

namespace Shared.Processor.Utilities;

/// <summary>
/// Factory for creating universal cache data objects
/// Ensures consistency across all file processors
/// </summary>
public static class CacheDataFactory
{
    /// <summary>
    /// Creates a universal FileCacheDataObject from ProcessedFileInfo
    /// Used by FileReader and for individual extracted files in CompressedFileReader
    /// </summary>
    /// <param name="fileInfo">File information to convert to cache data</param>
    /// <param name="processorId">ID of the processor creating the cache data</param>
    /// <param name="orchestratedFlowEntityId">ID of the orchestrated flow entity</param>
    /// <param name="stepId">ID of the step</param>
    /// <param name="correlationId">Correlation ID for tracking</param>
    /// <returns>Universal cache data object with consistent structure</returns>
    public static object CreateFileCacheDataObject(
        ProcessedFileInfo fileInfo,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid correlationId)
    {
        if (fileInfo == null)
            throw new ArgumentNullException(nameof(fileInfo));

        return new
        {
            fileMetadata = new
            {
                fileName = fileInfo.FileName,
                filePath = fileInfo.FilePath,
                fileSize = fileInfo.FileSize,
                createdDate = fileInfo.CreatedDate,
                modifiedDate = fileInfo.ModifiedDate,
                fileExtension = fileInfo.FileExtension,
                detectedMimeType = fileInfo.DetectedMimeType,
                fileType = fileInfo.FileType,
                contentHash = fileInfo.ContentHash
            },
            processingInfo = new
            {
                processorId = processorId.ToString(),
                orchestratedFlowEntityId = orchestratedFlowEntityId.ToString(),
                stepId = stepId.ToString(),
                correlationId = correlationId.ToString(),
                processedAt = DateTime.UtcNow,
                fileContentSize = fileInfo.FileContent.Length
            },
            fileContent = new
            {
                binaryData = fileInfo.ContentEncoding == "base64"
                    ? (object)System.Text.Encoding.UTF8.GetString(fileInfo.FileContent) // Already Base64 encoded
                    : (object)Convert.ToBase64String(fileInfo.FileContent), // Convert binary to Base64
                encoding = "base64" // Always base64 in cache
            }
        };
    }

    /// <summary>
    /// Creates universal CompressedFileCacheData structure
    /// Used by CompressedFileReader to create consistent cache data
    /// </summary>
    /// <param name="originalFile">Original compressed file information</param>
    /// <param name="extractedFiles">List of extracted files from the archive</param>
    /// <param name="processorId">ID of the processor creating the cache data</param>
    /// <param name="orchestratedFlowEntityId">ID of the orchestrated flow entity</param>
    /// <param name="stepId">ID of the step</param>
    /// <param name="correlationId">Correlation ID for tracking</param>
    /// <returns>Universal compressed file cache data object</returns>
    public static object CreateCompressedFileCacheDataObject(
        ProcessedFileInfo originalFile,
        List<ProcessedFileInfo> extractedFiles,
        Guid processorId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        Guid correlationId)
    {
        if (originalFile == null)
            throw new ArgumentNullException(nameof(originalFile));
        if (extractedFiles == null)
            throw new ArgumentNullException(nameof(extractedFiles));

        return new
        {
            // Original compressed file as universal FileCacheDataObject
            FileCacheDataObject = CreateFileCacheDataObject(
                originalFile, processorId, orchestratedFlowEntityId, stepId, correlationId),
            
            // Extracted files as array of universal FileCacheDataObject
            ExtractedFileCacheDataObject = extractedFiles
                .Select(file => CreateFileCacheDataObject(
                    file, processorId, orchestratedFlowEntityId, stepId, correlationId))
                .ToArray()
        };
    }

    /// <summary>
    /// Creates a ProcessedFileInfo object with universal properties
    /// Helper method for consistent file info creation
    /// </summary>
    /// <param name="fileName">Name of the file</param>
    /// <param name="filePath">Path of the file</param>
    /// <param name="fileContent">Binary content of the file</param>
    /// <param name="createdDate">File creation date</param>
    /// <param name="modifiedDate">File modification date</param>
    /// <returns>ProcessedFileInfo with detected MIME type and file type</returns>
    public static ProcessedFileInfo CreateProcessedFileInfo(
        string fileName,
        string filePath,
        byte[] fileContent,
        DateTime createdDate,
        DateTime modifiedDate)
    {
        if (string.IsNullOrEmpty(fileName))
            throw new ArgumentException("File name cannot be null or empty", nameof(fileName));
        if (fileContent == null)
            throw new ArgumentNullException(nameof(fileContent));

        var fileExtension = Path.GetExtension(fileName);
        
        var fileInfo = new ProcessedFileInfo
        {
            FileName = fileName,
            FilePath = filePath,
            FileSize = fileContent.Length,
            CreatedDate = createdDate,
            ModifiedDate = modifiedDate,
            FileExtension = fileExtension,
            FileContent = fileContent,
            ContentEncoding = "binary" // Default to binary for factory-created files
        };

        // Calculate content hash
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hashBytes = sha256.ComputeHash(fileContent);
        fileInfo.ContentHash = Convert.ToHexString(hashBytes).ToLowerInvariant();

        // Detect MIME type and file type using shared utilities
        fileInfo.DetectedMimeType = MimeTypeDetector.DetectMimeType(fileContent, fileExtension);
        fileInfo.FileType = FileTypeClassifier.DetermineFileType(fileInfo.DetectedMimeType, fileExtension);

        return fileInfo;
    }
}
