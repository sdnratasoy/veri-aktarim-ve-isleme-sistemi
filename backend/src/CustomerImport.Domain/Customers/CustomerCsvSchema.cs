using System.Text;

namespace CustomerImport.Domain.Customers;

/// <summary>
/// Müşteri CSV dosyasının kolon sözleşmesi. Başlık adları büyük/küçük harf,
/// boşluk ve alt çizgi farkı gözetilmeden eşleştirilir ("Customer ID" = "customer_id").
/// </summary>
public static class CustomerCsvSchema
{
    public const int CustomerIdIndex = 0;
    public const int FirstNameIndex = 1;
    public const int LastNameIndex = 2;
    public const int NationalIdIndex = 3;
    public const int EmailIndex = 4;
    public const int PhoneIndex = 5;
    public const int BirthDateIndex = 6;
    public const int CreatedDateIndex = 7;

    public static readonly IReadOnlyList<string> Columns = new[]
    {
        "Customer ID",
        "First Name",
        "Last Name",
        "National ID",
        "Email",
        "Phone",
        "Birth Date",
        "Created Date"
    };

    public static readonly IReadOnlyList<string> NormalizedColumns =
        Columns.Select(Normalize).ToArray();

    public static string Normalize(string header)
    {
        var builder = new StringBuilder(header.Length);
        foreach (var ch in header)
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    /// <summary>Kolon sırası <see cref="Columns"/> ile aynı olan değer listesinden ham alanları üretir.</summary>
    public static RawCustomerFields ToFields(IReadOnlyList<string> values) =>
        new(
            values[CustomerIdIndex],
            values[FirstNameIndex],
            values[LastNameIndex],
            values[NationalIdIndex],
            values[EmailIndex],
            values[PhoneIndex],
            values[BirthDateIndex],
            values[CreatedDateIndex]);
}

/// <summary>CSV satırından okunmuş, henüz doğrulanmamış ham alanlar.</summary>
public sealed record RawCustomerFields(
    string CustomerId,
    string FirstName,
    string LastName,
    string NationalId,
    string Email,
    string Phone,
    string BirthDate,
    string CreatedDate);
