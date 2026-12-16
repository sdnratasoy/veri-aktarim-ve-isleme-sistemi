using CustomerImport.Application.Common;
using Xunit;

namespace CustomerImport.UnitTests.Common;

public class CsvTextTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("basit", "basit")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("say \"x\"", "\"say \"\"x\"\"\"")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    public void Escape_QuotesSpecialCharactersAndNeutralizesFormulas(string? input, string expected)
    {
        Assert.Equal(expected, CsvText.Escape(input));
    }
}
