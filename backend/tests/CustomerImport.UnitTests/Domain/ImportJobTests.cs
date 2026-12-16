using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;
using Xunit;

namespace CustomerImport.UnitTests.Domain;

public class ImportJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(10, 10, 0, ImportStatus.Completed)]
    [InlineData(10, 7, 3, ImportStatus.PartiallyCompleted)]
    [InlineData(10, 0, 10, ImportStatus.Failed)]
    public void Complete_ResolvesFinalStatusFromCounters(long total, long successful, long problematic, ImportStatus expected)
    {
        var job = ImportJob.Create(Guid.NewGuid(), "a.csv", "key.csv", 100, Now);
        job.StartProcessing(total, Now);
        job.SuccessfulRecords = successful;
        job.ErrorRecords = problematic;

        job.Complete(Now);

        Assert.Equal(expected, job.Status);
        Assert.True(job.IsFinished);
        Assert.NotNull(job.FinishedAt);
    }

    [Fact]
    public void Complete_ExplainsWhenFileHasNoRows()
    {
        var job = ImportJob.Create(Guid.NewGuid(), "bos.csv", "key.csv", 10, Now);
        job.StartProcessing(0, Now);

        job.Complete(Now);

        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Equal(ImportJob.NoRowsReason, job.FailureReason);
    }

    [Fact]
    public void Complete_WhenEveryRowIsDuplicate_SaysFileWasProbablyUploadedBefore()
    {
        var job = ImportJob.Create(Guid.NewGuid(), "a.csv", "key.csv", 100, Now);
        job.StartProcessing(9750, Now);
        job.DuplicateRecords = 9750;

        job.Complete(Now);

        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Equal(
            "Hiçbir kayıt aktarılmadı: 9.750 satırın tamamı veritabanında zaten kayıtlı (mükerrer). Bu dosya daha önce yüklenmiş olabilir. Ayrıntılar hata raporunda.",
            job.FailureReason);
    }

    [Fact]
    public void Complete_WithDuplicatesAndInvalidRows_ReportsBothCounts()
    {
        var job = ImportJob.Create(Guid.NewGuid(), "a.csv", "key.csv", 100, Now);
        job.StartProcessing(10000, Now);
        job.DuplicateRecords = 9750;
        job.ErrorRecords = 250;

        job.Complete(Now);

        Assert.Equal(
            "Hiçbir kayıt aktarılmadı: 9.750 satır veritabanında zaten kayıtlı (mükerrer), 250 satır doğrulama kurallarına uymuyor. Bu dosya daha önce yüklenmiş olabilir. Ayrıntılar hata raporunda.",
            job.FailureReason);
    }

    [Fact]
    public void Complete_WhenEveryRowIsInvalid_DoesNotMentionPreviousUpload()
    {
        var job = ImportJob.Create(Guid.NewGuid(), "a.csv", "key.csv", 100, Now);
        job.StartProcessing(1200, Now);
        job.ErrorRecords = 1200;

        job.Complete(Now);

        Assert.Equal(
            "Hiçbir kayıt aktarılmadı: 1.200 satırın tamamı doğrulama kurallarına uymuyor. Ayrıntılar hata raporunda.",
            job.FailureReason);
    }

    [Fact]
    public void Fail_SetsReasonAndFinishesJob()
    {
        var job = ImportJob.Create(Guid.NewGuid(), "a.csv", "key.csv", 10, Now);

        job.Fail("Başlık eksik", Now);

        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Equal("Başlık eksik", job.FailureReason);
        Assert.True(job.IsFinished);
    }

    [Fact]
    public void NewJob_StartsPendingWithCheckpointBeforeFirstDataRow()
    {
        var job = ImportJob.Create(Guid.NewGuid(), "a.csv", "key.csv", 10, Now);

        Assert.Equal(ImportStatus.Pending, job.Status);
        Assert.Equal(1, job.CheckpointRowNo);
        Assert.False(job.IsFinished);
    }
}
