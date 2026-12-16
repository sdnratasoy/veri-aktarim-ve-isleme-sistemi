using CustomerImport.Application.Common;
using CustomerImport.Application.Processing;
using CustomerImport.Domain.Entities;

namespace CustomerImport.Application.Abstractions;

/// <summary>İçe aktarma işlerinin ve hata kayıtlarının kalıcı deposu.</summary>
public interface IImportJobRepository
{
    Task AddAsync(ImportJob job, CancellationToken cancellationToken);

    Task<ImportJob?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>İş durumunu ve zaman damgalarını kaydeder. Sayaçlar yalnızca <see cref="IImportBatchWriter"/> ile artırılır.</summary>
    Task SaveStateAsync(ImportJob job, CancellationToken cancellationToken);

    Task<PagedResult<ImportJob>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<ImportRecordError>> ListErrorsAsync(Guid jobId, int page, int pageSize, CancellationToken cancellationToken);

    IAsyncEnumerable<ImportRecordError> StreamErrorsAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>Sunucu yeniden başladığında tamamlanmamış işleri bulmak için kullanılır.</summary>
    Task<IReadOnlyList<Guid>> FindUnfinishedIdsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Bir satır grubunu tek transaction içinde yazar: müşteri kayıtları, hata kayıtları,
/// işin sayaçları ve checkpoint. Ya hepsi işler ya hiçbiri.
/// </summary>
public interface IImportBatchWriter
{
    Task WriteAsync(ImportBatch batch, CancellationToken cancellationToken);
}

/// <summary>Yüklenen dosyaların depolandığı alan.</summary>
public interface IImportFileStorage
{
    /// <summary>İçeriği kaydeder ve depolama anahtarını döndürür. Boyut sınırı aşılırsa <see cref="Exceptions.ImportValidationException"/> fırlatır.</summary>
    Task<string> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken);

    Stream OpenRead(string storageKey);

    void Delete(string storageKey);
}

/// <summary>CSV dosyasını satır satır okuyan servis.</summary>
public interface ICsvRecordReader
{
    /// <summary>Başlık satırının zorunlu kolonları içerdiğini doğrular; aksi halde <see cref="Domain.Exceptions.InvalidCsvFormatException"/> fırlatır.</summary>
    Task ValidateHeaderAsync(Stream content, CancellationToken cancellationToken);

    /// <summary>Başlık hariç veri satırı sayısını döndürür.</summary>
    Task<long> CountRowsAsync(Stream content, CancellationToken cancellationToken);

    /// <summary>Satırları akış olarak üretir; değerler <see cref="Domain.Customers.CustomerCsvSchema.Columns"/> sırasındadır.</summary>
    IAsyncEnumerable<CsvRow> ReadRowsAsync(Stream content, CancellationToken cancellationToken);
}

/// <summary>Ayrıştırılmış tek bir CSV satırı. <paramref name="RowNumber"/> başlık için 1'dir.</summary>
public sealed record CsvRow(long RowNumber, string RawContent, string[] Values);

/// <summary>Arka plan işleyicisine iş kimlikleri taşıyan kuyruk.</summary>
public interface IImportJobQueue
{
    ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken);

    IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken cancellationToken);
}
