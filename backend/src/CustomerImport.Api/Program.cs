using CustomerImport.Api.Controllers;
using CustomerImport.Api.Errors;
using CustomerImport.Application;
using CustomerImport.Application.Options;
using CustomerImport.Infrastructure;
using CustomerImport.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ImportOptions>(builder.Configuration.GetSection(ImportOptions.SectionName));
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = ImportsController.MaxRequestBodyBytes);

builder.Services.AddCustomerImportApplication();
builder.Services.AddCustomerImportInfrastructure(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Müşteri Veri Aktarım API",
        Version = "v1",
        Description = "CSV ile gelen müşteri kayıtlarını doğrulayıp merkezi veritabanına aktaran servis."
    }));

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
          .AllowAnyHeader()
          .AllowAnyMethod()));

var app = builder.Build();

// Şema, uygulama başlamadan önce güncel tutulur.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
}

app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Müşteri Veri Aktarım API v1"));
app.UseCors();

app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", utc = DateTimeOffset.UtcNow }));

app.Run();

// Entegrasyon testleri için (WebApplicationFactory<Program>).
public partial class Program
{
}
