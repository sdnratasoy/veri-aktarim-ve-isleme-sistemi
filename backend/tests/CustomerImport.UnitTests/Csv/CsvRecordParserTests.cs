using CustomerImport.Domain.Exceptions;
using CustomerImport.Infrastructure.Csv;
using Xunit;

namespace CustomerImport.UnitTests.Csv;

public class CsvRecordParserTests
{
    private static List<CsvRecord> Parse(string text, char delimiter = ',') =>
        CsvRecordParser.Parse(new StringReader(text), delimiter).ToList();

    [Fact]
    public void ParsesRowsWithSequentialRowNumbers()
    {
        var records = Parse("a,b\n1,2\n");

        Assert.Equal(2, records.Count);
        Assert.Equal(1, records[0].RowNumber);
        Assert.Equal(new[] { "a", "b" }, records[0].Fields);
        Assert.Equal(new[] { "1", "2" }, records[1].Fields);
    }

    [Fact]
    public void HandlesQuotedDelimitersAndEscapedQuotes()
    {
        var records = Parse("\"Ali, \"\"Veli\"\"\",x\n");

        Assert.Equal("Ali, \"Veli\"", records[0].Fields[0]);
        Assert.Equal("x", records[0].Fields[1]);
    }

    [Fact]
    public void KeepsLineBreaksInsideQuotedFields()
    {
        var records = Parse("\"satır1\nsatır2\",son\r\n");

        Assert.Single(records);
        Assert.Equal("satır1\nsatır2", records[0].Fields[0]);
        Assert.Equal("son", records[0].Fields[1]);
    }

    [Fact]
    public void SkipsBlankLinesAndSupportsCrLf()
    {
        var records = Parse("a,b\r\n\r\n1,2\r\n\r\n");

        Assert.Equal(2, records.Count);
        Assert.Equal(2, records[1].RowNumber);
    }

    [Fact]
    public void DetectsSemicolonDelimiterFromHeader()
    {
        Assert.Equal(';', CsvRecordParser.DetectDelimiter("Ad;Soyad;Email"));
        Assert.Equal(',', CsvRecordParser.DetectDelimiter("Ad,Soyad,Email"));

        var records = Parse("1;2,5;x\n", ';');
        Assert.Equal(new[] { "1", "2,5", "x" }, records[0].Fields);
    }

    [Fact]
    public void KeepsRawContentOfEachRecord()
    {
        var records = Parse("\"a,b\",c\n");

        Assert.Equal("\"a,b\",c", records[0].RawContent);
    }

    [Fact]
    public void ThrowsWhenQuoteIsNeverClosed()
    {
        Assert.Throws<InvalidCsvFormatException>(() => Parse("\"açık kalan,alan\n"));
    }
}
