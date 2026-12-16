using CustomerImport.Domain.Enums;

namespace CustomerImport.Domain.Entities;

/// <summary>Aktarılamayan tek bir CSV satırının hata kaydı.</summary>
public sealed class ImportRecordError
{
    public const string DuplicateMessage =
        "Mükerrer kayıt: aynı T.C. kimlik no, e-posta veya müşteri numarası ile daha önce kayıt edilmiş.";

    private const int MaxRawContentLength = 2000;

    public long Id { get; set; }
    public Guid ImportJobId { get; set; }
    public long RowNumber { get; set; }
    public RecordErrorType ErrorType { get; set; }
    public string? FieldName { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? RawContent { get; set; }

    public static ImportRecordError Validation(Guid jobId, long rowNumber, string fieldName, string message, string rawContent) =>
        new()
        {
            ImportJobId = jobId,
            RowNumber = rowNumber,
            ErrorType = RecordErrorType.Validation,
            FieldName = fieldName,
            Message = message,
            RawContent = Truncate(rawContent)
        };

    public static ImportRecordError Duplicate(Guid jobId, long rowNumber, string rawContent) =>
        new()
        {
            ImportJobId = jobId,
            RowNumber = rowNumber,
            ErrorType = RecordErrorType.Duplicate,
            FieldName = null,
            Message = DuplicateMessage,
            RawContent = Truncate(rawContent)
        };

    private static string Truncate(string value) =>
        value.Length <= MaxRawContentLength ? value : value[..MaxRawContentLength];
}
