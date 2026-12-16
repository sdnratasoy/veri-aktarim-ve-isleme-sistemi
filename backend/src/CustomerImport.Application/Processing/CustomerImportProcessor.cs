using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Options;
using CustomerImport.Domain.Customers;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Application.Processing;

public interface ICustomerImportProcessor
{
    Task ProcessAsync(Guid jobId, CancellationToken cancellationToken);
}

/// <summary>
/// CSV dosyasını parça parça okuyup doğrular ve her parçayı atomik olarak yazar.
/// Checkpoint sayesinde yarım kalan bir iş, sunucu yeniden başladığında kaldığı
/// yerden devam eder ve daha önce aktarılan satırlar ikinci kez yazılmaz.
/// </summary>
public sealed class CustomerImportProcessor(
    IImportJobRepository jobs,
    IImportBatchWriter batchWriter,
    IImportFileStorage storage,
    ICsvRecordReader reader,
    CustomerRecordValidator validator,
    TimeProvider timeProvider,
    IOptions<ImportOptions> options,
    ILogger<CustomerImportProcessor> logger) : ICustomerImportProcessor
{
    private readonly int _batchSize = Math.Max(1, options.Value.BatchSize);
    private readonly long _maxFileBytes = options.Value.MaxFileSizeBytes;

    public async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await jobs.FindAsync(jobId, cancellationToken);
        if (job is null)
        {
            logger.LogWarning("İçe aktarma işi bulunamadı: {JobId}", jobId);
            return;
        }

        if (job.IsFinished)
        {
            return;
        }

        logger.LogInformation("İçe aktarma {JobId} başladı (checkpoint: satır {Checkpoint})", jobId, job.CheckpointRowNo);

        try
        {
            using var stream = storage.OpenRead(job.StoragePath);

            var totalRows = await reader.CountRowsAsync(stream, cancellationToken);
            job.StartProcessing(totalRows, timeProvider.GetUtcNow());
            await jobs.SaveStateAsync(job, cancellationToken);

            await ProcessRowsAsync(job, stream, cancellationToken);

            var finalState = await jobs.FindAsync(jobId, cancellationToken) ?? job;
            finalState.Complete(timeProvider.GetUtcNow());
            await jobs.SaveStateAsync(finalState, cancellationToken);

            logger.LogInformation(
                "İçe aktarma {JobId} bitti: {Status}, başarılı {Success}, hatalı {Errors}, mükerrer {Duplicates}",
                jobId, finalState.Status, finalState.SuccessfulRecords, finalState.ErrorRecords, finalState.DuplicateRecords);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor: iş "Processing" olarak kalır ve bir sonraki açılışta devam eder.
            throw;
        }
        catch (InvalidCsvFormatException ex)
        {
            logger.LogWarning("İçe aktarma {JobId} geçersiz CSV nedeniyle durdu: {Message}", jobId, ex.Message);
            await FailAsync(job, ex.Message, cancellationToken);
        }
        catch (FileNotFoundException)
        {
            logger.LogError("İçe aktarma {JobId} için dosya bulunamadı: {Path}", jobId, job.StoragePath);
            await FailAsync(job, "Yüklenen dosya sunucuda bulunamadı.", cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "İçe aktarma {JobId} beklenmeyen hata ile durdu", jobId);
            await FailAsync(job, "Dosya işlenirken beklenmeyen bir hata oluştu.", cancellationToken);
        }
    }

    private async Task ProcessRowsAsync(ImportJob job, Stream stream, CancellationToken cancellationToken)
    {
        var batch = new List<CsvRow>(_batchSize);

        await foreach (var row in reader.ReadRowsAsync(stream, cancellationToken))
        {
            if (row.RowNumber <= job.CheckpointRowNo)
            {
                continue;
            }

            batch.Add(row);
            if (batch.Count >= _batchSize)
            {
                await CommitBatchAsync(job.Id, batch, cancellationToken);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await CommitBatchAsync(job.Id, batch, cancellationToken);
        }
    }

    private async Task CommitBatchAsync(Guid jobId, List<CsvRow> rows, CancellationToken cancellationToken)
    {
        var candidates = new List<ImportCandidate>(rows.Count);
        var errors = new List<ImportRecordError>();
        var nationalIdsInBatch = new HashSet<string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            var result = validator.Validate(CustomerCsvSchema.ToFields(row.Values));

            if (!result.IsValid)
            {
                errors.Add(ImportRecordError.Validation(
                    jobId,
                    row.RowNumber,
                    string.Join(", ", result.Errors.Select(e => e.Field)),
                    string.Join(" | ", result.Errors.Select(e => $"{e.Field}: {e.Message}")),
                    row.RawContent));
                continue;
            }

            var record = result.Record!;
            if (!nationalIdsInBatch.Add(record.NationalId))
            {
                errors.Add(ImportRecordError.Duplicate(jobId, row.RowNumber, row.RawContent));
                continue;
            }

            candidates.Add(new ImportCandidate(row.RowNumber, record, row.RawContent));
        }

        var batch = new ImportBatch(
            jobId,
            candidates,
            errors,
            RowCount: rows.Count,
            CheckpointRowNo: rows[^1].RowNumber);

        await batchWriter.WriteAsync(batch, cancellationToken);
    }

    private async Task FailAsync(ImportJob job, string reason, CancellationToken cancellationToken)
    {
        job.Fail(reason, timeProvider.GetUtcNow());
        await jobs.SaveStateAsync(job, cancellationToken);
    }
}
