using System.Runtime.CompilerServices;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Common;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using Npgsql;

namespace CustomerImport.Infrastructure.Persistence;

public sealed class PostgresImportJobRepository(NpgsqlDataSource dataSource) : IImportJobRepository
{
    private const string JobColumns =
        "id, file_name, storage_path, file_size_bytes, status, total_records, processed_records, " +
        "successful_records, error_records, duplicate_records, checkpoint_row_no, failure_reason, " +
        "uploaded_at, started_at, finished_at";

    private const string ErrorColumns =
        "id, import_job_id, row_no, error_type, field_name, message, raw_content";

    public async Task AddAsync(ImportJob job, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "INSERT INTO import_jobs (id, file_name, storage_path, file_size_bytes, status, checkpoint_row_no, uploaded_at) " +
            "VALUES (@id, @file_name, @storage_path, @file_size_bytes, @status, @checkpoint_row_no, @uploaded_at)");

        command.Parameters.AddWithValue("id", job.Id);
        command.Parameters.AddWithValue("file_name", job.FileName);
        command.Parameters.AddWithValue("storage_path", job.StoragePath);
        command.Parameters.AddWithValue("file_size_bytes", job.FileSizeBytes);
        command.Parameters.AddWithValue("status", job.Status.ToString());
        command.Parameters.AddWithValue("checkpoint_row_no", job.CheckpointRowNo);
        command.Parameters.AddWithValue("uploaded_at", job.UploadedAt);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<ImportJob?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand($"SELECT {JobColumns} FROM import_jobs WHERE id = @id");
        command.Parameters.AddWithValue("id", id);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? MapJob(reader) : null;
    }

    public async Task SaveStateAsync(ImportJob job, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "UPDATE import_jobs SET status = @status, total_records = @total_records, failure_reason = @failure_reason, " +
            "started_at = @started_at, finished_at = @finished_at WHERE id = @id");

        command.Parameters.AddWithValue("id", job.Id);
        command.Parameters.AddWithValue("status", job.Status.ToString());
        command.Parameters.AddWithValue("total_records", job.TotalRecords);
        command.Parameters.AddWithValue("failure_reason", (object?)job.FailureReason ?? DBNull.Value);
        command.Parameters.AddWithValue("started_at", (object?)job.StartedAt ?? DBNull.Value);
        command.Parameters.AddWithValue("finished_at", (object?)job.FinishedAt ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<PagedResult<ImportJob>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await CountAsync("SELECT COUNT(*) FROM import_jobs", null, cancellationToken);

        await using var command = dataSource.CreateCommand(
            $"SELECT {JobColumns} FROM import_jobs ORDER BY uploaded_at DESC, id LIMIT @take OFFSET @skip");
        command.Parameters.AddWithValue("take", (long)pageSize);
        command.Parameters.AddWithValue("skip", (long)(page - 1) * pageSize);

        var items = new List<ImportJob>(pageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(MapJob(reader));
        }

        return new PagedResult<ImportJob>(items, page, pageSize, total);
    }

    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM import_jobs WHERE id = @id)");
        command.Parameters.AddWithValue("id", id);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task<PagedResult<ImportRecordError>> ListErrorsAsync(Guid jobId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await CountAsync("SELECT COUNT(*) FROM import_record_errors WHERE import_job_id = @job", jobId, cancellationToken);

        await using var command = dataSource.CreateCommand(
            $"SELECT {ErrorColumns} FROM import_record_errors WHERE import_job_id = @job ORDER BY row_no, id LIMIT @take OFFSET @skip");
        command.Parameters.AddWithValue("job", jobId);
        command.Parameters.AddWithValue("take", (long)pageSize);
        command.Parameters.AddWithValue("skip", (long)(page - 1) * pageSize);

        var items = new List<ImportRecordError>(pageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(MapError(reader));
        }

        return new PagedResult<ImportRecordError>(items, page, pageSize, total);
    }

    public async IAsyncEnumerable<ImportRecordError> StreamErrorsAsync(
        Guid jobId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            $"SELECT {ErrorColumns} FROM import_record_errors WHERE import_job_id = @job ORDER BY row_no, id");
        command.Parameters.AddWithValue("job", jobId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            yield return MapError(reader);
        }
    }

    public async Task<IReadOnlyList<Guid>> FindUnfinishedIdsAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT id FROM import_jobs WHERE status IN ('Pending', 'Processing') ORDER BY uploaded_at");

        var ids = new List<Guid>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            ids.Add(reader.GetGuid(0));
        }

        return ids;
    }

    private async Task<long> CountAsync(string sql, Guid? jobId, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(sql);
        if (jobId is { } id)
        {
            command.Parameters.AddWithValue("job", id);
        }

        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static ImportJob MapJob(NpgsqlDataReader reader) =>
        new()
        {
            Id = reader.GetGuid(0),
            FileName = reader.GetString(1),
            StoragePath = reader.GetString(2),
            FileSizeBytes = reader.GetInt64(3),
            Status = Enum.Parse<ImportStatus>(reader.GetString(4)),
            TotalRecords = reader.GetInt64(5),
            ProcessedRecords = reader.GetInt64(6),
            SuccessfulRecords = reader.GetInt64(7),
            ErrorRecords = reader.GetInt64(8),
            DuplicateRecords = reader.GetInt64(9),
            CheckpointRowNo = reader.GetInt64(10),
            FailureReason = reader.IsDBNull(11) ? null : reader.GetString(11),
            UploadedAt = reader.GetFieldValue<DateTimeOffset>(12),
            StartedAt = reader.IsDBNull(13) ? null : reader.GetFieldValue<DateTimeOffset>(13),
            FinishedAt = reader.IsDBNull(14) ? null : reader.GetFieldValue<DateTimeOffset>(14)
        };

    private static ImportRecordError MapError(NpgsqlDataReader reader) =>
        new()
        {
            Id = reader.GetInt64(0),
            ImportJobId = reader.GetGuid(1),
            RowNumber = reader.GetInt64(2),
            ErrorType = Enum.Parse<RecordErrorType>(reader.GetString(3)),
            FieldName = reader.IsDBNull(4) ? null : reader.GetString(4),
            Message = reader.GetString(5),
            RawContent = reader.IsDBNull(6) ? null : reader.GetString(6)
        };
}
