using System.Runtime.CompilerServices;
using System.Text;
using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Customers;
using CustomerImport.Domain.Exceptions;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// Müşteri CSV'sini okur. Başlık adları esnek eşleştirilir, kolon sırası serbesttir,
/// ayırıcı virgül veya noktalı virgül olabilir ve UTF-8 BOM desteklenir.
/// </summary>
public sealed class CustomerCsvReader : ICsvRecordReader
{
    private const int BufferSize = 81920;
    private const int CancellationCheckInterval = 1000;

    public async Task ValidateHeaderAsync(Stream content, CancellationToken cancellationToken)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = OpenAt(content, out var delimiter);
        using var records = CsvRecordParser.Parse(reader, delimiter).GetEnumerator();

        if (!records.MoveNext())
        {
            throw new InvalidCsvFormatException("Dosya boş; başlık satırı bulunamadı.");
        }

        ResolveColumnIndexes(records.Current.Fields);
    }

    public async Task<long> CountRowsAsync(Stream content, CancellationToken cancellationToken)
    {
        await Task.Yield();

        using var reader = OpenAt(content, out var delimiter);

        long count = 0;
        var isHeader = true;
        foreach (var record in CsvRecordParser.Parse(reader, delimiter))
        {
            if (isHeader)
            {
                isHeader = false;
                continue;
            }

            count++;
            if (count % CancellationCheckInterval == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        return count;
    }

    public async IAsyncEnumerable<CsvRow> ReadRowsAsync(
        Stream content,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();

        using var reader = OpenAt(content, out var delimiter);
        using var records = CsvRecordParser.Parse(reader, delimiter).GetEnumerator();

        if (!records.MoveNext())
        {
            throw new InvalidCsvFormatException("Dosya boş; başlık satırı bulunamadı.");
        }

        var indexes = ResolveColumnIndexes(records.Current.Fields);

        long produced = 0;
        while (records.MoveNext())
        {
            var record = records.Current;
            var values = new string[indexes.Length];

            for (var i = 0; i < indexes.Length; i++)
            {
                var position = indexes[i];
                values[i] = position < record.Fields.Length ? record.Fields[position].Trim() : string.Empty;
            }

            if (++produced % CancellationCheckInterval == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            yield return new CsvRow(record.RowNumber, record.RawContent, values);
        }
    }

    /// <summary>Her zorunlu kolon için başlıktaki konumunu bulur; eksik kolon varsa ayrıntılı hata üretir.</summary>
    private static int[] ResolveColumnIndexes(IReadOnlyList<string> headerFields)
    {
        var normalized = headerFields.Select(CustomerCsvSchema.Normalize).ToList();
        var indexes = new int[CustomerCsvSchema.Columns.Count];
        var missing = new List<string>();

        for (var i = 0; i < indexes.Length; i++)
        {
            indexes[i] = normalized.IndexOf(CustomerCsvSchema.NormalizedColumns[i]);
            if (indexes[i] < 0)
            {
                missing.Add(CustomerCsvSchema.Columns[i]);
            }
        }

        if (missing.Count > 0)
        {
            throw new InvalidCsvFormatException(
                $"Başlık satırında zorunlu kolon(lar) eksik: {string.Join(", ", missing)}");
        }

        return indexes;
    }

    /// <summary>Akışı başa sarar, ayırıcıyı başlıktan belirler ve okuyucuyu döndürür.</summary>
    private static StreamReader OpenAt(Stream content, out char delimiter)
    {
        content.Seek(0, SeekOrigin.Begin);
        using (var probe = new StreamReader(content, Encoding.UTF8, true, BufferSize, leaveOpen: true))
        {
            delimiter = CsvRecordParser.DetectDelimiter(probe.ReadLine() ?? string.Empty);
        }

        content.Seek(0, SeekOrigin.Begin);
        return new StreamReader(content, Encoding.UTF8, true, BufferSize, leaveOpen: true);
    }
}
