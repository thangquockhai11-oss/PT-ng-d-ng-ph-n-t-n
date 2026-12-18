using FileProcessing.Infrastructure;
using FileProcessing.Worker;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddFileProcessingInfrastructure(builder.Configuration);
builder.Services.AddHostedService<FileProcessingBackgroundService>();

await builder.Build().RunAsync();
