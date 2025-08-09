using Shared.Processor.Models;

namespace Shared.Processor.Interfaces;

/// <summary>
/// Interface for processing mode-specific coordination strategies
/// Each processing mode gets its own coordination approach to eliminate conflicts
/// </summary>
public interface IProcessingModeCoordination
{
    /// <summary>
    /// The processing mode this coordination strategy handles
    /// </summary>
    FileProcessingMode ProcessingMode { get; }

    /// <summary>
    /// Processes files using mode-specific coordination logic
    /// </summary>
    /// <param name="directoryPath">Directory to scan for files</param>
    /// <param name="searchPattern">File search pattern (supports brace expansion)</param>
    /// <param name="fileProcessor">Function to process each file</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of files that were successfully processed by this pod</returns>
    Task<List<string>> ProcessFilesAsync(
        string directoryPath,
        string searchPattern,
        Func<string, Task> fileProcessor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a human-readable description of this coordination strategy
    /// </summary>
    string GetStrategyDescription();
}
