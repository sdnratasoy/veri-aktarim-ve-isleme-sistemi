using CustomerImport.Application.Abstractions;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.Infrastructure.Persistence;
using CustomerImport.Infrastructure.Processing;
using CustomerImport.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CustomerImport.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddCustomerImportInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default yapılandırılmamış.");

        services.AddSingleton(NpgsqlDataSource.Create(connectionString));
        services.AddSingleton<DatabaseMigrator>();

        services.AddScoped<IImportJobRepository, PostgresImportJobRepository>();
        services.AddScoped<IImportBatchWriter, PostgresImportBatchWriter>();

        services.AddSingleton<IImportFileStorage, LocalImportFileStorage>();
        services.AddSingleton<ICsvRecordReader, CustomerCsvReader>();
        services.AddSingleton<IImportJobQueue, ImportJobQueue>();

        services.AddHostedService<ImportWorker>();
        return services;
    }
}
