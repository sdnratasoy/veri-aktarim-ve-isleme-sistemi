namespace CustomerImport.Domain.Exceptions;

/// <summary>Dosyanın CSV biçimi veya başlık satırı beklenen sözleşmeye uymuyorsa fırlatılır.</summary>
public sealed class InvalidCsvFormatException(string message) : Exception(message);
