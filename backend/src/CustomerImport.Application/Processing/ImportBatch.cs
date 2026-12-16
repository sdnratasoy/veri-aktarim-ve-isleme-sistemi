using CustomerImport.Domain.Entities;

namespace CustomerImport.Application.Processing;

/// <summary>Veritabanına yazılmaya aday, doğrulanmış bir satır.</summary>
public sealed record ImportCandidate(long RowNumber, CustomerRecord Record, string RawContent);

/// <summary>
/// Tek transaction'da yazılacak satır grubu.
/// <see cref="Errors"/> doğrulama hatalarını ve dosya içi mükerrerleri içerir;
/// veritabanı tarafı mevcut kayıtlarla çakışanları ayrıca tespit eder.
/// </summary>
public sealed record ImportBatch(
    Guid JobId,
    IReadOnlyList<ImportCandidate> Candidates,
    IReadOnlyList<ImportRecordError> Errors,
    long RowCount,
    long CheckpointRowNo);
