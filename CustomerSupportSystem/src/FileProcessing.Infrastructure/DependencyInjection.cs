using FileProcessing.Infrastructure.Data;
using FileProcessing.Infrastructure.Messaging;
using FileProcessing.Infrastructure.Processing;
using FileProcessing.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FileProcessing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFileProcessingInfrastructure(this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString,
            sql => sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));
        services.AddSingleton<ILocalFileStorage, LocalFileStorageService>();
        services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();
        services.AddScoped<IFileProcessor, FileProcessor>();
        return services;
    }
}
