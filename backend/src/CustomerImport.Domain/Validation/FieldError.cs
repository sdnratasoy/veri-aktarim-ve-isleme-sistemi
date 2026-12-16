namespace CustomerImport.Domain.Validation;

/// <summary>Tek bir alanın doğrulama hatası.</summary>
public sealed record FieldError(string Field, string Message);
