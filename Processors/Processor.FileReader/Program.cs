using Processor.FileReader;

// Create and run the application
var app = new FileReaderProcessorApplication();
var exitCode = await app.RunAsync(args);
Environment.ExitCode = exitCode;




