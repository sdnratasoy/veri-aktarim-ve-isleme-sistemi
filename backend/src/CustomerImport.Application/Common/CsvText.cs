namespace CustomerImport.Application.Common;

/// <summary>Dışa aktarılan CSV dosyaları için güvenli hücre biçimlendirme.</summary>
public static class CsvText
{
    private static readonly char[] SpecialCharacters = { ';', ',', '"', '\r', '\n' };
    private static readonly char[] FormulaTriggers = { '=', '+', '-', '@' };

    /// <summary>
    /// Alanı CSV kurallarına göre kaçışlar. Excel'in formül olarak yorumlamasını
    /// önlemek için =, +, -, @ ile başlayan değerlerin başına tek tırnak eklenir.
    /// </summary>
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var text = Array.IndexOf(FormulaTriggers, value[0]) >= 0 ? "'" + value : value;

        return text.IndexOfAny(SpecialCharacters) >= 0
            ? "\"" + text.Replace("\"", "\"\"") + "\""
            : text;
    }
}
