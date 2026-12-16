using CustomerImport.Domain.Entities;

namespace CustomerImport.Domain.Validation;

/// <summary>Bir satırın doğrulama sonucu: ya normalize edilmiş kayıt ya da alan hataları.</summary>
public sealed class RecordValidationResult
{
    private static readonly IReadOnlyList<FieldError> NoErrors = Array.Empty<FieldError>();

    private RecordValidationResult(CustomerRecord? record, IReadOnlyList<FieldError> errors)
    {
        Record = record;
        Errors = errors;
    }

    public CustomerRecord? Record { get; }

    public IReadOnlyList<FieldError> Errors { get; }

    public bool IsValid => Errors.Count == 0;

    public static RecordValidationResult Success(CustomerRecord record) => new(record, NoErrors);

    public static RecordValidationResult Failure(IReadOnlyList<FieldError> errors) => new(null, errors);
}
