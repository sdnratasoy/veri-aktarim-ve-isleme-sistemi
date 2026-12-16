using System.Runtime.CompilerServices;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Common;
using CustomerImport.Application.Processing;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;

namespace CustomerImport.UnitTests.Support;

/// <summary>Testlerde saati sabitlemek için.</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>Veritabanı yerine geçen bellek içi iş deposu.</summary>
public sealed class InMemoryImportJobRepository : IImportJobRepository
{
    public Dictionary<Guid, ImportJob> Jobs { get; } = new();

    public List<ImportRecordError> Errors { get; } = new();

    public Task AddAsync(ImportJob job, CancellationToken cancellationToken)
    {
        Jobs[job.Id] = job;
        return Task.CompletedTask;
    }

    public Task<ImportJob?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Jobs.TryGetValue(id, out var job) ? job : null);

    public Task SaveStateAsync(ImportJob job, CancellationToken cancellationToken)
    {
        Jobs[job.Id] = job;
        return Task.CompletedTask;
    }

    public Task<PagedResult<ImportJob>> ListAsync(int page, int pageSize, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Jobs.ContainsKey(id));

    public Task<PagedResult<ImportRecordError>> ListErrorsAsync(Guid jobId, int page, int pageSize, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public async IAsyncEnumerable<ImportRecordError> StreamErrorsAsync(
        Guid jobId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        foreach (var error in Errors.Where(e => e.ImportJobId == jobId))
        {
            yield return error;
        }
    }

    public Task<IReadOnlyList<Guid>> FindUnfinishedIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>(Jobs.Values.Where(j => !j.IsFinished).Select(j => j.Id).ToList());
}

/// <summary>
/// Veritabanındaki benzersizlik kısıtını taklit eder: aynı T.C. kimlik no ikinci kez
/// yazılmaya çalışılırsa mükerrer olarak raporlanır.
/// </summary>
public sealed class InMemoryBatchWriter(InMemoryImportJobRepository repository) : IImportBatchWriter
{
    public HashSet<string> NationalIds { get; } = new(StringComparer.Ordinal);

    public Task WriteAsync(ImportBatch batch, CancellationToken cancellationToken)
    {
        var job = repository.Jobs[batch.JobId];
        var errors = batch.Errors.ToList();
        var inserted = 0;

        foreach (var candidate in batch.Candidates)
        {
            if (NationalIds.Add(candidate.Record.NationalId))
            {
                inserted++;
            }
            else
            {
                errors.Add(ImportRecordError.Duplicate(batch.JobId, candidate.RowNumber, candidate.RawContent));
            }
        }

        repository.Errors.AddRange(errors);
        job.ProcessedRecords += batch.RowCount;
        job.SuccessfulRecords += inserted;
        job.ErrorRecords += errors.Count(e => e.ErrorType == RecordErrorType.Validation);
        job.DuplicateRecords += errors.Count(e => e.ErrorType == RecordErrorType.Duplicate);
        job.CheckpointRowNo = batch.CheckpointRowNo;
        return Task.CompletedTask;
    }
}

/// <summary>Dosya deposunu bellekte tutar.</summary>
public sealed class InMemoryFileStorage : IImportFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = new();

    public Task<string> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Stream OpenRead(string storageKey) =>
        Files.TryGetValue(storageKey, out var bytes)
            ? new MemoryStream(bytes)
            : throw new FileNotFoundException("Dosya bulunamadı.", storageKey);

    public void Delete(string storageKey) => Files.Remove(storageKey);
}
