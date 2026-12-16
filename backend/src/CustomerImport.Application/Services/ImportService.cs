using System.Globalization;
using System.Text;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Exceptions;
using CustomerImport.Application.Options;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using CustomerImport.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace CustomerImport.Application.Services;

public interface IImportService
{
    Task<ImportJobDto> SubmitAsync(Stream content, string fileName, long sizeBytes, CancellationToken cancellationToken);

    Task<ImportJobDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<ImportJobDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<PagedResult<ImportErrorDto>> ListErrorsAsync(Guid jobId, int page, int pageSize, CancellationToken cancellationToken);

    Task ExportErrorsAsync(Guid jobId, Stream output, CancellationToken cancellationToken);
}

public sealed class ImportService(
    IImportJobRepository jobs,
    IImportFileStorage storage,
    ICsvRecordReader reader,
    IImportJobQueue queue,
    TimeProvider timeProvider,
    IOptions<ImportOptions> options) : IImportService
{
    private const int MaxPageSize = 100;
    private const int MaxFileNameLength = 255;
    private const string ExportHeader = "Satır No;Hata Türü;Alan;Açıklama;Ham Kayıt";

    private readonly ImportOptions _options = options.Value;

    public async Task<ImportJobDto> SubmitAsync(Stream content, string fileName, long sizeBytes, CancellationToken cancellationToken)
    {
        var safeFileName = Path.GetFileName(fileName ?? string.Empty);
        ValidateFile(safeFileName, sizeBytes);

        var storageKey = await storage.SaveAsync(content, _options.MaxFileSizeBytes, cancellationToken);

        try
        {
            await using var stored = storage.OpenRead(storageKey);
            await reader.ValidateHeaderAsync(stored, cancellationToken);
        }
        catch (InvalidCsvFormatException ex)
        {
            storage.Delete(storageKey);
            throw new ImportValidationException(ex.Message);
        }

        var job = ImportJob.Create(Guid.NewGuid(), safeFileName, storageKey, sizeBytes, timeProvider.GetUtcNow());
        await jobs.AddAsync(job, cancellationToken);
        await queue.EnqueueAsync(job.Id, cancellationToken);

        return ImportJobDto.From(job);
    }

    public async Task<ImportJobDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await jobs.FindAsync(id, cancellationToken) ?? throw new ImportJobNotFoundException(id);
        return ImportJobDto.From(job);
    }

    public async Task<PagedResult<ImportJobDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var result = await jobs.ListAsync(NormalizePage(page), NormalizePageSize(pageSize), cancellationToken);
        return result.Map(ImportJobDto.From);
    }

    public async Task<PagedResult<ImportErrorDto>> ListErrorsAsync(Guid jobId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await EnsureExistsAsync(jobId, cancellationToken);
        var result = await jobs.ListErrorsAsync(jobId, NormalizePage(page), NormalizePageSize(pageSize), cancellationToken);
        return result.Map(ImportErrorDto.From);
    }

    public async Task ExportErrorsAsync(Guid jobId, Stream output, CancellationToken cancellationToken)
    {
        await EnsureExistsAsync(jobId, cancellationToken);

        await using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), 81920, leaveOpen: true);
        await writer.WriteLineAsync(ExportHeader.AsMemory(), cancellationToken);

        await foreach (var error in jobs.StreamErrorsAsync(jobId, cancellationToken))
        {
            var line = string.Join(';', new[]
            {
                error.RowNumber.ToString(CultureInfo.InvariantCulture),
                error.ErrorType == RecordErrorType.Duplicate ? "Mükerrer" : "Doğrulama",
                CsvText.Escape(error.FieldName),
                CsvText.Escape(error.Message),
                CsvText.Escape(error.RawContent)
            });

            await writer.WriteLineAsync(line.AsMemory(), cancellationToken);
        }

        await writer.FlushAsync(cancellationToken);
    }

    private void ValidateFile(string fileName, long sizeBytes)
    {
        if (fileName.Length == 0)
        {
            throw new ImportValidationException("Dosya adı bulunamadı.");
        }

        if (fileName.Length > MaxFileNameLength)
        {
            throw new ImportValidationException($"Dosya adı en fazla {MaxFileNameLength} karakter olabilir.");
        }

        if (!fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new ImportValidationException("Yalnızca .csv uzantılı dosyalar yüklenebilir.");
        }

        if (sizeBytes <= 0)
        {
            throw new ImportValidationException("Yüklenen dosya boş.");
        }

        if (sizeBytes > _options.MaxFileSizeBytes)
        {
            var maxMb = _options.MaxFileSizeBytes / (1024 * 1024);
            throw new ImportValidationException($"Dosya en fazla {maxMb} MB olabilir.");
        }
    }

    private async Task EnsureExistsAsync(Guid jobId, CancellationToken cancellationToken)
    {
        if (!await jobs.ExistsAsync(jobId, cancellationToken))
        {
            throw new ImportJobNotFoundException(jobId);
        }
    }

    private static int NormalizePage(int page) => Math.Max(1, page);

    private static int NormalizePageSize(int pageSize) => Math.Clamp(pageSize, 1, MaxPageSize);
}
