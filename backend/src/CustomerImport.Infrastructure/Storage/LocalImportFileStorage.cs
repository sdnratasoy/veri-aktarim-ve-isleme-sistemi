using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Exceptions;
using CustomerImport.Application.Options;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Storage;

/// <summary>Yüklenen dosyaları yerel disk üzerinde, rastgele adlarla saklar. Akış olarak yazar; dosya belleğe alınmaz.</summary>
public sealed class LocalImportFileStorage(IOptions<ImportOptions> options) : IImportFileStorage
{
    private const int BufferSize = 81920;

    private readonly string _root = Path.GetFullPath(options.Value.StoragePath);

    public async Task<string> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_root);

        var storageKey = $"{Guid.NewGuid():N}.csv";
        var path = GetPath(storageKey);

        try
        {
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous))
            {
                var buffer = new byte[BufferSize];
                long written = 0;
                int read;

                while ((read = await content.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
                {
                    written += read;
                    if (written > maxBytes)
                    {
                        throw new ImportValidationException($"Dosya en fazla {maxBytes / (1024 * 1024)} MB olabilir.");
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            return storageKey;
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    public Stream OpenRead(string storageKey) =>
        new FileStream(GetPath(storageKey), FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);

    public void Delete(string storageKey) => TryDelete(GetPath(storageKey));

    private string GetPath(string storageKey) => Path.Combine(_root, Path.GetFileName(storageKey));

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Geçici dosya silinemedi; depolama temizliği bir sonraki çalıştırmaya bırakılır.
        }
    }
}
