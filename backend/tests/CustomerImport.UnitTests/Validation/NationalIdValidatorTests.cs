using CustomerImport.Domain.Validation;
using Xunit;

namespace CustomerImport.UnitTests.Validation;

public class NationalIdValidatorTests
{
    [Theory]
    [InlineData("10000000146")]
    [InlineData("12345678950")]
    [InlineData("20000000046")]
    public void AcceptsNumbersThatPassChecksumAlgorithm(string value)
    {
        Assert.True(NationalIdValidator.IsValid(value));
    }

    [Theory]
    [InlineData("12345678901")]
    [InlineData("10000000147")]
    [InlineData("01234567890")]
    [InlineData("1000000014")]
    [InlineData("1000000014a")]
    [InlineData("")]
    [InlineData(null)]
    public void RejectsInvalidShapeOrChecksum(string? value)
    {
        Assert.False(NationalIdValidator.IsValid(value));
    }
}
