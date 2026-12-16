using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Processing;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using Npgsql;

namespace CustomerImport.Infrastructure.Persistence;

/// <summary>
/// Bir satır grubunu tek transaction'da yazar. Müşteriler toplu (unnest) olarak eklenir;
/// <c>ON CONFLICT DO NOTHING</c> ile veritabanındaki mevcut kayıtlarla çakışanlar atlanır ve
/// mükerrer olarak raporlanır. Bu sayede iki dosya aynı anda işlense bile tutarlılık korunur.
/// </summary>
public sealed class PostgresImportBatchWriter(NpgsqlDataSource dataSource) : IImportBatchWriter
{
    private const string InsertCustomersSql =
        "INSERT INTO customers (customer_id, first_name, last_name, national_id, email, phone, birth_date, created_date, source_job_id) " +
        "SELECT t.customer_id, t.first_name, t.last_name, t.national_id, t.email, t.phone, t.birth_date, t.created_date, @job_id " +
        "FROM unnest(@customer_ids, @first_names, @last_names, @national_ids, @emails, @phones, @birth_dates, @created_dates) " +
        "AS t(customer_id, first_name, last_name, national_id, email, phone, birth_date, created_date) " +
        "ON CONFLICT DO NOTHING " +
        "RETURNING national_id";

    private const string InsertErrorsSql =
        "INSERT INTO import_record_errors (import_job_id, row_no, error_type, field_name, message, raw_content) " +
        "SELECT @job_id, t.row_no, t.error_type, t.field_name, t.message, t.raw_content " +
        "FROM unnest(@row_nos, @error_types, @field_names, @messages, @raw_contents) " +
        "AS t(row_no, error_type, field_name, message, raw_content)";

    private const string UpdateCountersSql =
        "UPDATE import_jobs SET " +
        "processed_records = processed_records + @processed, " +
        "successful_records = successful_records + @successful, " +
        "error_records = error_records + @errors, " +
        "duplicate_records = duplicate_records + @duplicates, " +
        "checkpoint_row_no = @checkpoint " +
        "WHERE id = @job_id";

    public async Task WriteAsync(ImportBatch batch, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var insertedNationalIds = await InsertCustomersAsync(connection, transaction, batch, cancellationToken);

        var databaseDuplicates = batch.Candidates
            .Where(candidate => !insertedNationalIds.Contains(candidate.Record.NationalId))
            .Select(candidate => ImportRecordError.Duplicate(batch.JobId, candidate.RowNumber, candidate.RawContent));

        var allErrors = batch.Errors.Concat(databaseDuplicates).ToList();
        await InsertErrorsAsync(connection, transaction, batch.JobId, allErrors, cancellationToken);

        var validationErrors = allErrors.Count(error => error.ErrorType == RecordErrorType.Validation);
        var duplicates = allErrors.Count - validationErrors;

        await using (var counters = new NpgsqlCommand(UpdateCountersSql, connection, transaction))
        {
            counters.Parameters.AddWithValue("job_id", batch.JobId);
            counters.Parameters.AddWithValue("processed", batch.RowCount);
            counters.Parameters.AddWithValue("successful", (long)insertedNationalIds.Count);
            counters.Parameters.AddWithValue("errors", (long)validationErrors);
            counters.Parameters.AddWithValue("duplicates", (long)duplicates);
            counters.Parameters.AddWithValue("checkpoint", batch.CheckpointRowNo);
            await counters.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<HashSet<string>> InsertCustomersAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ImportBatch batch,
        CancellationToken cancellationToken)
    {
        var inserted = new HashSet<string>(StringComparer.Ordinal);
        if (batch.Candidates.Count == 0)
        {
            return inserted;
        }

        var records = batch.Candidates.Select(candidate => candidate.Record).ToList();

        await using var command = new NpgsqlCommand(InsertCustomersSql, connection, transaction);
        command.Parameters.AddWithValue("job_id", batch.JobId);
        command.Parameters.AddWithValue("customer_ids", records.Select(r => r.CustomerId).ToArray());
        command.Parameters.AddWithValue("first_names", records.Select(r => r.FirstName).ToArray());
        command.Parameters.AddWithValue("last_names", records.Select(r => r.LastName).ToArray());
        command.Parameters.AddWithValue("national_ids", records.Select(r => r.NationalId).ToArray());
        command.Parameters.AddWithValue("emails", records.Select(r => r.Email).ToArray());
        command.Parameters.AddWithValue("phones", records.Select(r => r.Phone).ToArray());
        command.Parameters.AddWithValue("birth_dates", records.Select(r => r.BirthDate).ToArray());
        command.Parameters.AddWithValue("created_dates", records.Select(r => r.CreatedDate).ToArray());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            inserted.Add(reader.GetString(0));
        }

        return inserted;
    }

    private static async Task InsertErrorsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid jobId,
        List<ImportRecordError> errors,
        CancellationToken cancellationToken)
    {
        if (errors.Count == 0)
        {
            return;
        }

        await using var command = new NpgsqlCommand(InsertErrorsSql, connection, transaction);
        command.Parameters.AddWithValue("job_id", jobId);
        command.Parameters.AddWithValue("row_nos", errors.Select(e => e.RowNumber).ToArray());
        command.Parameters.AddWithValue("error_types", errors.Select(e => e.ErrorType.ToString()).ToArray());
        command.Parameters.AddWithValue("field_names", errors.Select(e => e.FieldName).ToArray());
        command.Parameters.AddWithValue("messages", errors.Select(e => e.Message).ToArray());
        command.Parameters.AddWithValue("raw_contents", errors.Select(e => e.RawContent).ToArray());

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
