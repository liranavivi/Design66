using Processor.CompressedFileReader;

// Create and run the application
var app = new CompressedFileReaderProcessorApplication();
var exitCode = await app.RunAsync(args);
Environment.ExitCode = exitCode;
