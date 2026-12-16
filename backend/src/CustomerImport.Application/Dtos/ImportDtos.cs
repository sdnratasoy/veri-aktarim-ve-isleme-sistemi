using CustomerImport.Domain.Entities;

namespace CustomerImport.Application.Dtos;

/// <summary>İçe aktarma işinin API'ye dönen görünümü.</summary>
public sealed record ImportJobDto(
    Guid Id,
    string FileName,
    long FileSizeBytes,
    string Status,
    DateTimeOffset UploadedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    long TotalRecords,
    long ProcessedRecords,
    long SuccessfulRecords,
    long ErrorRecords,
    long DuplicateRecords,
    double ProgressPercent,
    string? FailureReason)
{
    public static ImportJobDto From(ImportJob job)
    {
        var progress = job.TotalRecords == 0
            ? 0
            : Math.Round(job.ProcessedRecords * 100.0 / job.TotalRecords, 2);

        return new ImportJobDto(
            job.Id,
            job.FileName,
            job.FileSizeBytes,
            job.Status.ToString(),
            job.UploadedAt,
            job.StartedAt,
            job.FinishedAt,
            job.TotalRecords,
            job.ProcessedRecords,
            job.SuccessfulRecords,
            job.ErrorRecords,
            job.DuplicateRecords,
            progress,
            job.FailureReason);
    }
}

/// <summary>Tek bir satırın hata kaydının API görünümü.</summary>
public sealed record ImportErrorDto(
    long Id,
    long RowNumber,
    string ErrorType,
    string? FieldName,
    string Message,
    string? RawContent)
{
    public static ImportErrorDto From(ImportRecordError error) =>
        new(error.Id, error.RowNumber, error.ErrorType.ToString(), error.FieldName, error.Message, error.RawContent);
}
