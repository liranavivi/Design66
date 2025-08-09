using Processor.CompressedFileWriter;

namespace Processor.CompressedFileWriter;

/// <summary>
/// Entry point for the CompressedFileWriter processor application
/// </summary>
public class Program
{
    /// <summary>
    /// Main entry point
    /// </summary>
    /// <param name="args">Command line arguments</param>
    /// <returns>Exit code</returns>
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var application = new CompressedFileWriterProcessorApplication();
            await application.RunAsync(args);
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fatal error: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
            return 1;
        }
    }
}
