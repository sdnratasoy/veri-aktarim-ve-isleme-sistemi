namespace CustomerImport.Domain.Enums;

/// <summary>Bir satırın neden aktarılamadığını belirtir.</summary>
public enum RecordErrorType
{
    /// <summary>Zorunlu alan, biçim veya iş kuralı ihlali.</summary>
    Validation,

    /// <summary>Aynı T.C. kimlik no, e-posta veya müşteri numarası zaten kayıtlı.</summary>
    Duplicate
}
