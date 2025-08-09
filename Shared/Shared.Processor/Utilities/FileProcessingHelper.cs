using Microsoft.Extensions.Logging;
using Shared.Correlation;
using Shared.Processor.Interfaces;
using Shared.Processor.Messages;

namespace Shared.Processor.Utilities;

/// <summary>
/// Helper utilities for file processing operations
/// Static methods that can be used by any file processor
/// </summary>
public static class FileProcessingHelper
{
    /// <summary>
    /// Discovers and registers files for processing via Kafka
    /// Each file gets a unique executionId generated during registration
    /// </summary>
    /// <param name="folderPath">Folder to scan</param>
    /// <param name="searchPattern">Search pattern</param>
    /// <param name="fileRegistrationService">File registration service</param>
    /// <param name="fileProcessingProducer">File processing producer</param>
    /// <param name="processorId">Processor ID</param>
    /// <param name="executionId">Base execution ID (not used for individual files - each file gets unique executionId)</param>
    /// <param name="correlationId">Correlation ID</param>
    /// <param name="orchestratedFlowEntityId">Orchestrated flow entity ID</param>
    /// <param name="stepId">Step ID</param>
    /// <param name="configurationData">Serialized configuration data</param>
    /// <param name="logger">Logger</param>
    /// <param name="maxFilesToProcess">Maximum number of files to process (optional)</param>
    /// <returns>Number of files registered for processing</returns>
    public static async Task<int> DiscoverAndRegisterFilesAsync(
        string folderPath,
        string searchPattern,
        IFileRegistrationService fileRegistrationService,
        IFileProcessingProducer fileProcessingProducer,
        Guid processorId,
        Guid executionId,
        Guid correlationId,
        Guid orchestratedFlowEntityId,
        Guid stepId,
        string configurationData,
        ILogger logger,
        int? maxFilesToProcess = null)
    {
        // Single file enumeration
        var allFiles = FilePatternExpander.EnumerateFiles(folderPath, searchPattern).ToList();

        // Apply MaxFilesToProcess limit if specified
        if (maxFilesToProcess.HasValue && allFiles.Count > maxFilesToProcess.Value)
        {
            allFiles = allFiles.Take(maxFilesToProcess.Value).ToList();
            logger.LogInformationWithCorrelation(
                "Limited file discovery to {MaxFiles} files (found {TotalFiles} total)",
                maxFilesToProcess.Value, allFiles.Count);
        }

        logger.LogInformationWithCorrelation(
            "Discovered {FileCount} files for processing", allFiles.Count);

        // Registration and message production loop
        var registeredFiles = 0;
        foreach (var filePath in allFiles)
        {
            // Generate unique executionId for each file processing
            var fileExecutionId = Guid.NewGuid();

            // Atomically try to register the file - returns true if successfully added, false if already registered
            var wasAdded = await fileRegistrationService.TryToAddAsync(filePath, processorId, fileExecutionId, correlationId);
            if (wasAdded)
            {
                // Produce message for processing
                await fileProcessingProducer.PublishFileForProcessingAsync(new FileProcessingMessage
                {
                    FilePath = filePath,
                    ExecutionId = fileExecutionId, // Use unique executionId for each file
                    CorrelationId = correlationId,
                    ProcessorId = processorId,
                    OrchestratedFlowEntityId = orchestratedFlowEntityId,
                    StepId = stepId,
                    PublishId = Guid.NewGuid(), // Generate unique PublishId for each file processing message
                    DiscoveredAt = DateTime.UtcNow,
                    ConfigurationData = configurationData
                });

                registeredFiles++;
            }
        }

        logger.LogInformationWithCorrelation(
            "Registered {RegisteredFiles} new files out of {TotalFiles} discovered", 
            registeredFiles, allFiles.Count);

        return registeredFiles;
    }

    /// <summary>
    /// Creates a generic post-processing function delegate
    /// </summary>
    /// <typeparam name="TConfig">Configuration type</typeparam>
    /// <param name="postProcessMethod">Post-processing method</param>
    /// <returns>Function delegate</returns>
    public static Func<string, TConfig, ILogger, Task> CreatePostProcessingDelegate<TConfig>(
        Func<string, TConfig, ILogger, Task> postProcessMethod)
    {
        return postProcessMethod;
    }
}
