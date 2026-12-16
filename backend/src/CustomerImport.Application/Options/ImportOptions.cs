namespace CustomerImport.Application.Options;

/// <summary>İçe aktarma davranışını belirleyen yapılandırma. "Import" bölümünden okunur.</summary>
public sealed class ImportOptions
{
    public const string SectionName = "Import";

    /// <summary>Tek bir dosyanın en fazla boyutu (varsayılan 200 MB).</summary>
    public long MaxFileSizeBytes { get; set; } = 200L * 1024 * 1024;

    /// <summary>Veritabanına tek transaction'da yazılan satır sayısı.</summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>Aynı anda işlenebilecek dosya sayısı.</summary>
    public int MaxConcurrentJobs { get; set; } = 3;

    /// <summary>Yüklenen dosyaların saklandığı klasör.</summary>
    public string StoragePath { get; set; } = Path.Combine("data", "uploads");
}
