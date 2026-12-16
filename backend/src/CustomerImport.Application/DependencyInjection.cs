using CustomerImport.Application.Processing;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Validation;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerImport.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddCustomerImportApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<CustomerRecordValidator>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<ICustomerImportProcessor, CustomerImportProcessor>();
        return services;
    }
}
