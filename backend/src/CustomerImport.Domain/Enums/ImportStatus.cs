namespace CustomerImport.Domain.Enums;

/// <summary>Bir içe aktarma işinin yaşam döngüsü durumu.</summary>
public enum ImportStatus
{
    /// <summary>Dosya kaydedildi, kuyrukta bekliyor.</summary>
    Pending,

    /// <summary>Dosya satır satır işleniyor.</summary>
    Processing,

    /// <summary>Tüm satırlar başarıyla aktarıldı.</summary>
    Completed,

    /// <summary>Bazı satırlar aktarıldı, bazıları hatalı veya mükerrer.</summary>
    PartiallyCompleted,

    /// <summary>Dosya okunamadı veya hiçbir kayıt aktarılamadı.</summary>
    Failed
}
