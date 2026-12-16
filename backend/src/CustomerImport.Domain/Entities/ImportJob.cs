using System.Globalization;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Domain.Entities;

/// <summary>
/// Yüklenen bir CSV dosyasının işlem kaydı. Durum geçişleri bu sınıfın
/// metotlarıyla yapılır; böylece iş kuralları veritabanı katmanına sızmaz.
/// </summary>
public sealed class ImportJob
{
    public const string NoRowsReason = "Dosyada veri satırı bulunamadı.";

    private static readonly NumberFormatInfo TurkishNumbers = new() { NumberGroupSeparator = ".", NumberDecimalDigits = 0 };

    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public ImportStatus Status { get; set; } = ImportStatus.Pending;
    public long TotalRecords { get; set; }
    public long ProcessedRecords { get; set; }
    public long SuccessfulRecords { get; set; }
    public long ErrorRecords { get; set; }
    public long DuplicateRecords { get; set; }

    /// <summary>Son güvenle kaydedilmiş satır numarası. Yarım kalan işler buradan devam eder.</summary>
    public long CheckpointRowNo { get; set; } = 1;

    public string? FailureReason { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }

    public bool IsFinished =>
        Status is ImportStatus.Completed or ImportStatus.PartiallyCompleted or ImportStatus.Failed;

    public static ImportJob Create(Guid id, string fileName, string storagePath, long fileSizeBytes, DateTimeOffset uploadedAt) =>
        new()
        {
            Id = id,
            FileName = fileName,
            StoragePath = storagePath,
            FileSizeBytes = fileSizeBytes,
            UploadedAt = uploadedAt,
            Status = ImportStatus.Pending
        };

    public void StartProcessing(long totalRecords, DateTimeOffset now)
    {
        Status = ImportStatus.Processing;
        TotalRecords = totalRecords;
        StartedAt ??= now;
    }

    /// <summary>Tüm satırlar işlendikten sonra nihai durumu belirler.</summary>
    public void Complete(DateTimeOffset now)
    {
        FinishedAt = now;
        Status = ResolveFinalStatus(SuccessfulRecords, ErrorRecords + DuplicateRecords, TotalRecords);

        if (Status == ImportStatus.Failed)
        {
            FailureReason ??= TotalRecords == 0 ? NoRowsReason : BuildNothingImportedReason(ErrorRecords, DuplicateRecords);
        }
    }

    /// <summary>
    /// Hiçbir satır aktarılamadığında nedenini sayılarla açıklar. Mükerrer satır varsa
    /// en olası sebep dosyanın daha önce yüklenmiş olmasıdır; kullanıcıya bunu söyler.
    /// </summary>
    public static string BuildNothingImportedReason(long errorRecords, long duplicateRecords)
    {
        string N(long value) => value.ToString("N0", TurkishNumbers);

        if (duplicateRecords == 0)
        {
            return $"Hiçbir kayıt aktarılmadı: {N(errorRecords)} satırın tamamı doğrulama kurallarına uymuyor. Ayrıntılar hata raporunda.";
        }

        var detail = errorRecords == 0
            ? $"{N(duplicateRecords)} satırın tamamı veritabanında zaten kayıtlı (mükerrer)."
            : $"{N(duplicateRecords)} satır veritabanında zaten kayıtlı (mükerrer), {N(errorRecords)} satır doğrulama kurallarına uymuyor.";

        return $"Hiçbir kayıt aktarılmadı: {detail} Bu dosya daha önce yüklenmiş olabilir. Ayrıntılar hata raporunda.";
    }

    public void Fail(string reason, DateTimeOffset now)
    {
        Status = ImportStatus.Failed;
        FailureReason = reason;
        FinishedAt = now;
    }

    /// <summary>
    /// Kural: hiçbir kayıt aktarılamadıysa Failed; sorunsuz ise Completed;
    /// aktarılan ve sorunlu kayıt birlikte varsa PartiallyCompleted.
    /// </summary>
    public static ImportStatus ResolveFinalStatus(long successful, long problematic, long total)
    {
        if (total == 0 || successful == 0)
        {
            return ImportStatus.Failed;
        }

        return problematic == 0 ? ImportStatus.Completed : ImportStatus.PartiallyCompleted;
    }
}
