using System.Text;
using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Infrastructure.Csv;
using Xunit;

namespace CustomerImport.UnitTests.Csv;

public class CustomerCsvReaderTests
{
    private const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date";

    private readonly CustomerCsvReader _reader = new();

    [Fact]
    public async Task ValidateHeader_ThrowsWhenRequiredColumnIsMissing()
    {
        var content = "Customer ID,First Name,Last Name,National ID,Phone,Birth Date,Created Date\n";

        var ex = await Assert.ThrowsAsync<InvalidCsvFormatException>(
            () => _reader.ValidateHeaderAsync(Stream(content), CancellationToken.None));

        Assert.Contains("Email", ex.Message);
    }

    [Fact]
    public async Task ValidateHeader_AcceptsUtf8ByteOrderMark()
    {
        var content = "﻿" + Header + "\n";

        await _reader.ValidateHeaderAsync(Stream(content), CancellationToken.None);
    }

    [Fact]
    public async Task ReadRows_MapsReorderedColumnsAndSemicolonDelimiter()
    {
        var content =
            "email;customer_id;national id;first name;last name;phone;birth date;created date\n" +
            "a@x.com;C-1;10000000146;Ayşe;Yılmaz;05321234567;1990-01-01;2020-01-01\n";

        var rows = await ReadAllAsync(Stream(content));

        Assert.Single(rows);
        Assert.Equal(2, rows[0].RowNumber);
        Assert.Equal("C-1", rows[0].Values[0]);
        Assert.Equal("Ayşe", rows[0].Values[1]);
        Assert.Equal("10000000146", rows[0].Values[3]);
        Assert.Equal("a@x.com", rows[0].Values[4]);
        Assert.Equal("2020-01-01", rows[0].Values[7]);
    }

    [Fact]
    public async Task CountRows_ExcludesHeader()
    {
        var content = Header + "\n" + "a,b,c,d,e,f,g,h\n" + "a,b,c,d,e,f,g,h";

        var count = await _reader.CountRowsAsync(Stream(content), CancellationToken.None);

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task ReadRows_ThrowsForEmptyFile()
    {
        await Assert.ThrowsAsync<InvalidCsvFormatException>(
            () => _reader.ValidateHeaderAsync(Stream(string.Empty), CancellationToken.None));
    }

    private static MemoryStream Stream(string text) => new(Encoding.UTF8.GetBytes(text));

    private async Task<List<CsvRow>> ReadAllAsync(Stream content)
    {
        var rows = new List<CsvRow>();
        await foreach (var row in _reader.ReadRowsAsync(content, CancellationToken.None))
        {
            rows.Add(row);
        }

        return rows;
    }
}
