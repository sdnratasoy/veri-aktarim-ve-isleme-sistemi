using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Options;
using CustomerImport.Application.Processing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Processing;

/// <summary>
/// Arka plan işçisi. Açılışta tamamlanmamış işleri kuyruğa alır, sonra kuyruktaki işleri
/// <see cref="ImportOptions.MaxConcurrentJobs"/> sınırına kadar paralel çalıştırır.
/// Her iş kendi DI kapsamında çalışır.
/// </summary>
public sealed class ImportWorker(
    IServiceScopeFactory scopeFactory,
    IImportJobQueue queue,
    IOptions<ImportOptions> options,
    ILogger<ImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var concurrency = new SemaphoreSlim(Math.Max(1, options.Value.MaxConcurrentJobs));

        try
        {
            await RequeueUnfinishedJobsAsync(stoppingToken);

            await foreach (var jobId in queue.DequeueAllAsync(stoppingToken))
            {
                await concurrency.WaitAsync(stoppingToken);
                _ = RunJobAsync(jobId, concurrency, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("İçe aktarma işçisi durduruluyor.");
        }
    }

    private async Task RequeueUnfinishedJobsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IImportJobRepository>();

        var unfinished = await repository.FindUnfinishedIdsAsync(cancellationToken);
        foreach (var jobId in unfinished)
        {
            await queue.EnqueueAsync(jobId, cancellationToken);
        }

        if (unfinished.Count > 0)
        {
            logger.LogInformation("Tamamlanmamış {Count} içe aktarma işi yeniden kuyruğa alındı.", unfinished.Count);
        }
    }

    private async Task RunJobAsync(Guid jobId, SemaphoreSlim concurrency, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<ICustomerImportProcessor>();
            await processor.ProcessAsync(jobId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("İçe aktarma {JobId} uygulama kapanışı nedeniyle durdu; bir sonraki açılışta devam edecek.", jobId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "İçe aktarma {JobId} işlenirken beklenmeyen bir hata oluştu", jobId);
        }
        finally
        {
            concurrency.Release();
        }
    }
}
