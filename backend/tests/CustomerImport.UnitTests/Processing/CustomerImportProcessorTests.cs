using System.Text;
using CustomerImport.Application.Options;
using CustomerImport.Application.Processing;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using CustomerImport.Domain.Validation;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.UnitTests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CustomerImport.UnitTests.Processing;

public class CustomerImportProcessorTests
{
    private const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date";
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private readonly InMemoryImportJobRepository _jobs = new();
    private readonly InMemoryFileStorage _storage = new();
    private readonly InMemoryBatchWriter _writer;
    private readonly CustomerImportProcessor _processor;

    public CustomerImportProcessorTests()
    {
        _writer = new InMemoryBatchWriter(_jobs);
        _processor = new CustomerImportProcessor(
            _jobs,
            _writer,
            _storage,
            new CustomerCsvReader(),
            new CustomerRecordValidator(new FixedTimeProvider(Now)),
            new FixedTimeProvider(Now),
            Options.Create(new ImportOptions { BatchSize = 2 }),
            NullLogger<CustomerImportProcessor>.Instance);
    }

    [Fact]
    public async Task MixedFile_ProducesPartiallyCompletedJobWithCorrectCounters()
    {
        var job = AddJob(BuildCsv(
            Row("C-1", "10000000146", "a@x.com"),
            Row("C-2", "12345678950", "b@x.com"),
            Row("C-3", "10000000146", "c@x.com"),
            Row("C-4", "20000000046", "bad-email")));

        await _processor.ProcessAsync(job.Id, CancellationToken.None);

        var result = _jobs.Jobs[job.Id];
        Assert.Equal(ImportStatus.PartiallyCompleted, result.Status);
        Assert.Equal(4, result.TotalRecords);
        Assert.Equal(4, result.ProcessedRecords);
        Assert.Equal(2, result.SuccessfulRecords);
        Assert.Equal(1, result.ErrorRecords);
        Assert.Equal(1, result.DuplicateRecords);
        Assert.NotNull(result.FinishedAt);
    }

    [Fact]
    public async Task ErrorReport_CarriesRowNumbersAndReasons()
    {
        var job = AddJob(BuildCsv(
            Row("C-1", "10000000146", "a@x.com"),
            Row("C-2", "10000000146", "b@x.com")));

        await _processor.ProcessAsync(job.Id, CancellationToken.None);

        var duplicate = Assert.Single(_jobs.Errors);
        Assert.Equal(RecordErrorType.Duplicate, duplicate.ErrorType);
        Assert.Equal(3, duplicate.RowNumber);
        Assert.Contains("C-2", duplicate.RawContent);
    }

    [Fact]
    public async Task ResumesFromCheckpoint_WithoutReprocessingCommittedRows()
    {
        var job = AddJob(BuildCsv(
            Row("C-1", "10000000146", "a@x.com"),
            Row("C-2", "12345678950", "b@x.com"),
            Row("C-3", "20000000046", "c@x.com")));

        // Sunucu kapanmadan önce satır 2 ve 3 kaydedilmiş varsayılır.
        job.Status = ImportStatus.Processing;
        job.ProcessedRecords = 2;
        job.SuccessfulRecords = 2;
        job.CheckpointRowNo = 3;

        await _processor.ProcessAsync(job.Id, CancellationToken.None);

        var result = _jobs.Jobs[job.Id];
        Assert.Equal(ImportStatus.Completed, result.Status);
        Assert.Equal(3, result.ProcessedRecords);
        Assert.Equal(3, result.SuccessfulRecords);
    }

    [Fact]
    public async Task FileMissingRequiredColumn_FailsJobWithReason()
    {
        var csv = "Customer ID,First Name\nC-1,Ayşe\n";
        var job = AddJob(csv);

        await _processor.ProcessAsync(job.Id, CancellationToken.None);

        var result = _jobs.Jobs[job.Id];
        Assert.Equal(ImportStatus.Failed, result.Status);
        Assert.Contains("eksik", result.FailureReason);
    }

    [Fact]
    public async Task HeaderOnlyFile_FailsWithNoRowsReason()
    {
        var job = AddJob(Header + "\n");

        await _processor.ProcessAsync(job.Id, CancellationToken.None);

        var result = _jobs.Jobs[job.Id];
        Assert.Equal(ImportStatus.Failed, result.Status);
        Assert.Equal(ImportJob.NoRowsReason, result.FailureReason);
    }

    [Fact]
    public async Task AlreadyFinishedJob_IsNotProcessedAgain()
    {
        var job = AddJob(BuildCsv(Row("C-1", "10000000146", "a@x.com")));
        job.Status = ImportStatus.Completed;

        await _processor.ProcessAsync(job.Id, CancellationToken.None);

        Assert.Equal(0, job.ProcessedRecords);
    }

    private ImportJob AddJob(string csv)
    {
        var storageKey = Guid.NewGuid().ToString("N") + ".csv";
        var bytes = Encoding.UTF8.GetBytes(csv);
        _storage.Files[storageKey] = bytes;

        var job = ImportJob.Create(Guid.NewGuid(), "customers.csv", storageKey, bytes.Length, Now);
        _jobs.Jobs[job.Id] = job;
        return job;
    }

    private static string BuildCsv(params string[] rows) =>
        string.Join("\n", new[] { Header }.Concat(rows)) + "\n";

    private static string Row(string customerId, string nationalId, string email) =>
        $"{customerId},Ayşe,Yılmaz,{nationalId},{email},05321234567,1990-01-01,2020-01-01";
}
