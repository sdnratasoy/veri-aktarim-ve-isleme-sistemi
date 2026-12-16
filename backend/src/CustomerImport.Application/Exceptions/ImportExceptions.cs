namespace CustomerImport.Application.Exceptions;

/// <summary>İstemciden gelen dosya veya istek kurallara uymuyor (HTTP 400).</summary>
public sealed class ImportValidationException(string message) : Exception(message);

/// <summary>İstenen içe aktarma işi bulunamadı (HTTP 404).</summary>
public sealed class ImportJobNotFoundException(Guid jobId)
    : Exception($"İçe aktarma işlemi bulunamadı: {jobId}")
{
    public Guid JobId { get; } = jobId;
}
