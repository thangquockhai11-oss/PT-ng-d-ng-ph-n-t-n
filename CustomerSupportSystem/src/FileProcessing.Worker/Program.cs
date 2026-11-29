using FileProcessing.Infrastructure;
using FileProcessing.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddFileProcessingInfrastructure(builder.Configuration);
builder.Services.AddHostedService<FileProcessingBackgroundService>();

await builder.Build().RunAsync();
