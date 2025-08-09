using Microsoft.Extensions.Logging;
using Shared.Correlation;
using Shared.Processor.Interfaces;
using Shared.Processor.Models;

namespace Shared.Processor.Utilities;

/// <summary>
/// Shared utilities for file post-processing operations across all file processors
/// Provides standardized collision handling, logging, and file operations
/// </summary>
public static class FilePostProcessingUtilities
{
    /// <summary>
    /// Post-process a file based on configuration using standardized approach
    /// </summary>
    /// <typeparam name="TConfig">Configuration type that implements IFileProcessingConfiguration</typeparam>
    /// <param name="filePath">Path to the file to post-process</param>
    /// <param name="config">Configuration containing processing mode and settings</param>
    /// <param name="logger">Logger for correlation-aware logging</param>
    /// <returns>Task representing the operation</returns>
    public static Task PostProcessFileAsync<TConfig>(string filePath, TConfig config, ILogger logger)
        where TConfig : IFileProcessingConfiguration
    {
        try
        {
            switch (config.ProcessingMode)
            {
                case FileProcessingMode.LeaveUnchanged:
                    logger.LogDebugWithCorrelation("Left file unchanged: {FilePath}", filePath);
                    break;

                case FileProcessingMode.MarkAsProcessed:
                    MarkFileAsProcessed(filePath, config.ProcessedExtension, logger);
                    break;

                case FileProcessingMode.Delete:
                    File.Delete(filePath);
                    logger.LogInformationWithCorrelation("Deleted file: {FilePath}", filePath);
                    break;

                case FileProcessingMode.CopyToBackup:
                    CopyToBackupWithCollisionHandling(filePath, config, logger);
                    break;

                case FileProcessingMode.MoveToBackup:
                    MoveToBackupWithCollisionHandling(filePath, config, logger);
                    break;

                case FileProcessingMode.BackupAndMarkProcessed:
                    CopyToBackupWithCollisionHandling(filePath, config, logger);
                    MarkFileAsProcessed(filePath, config.ProcessedExtension, logger);
                    break;

                case FileProcessingMode.BackupAndDelete:
                    CopyToBackupWithCollisionHandling(filePath, config, logger);
                    File.Delete(filePath);
                    logger.LogInformationWithCorrelation("Deleted file after backup: {FilePath}", filePath);
                    break;

                default:
                    logger.LogWarningWithCorrelation("Unknown processing mode: {ProcessingMode}", config.ProcessingMode);
                    break;
            }

            logger.LogDebugWithCorrelation("Post-processing completed for: {FilePath}", filePath);
        }
        catch (Exception ex)
        {
            logger.LogErrorWithCorrelation(ex, "Post-processing failed for: {FilePath}", filePath);
            throw;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Mark file as processed by adding extension using standardized approach
    /// </summary>
    /// <param name="filePath">Path to the file to mark as processed</param>
    /// <param name="processedExtension">Extension to add (e.g., ".processed")</param>
    /// <param name="logger">Logger for correlation-aware logging</param>
    public static void MarkFileAsProcessed(string filePath, string processedExtension, ILogger logger)
    {
        var processedPath = filePath + processedExtension;
        File.Move(filePath, processedPath);
        logger.LogInformationWithCorrelation("Marked file as processed: {ProcessedPath}", processedPath);
    }

    /// <summary>
    /// Copy file to backup folder with collision handling and standardized naming
    /// Uses FileWriter naming pattern: {nameWithoutExt}_{timestamp}{extension}
    /// </summary>
    /// <param name="filePath">Path to the file to copy</param>
    /// <param name="config">Configuration containing backup folder and timestamp format</param>
    /// <param name="logger">Logger for correlation-aware logging</param>
    public static void CopyToBackupWithCollisionHandling(string filePath, IFileProcessingConfiguration config, ILogger logger)
    {
        if (!Directory.Exists(config.BackupFolder))
        {
            Directory.CreateDirectory(config.BackupFolder);
        }

        var fileName = Path.GetFileName(filePath);
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var timestamp = DateTime.UtcNow.ToString(config.TimestampFormat);
        var backupFileName = $"{nameWithoutExt}_{timestamp}{extension}";
        var backupPath = Path.Combine(config.BackupFolder, backupFileName);

        // Handle timestamp collisions with counter
        var counter = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(config.BackupFolder, $"{nameWithoutExt}_{timestamp}_{counter}{extension}");
            counter++;
        }

        File.Copy(filePath, backupPath);
        logger.LogInformationWithCorrelation("Copied file to backup: {BackupPath}", backupPath);
    }

    /// <summary>
    /// Move file to backup folder with collision handling and standardized naming
    /// Uses FileWriter naming pattern: {nameWithoutExt}_{timestamp}{extension}
    /// </summary>
    /// <param name="filePath">Path to the file to move</param>
    /// <param name="config">Configuration containing backup folder and timestamp format</param>
    /// <param name="logger">Logger for correlation-aware logging</param>
    public static void MoveToBackupWithCollisionHandling(string filePath, IFileProcessingConfiguration config, ILogger logger)
    {
        if (!Directory.Exists(config.BackupFolder))
        {
            Directory.CreateDirectory(config.BackupFolder);
        }

        var fileName = Path.GetFileName(filePath);
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var timestamp = DateTime.UtcNow.ToString(config.TimestampFormat);
        var backupFileName = $"{nameWithoutExt}_{timestamp}{extension}";
        var backupPath = Path.Combine(config.BackupFolder, backupFileName);

        // Handle timestamp collisions with counter
        var counter = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(config.BackupFolder, $"{nameWithoutExt}_{timestamp}_{counter}{extension}");
            counter++;
        }

        File.Move(filePath, backupPath);
        logger.LogInformationWithCorrelation("Moved file to backup: {BackupPath}", backupPath);
    }
}
