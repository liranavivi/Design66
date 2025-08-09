using Processor.FileWriter;

// Create and run the application
var app = new FileWriterProcessorApplication();
var exitCode = await app.RunAsync(args);
Environment.ExitCode = exitCode;
