using CustomerImport.Domain.Customers;
using CustomerImport.Domain.Validation;
using CustomerImport.UnitTests.Support;
using Xunit;

namespace CustomerImport.UnitTests.Validation;

public class CustomerRecordValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private readonly CustomerRecordValidator _validator = new(new FixedTimeProvider(Now));

    private static RawCustomerFields ValidFields() => new(
        "CUST-1001",
        "Ayşe",
        "Yılmaz",
        "10000000146",
        "Ayse.Yilmaz@Example.com",
        "+90 532 123 45 67",
        "1990-05-12",
        "15.03.2020");

    [Fact]
    public void ValidRow_IsNormalized()
    {
        var result = _validator.Validate(ValidFields());

        Assert.True(result.IsValid);
        Assert.Equal("ayse.yilmaz@example.com", result.Record!.Email);
        Assert.Equal("+905321234567", result.Record.Phone);
        Assert.Equal(new DateOnly(1990, 5, 12), result.Record.BirthDate);
        Assert.Equal(new DateOnly(2020, 3, 15), result.Record.CreatedDate);
    }

    [Fact]
    public void InvalidEmail_IsReportedOnEmailField()
    {
        var result = _validator.Validate(ValidFields() with { Email = "gecersiz" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Field == "Email");
    }

    [Fact]
    public void FutureBirthDate_IsRejected()
    {
        var result = _validator.Validate(ValidFields() with { BirthDate = "2030-01-01" });

        Assert.Contains(result.Errors, e => e.Field == "Birth Date");
    }

    [Fact]
    public void CreatedBeforeBirth_IsRejected()
    {
        var result = _validator.Validate(ValidFields() with { BirthDate = "2000-01-01", CreatedDate = "1999-01-01" });

        Assert.Contains(result.Errors, e => e.Field == "Created Date");
    }

    [Fact]
    public void UnsupportedDateFormat_IsRejected()
    {
        var result = _validator.Validate(ValidFields() with { BirthDate = "2020/01/01" });

        Assert.Contains(result.Errors, e => e.Field == "Birth Date");
    }

    [Fact]
    public void MultipleProblems_AreCollectedInOneResult()
    {
        var result = _validator.Validate(ValidFields() with { NationalId = "1", LastName = "" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Field == "National ID");
        Assert.Contains(result.Errors, e => e.Field == "Last Name");
    }

    [Theory]
    [InlineData("+90 (532) 123-45-67", "+905321234567")]
    [InlineData("0532 123 45 67", "05321234567")]
    public void NormalizePhone_RemovesSeparators(string raw, string expected)
    {
        Assert.Equal(expected, CustomerRecordValidator.NormalizePhone(raw));
    }
}
