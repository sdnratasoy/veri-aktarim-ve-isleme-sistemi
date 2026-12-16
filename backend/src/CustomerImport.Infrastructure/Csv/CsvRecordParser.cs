using System.Text;
using CustomerImport.Domain.Exceptions;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>Ayrıştırılmış tek bir CSV kaydı. <paramref name="RowNumber"/> başlık için 1'dir.</summary>
public sealed record CsvRecord(long RowNumber, string[] Fields, string RawContent);

/// <summary>
/// RFC 4180'e uyan, akış tabanlı CSV ayrıştırıcı. Tırnaklı alanlar, tırnak kaçışı (""),
/// alan içinde satır sonu, CRLF/LF satır sonları ve boş satırların atlanması desteklenir.
/// Bellek kullanımı satır uzunluğuyla sınırlıdır; dosya tamamen okunmaz.
/// </summary>
public static class CsvRecordParser
{
    public static char DetectDelimiter(string headerLine)
    {
        var semicolons = headerLine.Count(ch => ch == ';');
        var commas = headerLine.Count(ch => ch == ',');
        return semicolons > commas ? ';' : ',';
    }

    public static IEnumerable<CsvRecord> Parse(TextReader reader, char delimiter)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var raw = new StringBuilder();
        var inQuotes = false;
        long recordNumber = 0;

        int next;
        while ((next = reader.Read()) != -1)
        {
            var ch = (char)next;

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        field.Append('"');
                        raw.Append("\"\"");
                    }
                    else
                    {
                        inQuotes = false;
                        raw.Append('"');
                    }
                }
                else
                {
                    field.Append(ch);
                    raw.Append(ch);
                }

                continue;
            }

            if (ch == '\r' || ch == '\n')
            {
                if (ch == '\r' && reader.Peek() == '\n')
                {
                    reader.Read();
                }

                fields.Add(field.ToString());
                if (!IsBlank(fields, raw))
                {
                    yield return new CsvRecord(++recordNumber, fields.ToArray(), raw.ToString());
                }

                fields.Clear();
                field.Clear();
                raw.Clear();
                continue;
            }

            if (ch == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
                raw.Append(ch);
                continue;
            }

            if (ch == '"' && field.Length == 0)
            {
                inQuotes = true;
                raw.Append(ch);
                continue;
            }

            field.Append(ch);
            raw.Append(ch);
        }

        if (inQuotes)
        {
            throw new InvalidCsvFormatException(
                $"Dosya sonunda kapatılmamış tırnak işareti var (satır {recordNumber + 1}).");
        }

        fields.Add(field.ToString());
        if (!IsBlank(fields, raw))
        {
            yield return new CsvRecord(++recordNumber, fields.ToArray(), raw.ToString());
        }
    }

    private static bool IsBlank(List<string> fields, StringBuilder raw) =>
        fields.Count == 1 && fields[0].Length == 0 && raw.Length == 0;
}
