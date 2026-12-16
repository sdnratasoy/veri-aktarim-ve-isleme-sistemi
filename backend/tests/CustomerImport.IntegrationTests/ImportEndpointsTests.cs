using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.IntegrationTests.Support;
using Xunit;

namespace CustomerImport.IntegrationTests;

public sealed class ImportEndpointsTests : IClassFixture<PostgresFixture>, IDisposable
{
    private const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static int _sequence = 1000;

    private readonly ImportApiFactory _factory;
    private readonly HttpClient _client;

    public ImportEndpointsTests(PostgresFixture database)
    {
        _factory = new ImportApiFactory(database.ConnectionString);
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Upload_MixedFile_IsPartiallyCompletedAndErrorsAreReported()
    {
        var first = NextNationalId();
        var second = NextNationalId();
        var csv = BuildCsv(
            Row("IT-1", first, "it1@test.dev"),
            Row("IT-2", second, "it2@test.dev"),
            "IT-3,Ayşe,Yılmaz,12345678901,it3@test.dev,05321234567,1990-01-01,2020-01-01",
            Row("IT-4", first, "it4@test.dev"));

        var accepted = await UploadAsync("karisik.csv", csv);
        var job = await WaitForCompletionAsync(accepted.Id);

        Assert.Equal("PartiallyCompleted", job.Status);
        Assert.Equal(4, job.TotalRecords);
        Assert.Equal(4, job.ProcessedRecords);
        Assert.Equal(2, job.SuccessfulRecords);
        Assert.Equal(1, job.ErrorRecords);
        Assert.Equal(1, job.DuplicateRecords);

        var errors = await _client.GetFromJsonAsync<PagedResult<ImportErrorDto>>(
            $"/api/imports/{accepted.Id}/errors", JsonOptions);
        Assert.NotNull(errors);
        Assert.Equal(2, errors.TotalCount);
        Assert.Contains(errors.Items, e => e.RowNumber == 4 && e.ErrorType == "Validation");
        Assert.Contains(errors.Items, e => e.RowNumber == 5 && e.ErrorType == "Duplicate");
    }

    [Fact]
    public async Task ErrorReport_CanBeExportedAsCsv()
    {
        var first = NextNationalId();
        var csv = BuildCsv(
            Row("EX-1", first, "ex1@test.dev"),
            Row("EX-2", first, "ex2@test.dev"));

        var accepted = await UploadAsync("disa-aktar.csv", csv);
        await WaitForCompletionAsync(accepted.Id);

        var export = await _client.GetAsync($"/api/imports/{accepted.Id}/errors/export");

        export.EnsureSuccessStatusCode();
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        var body = await export.Content.ReadAsStringAsync();
        Assert.Contains("Mükerrer", body);
        Assert.Equal(2, body.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task SameRowsUploadedAgain_FailsWithNothingImported()
    {
        var csv = BuildCsv(Row("RE-1", NextNationalId(), "re1@test.dev"));

        var first = await UploadAsync("ilk.csv", csv);
        Assert.Equal("Completed", (await WaitForCompletionAsync(first.Id)).Status);

        var second = await UploadAsync("ikinci.csv", csv);
        var job = await WaitForCompletionAsync(second.Id);

        Assert.Equal("Failed", job.Status);
        Assert.Contains("Hiçbir kayıt", job.FailureReason);
        Assert.Contains("daha önce yüklenmiş olabilir", job.FailureReason);
    }

    [Fact]
    public async Task UploadWithoutCsvExtension_ReturnsBadRequest()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(Header + "\n")), "file", "veri.txt");

        var response = await _client.PostAsync("/api/imports", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UploadMissingRequiredColumn_ReturnsBadRequest()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("Customer ID,First Name\nC-1,Ayşe\n")), "file", "eksik.csv");

        var response = await _client.PostAsync("/api/imports", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownImportId_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/imports/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ImportList_ReturnsPagedHistory()
    {
        var accepted = await UploadAsync("gecmis.csv", BuildCsv(Row("HS-1", NextNationalId(), "hs1@test.dev")));
        await WaitForCompletionAsync(accepted.Id);

        var list = await _client.GetFromJsonAsync<PagedResult<ImportJobDto>>("/api/imports?page=1&pageSize=5", JsonOptions);

        Assert.NotNull(list);
        Assert.True(list.TotalCount >= 1);
        Assert.Contains(list.Items, job => job.Id == accepted.Id);
    }

    private async Task<ImportJobDto> UploadAsync(string fileName, string csv)
    {
        using var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        part.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(part, "file", fileName);

        var response = await _client.PostAsync("/api/imports", form);
        response.EnsureSuccessStatusCode();

        var job = await response.Content.ReadFromJsonAsync<ImportJobDto>(JsonOptions);
        return job ?? throw new InvalidOperationException("Yükleme yanıtı boş döndü.");
    }

    private async Task<ImportJobDto> WaitForCompletionAsync(Guid id)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var job = await _client.GetFromJsonAsync<ImportJobDto>($"/api/imports/{id}", JsonOptions);
            if (job is not null && job.Status is not ("Pending" or "Processing"))
            {
                return job;
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"İçe aktarma {id} zamanında tamamlanmadı.");
            }

            await Task.Delay(200);
        }
    }

    private static string NextNationalId() => ValidNationalId(Interlocked.Increment(ref _sequence));

    /// <summary>Verilen tohumdan kontrol hanelerini hesaplayarak geçerli bir T.C. kimlik no üretir.</summary>
    private static string ValidNationalId(int seed)
    {
        var baseText = (100_000_000 + seed).ToString(CultureInfo.InvariantCulture);
        var digits = baseText.Select(c => c - '0').ToArray();

        var oddSum = digits[0] + digits[2] + digits[4] + digits[6] + digits[8];
        var evenSum = digits[1] + digits[3] + digits[5] + digits[7];
        var tenth = ((oddSum * 7 - evenSum) % 10 + 10) % 10;
        var eleventh = (digits.Sum() + tenth) % 10;

        return baseText + tenth.ToString(CultureInfo.InvariantCulture) + eleventh.ToString(CultureInfo.InvariantCulture);
    }

    private static string BuildCsv(params string[] rows) =>
        string.Join("\n", new[] { Header }.Concat(rows)) + "\n";

    private static string Row(string customerId, string nationalId, string email) =>
        $"{customerId},Ayşe,Yılmaz,{nationalId},{email},05321234567,1990-01-01,2020-01-01";
}
