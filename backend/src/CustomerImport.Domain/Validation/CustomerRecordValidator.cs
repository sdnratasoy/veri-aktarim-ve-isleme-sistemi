using System.Globalization;
using System.Text.RegularExpressions;
using CustomerImport.Domain.Customers;
using CustomerImport.Domain.Entities;

namespace CustomerImport.Domain.Validation;

/// <summary>
/// Müşteri satırının zorunlu alan, biçim ve iş kurallarını denetler.
/// Tüm alan hataları tek seferde toplanır, böylece kullanıcı bir satırı
/// bir kez düzeltmek için tüm sorunları görür.
/// </summary>
public sealed class CustomerRecordValidator
{
    public const int MinimumBirthYear = 1900;

    private const int MaxCustomerIdLength = 50;
    private const int MaxNameLength = 100;
    private const int MaxEmailLength = 254;

    private static readonly string[] SupportedDateFormats = { "yyyy-MM-dd", "dd.MM.yyyy", "dd/MM/yyyy" };
    private static readonly DateOnly MinimumBirthDate = new(MinimumBirthYear, 1, 1);

    private static readonly Regex CustomerIdPattern = new(@"^[A-Za-z0-9_\-]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex NamePattern = new(@"^\p{L}[\p{L} '\-]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PhonePattern = new(@"^\+?\d{10,15}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly TimeProvider _timeProvider;

    public CustomerRecordValidator(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public RecordValidationResult Validate(RawCustomerFields raw)
    {
        var errors = new List<FieldError>();
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var columns = CustomerCsvSchema.Columns;

        var customerId = raw.CustomerId.Trim();
        var firstName = raw.FirstName.Trim();
        var lastName = raw.LastName.Trim();
        var nationalId = raw.NationalId.Trim();
        var email = raw.Email.Trim().ToLowerInvariant();
        var phone = NormalizePhone(raw.Phone);

        ValidateText(customerId, columns[CustomerCsvSchema.CustomerIdIndex], MaxCustomerIdLength,
            CustomerIdPattern, "Müşteri numarası yalnızca harf, rakam, '-' ve '_' içerebilir.", errors);

        ValidateText(firstName, columns[CustomerCsvSchema.FirstNameIndex], MaxNameLength,
            NamePattern, "Ad yalnızca harf, boşluk, kesme işareti ve tire içerebilir.", errors);

        ValidateText(lastName, columns[CustomerCsvSchema.LastNameIndex], MaxNameLength,
            NamePattern, "Soyad yalnızca harf, boşluk, kesme işareti ve tire içerebilir.", errors);

        if (nationalId.Length == 0)
        {
            errors.Add(Required(columns[CustomerCsvSchema.NationalIdIndex]));
        }
        else if (!NationalIdValidator.IsValid(nationalId))
        {
            errors.Add(new FieldError(columns[CustomerCsvSchema.NationalIdIndex],
                "Geçersiz T.C. kimlik numarası (11 haneli olmalı ve kontrol hanesi doğru olmalıdır)."));
        }

        ValidateText(email, columns[CustomerCsvSchema.EmailIndex], MaxEmailLength,
            EmailPattern, "Geçersiz e-posta formatı.", errors);

        if (phone.Length == 0)
        {
            errors.Add(Required(columns[CustomerCsvSchema.PhoneIndex]));
        }
        else if (!PhonePattern.IsMatch(phone))
        {
            errors.Add(new FieldError(columns[CustomerCsvSchema.PhoneIndex],
                "Telefon numarası 10-15 haneli olmalıdır (başında + kabul edilir)."));
        }

        var birthOk = TryValidateDate(raw.BirthDate, columns[CustomerCsvSchema.BirthDateIndex], errors, out var birthDate);
        var createdOk = TryValidateDate(raw.CreatedDate, columns[CustomerCsvSchema.CreatedDateIndex], errors, out var createdDate);

        if (birthOk && (birthDate < MinimumBirthDate || birthDate > today))
        {
            errors.Add(new FieldError(columns[CustomerCsvSchema.BirthDateIndex],
                $"Doğum tarihi {MinimumBirthYear}-01-01 ile bugün arasında olmalıdır."));
        }

        if (createdOk && createdDate > today)
        {
            errors.Add(new FieldError(columns[CustomerCsvSchema.CreatedDateIndex], "Kayıt tarihi gelecekte olamaz."));
        }

        if (birthOk && createdOk && createdDate < birthDate)
        {
            errors.Add(new FieldError(columns[CustomerCsvSchema.CreatedDateIndex],
                "Kayıt tarihi doğum tarihinden önce olamaz."));
        }

        if (errors.Count > 0)
        {
            return RecordValidationResult.Failure(errors);
        }

        return RecordValidationResult.Success(new CustomerRecord(
            customerId,
            firstName,
            lastName,
            nationalId,
            email,
            phone,
            birthDate,
            createdDate));
    }

    /// <summary>Boşluk, tire ve parantezleri kaldırarak telefon numarasını normalize eder.</summary>
    public static string NormalizePhone(string raw) =>
        new(raw.Where(ch => !" -()".Contains(ch)).ToArray());

    private static void ValidateText(
        string value,
        string field,
        int maxLength,
        Regex pattern,
        string patternMessage,
        List<FieldError> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(Required(field));
        }
        else if (value.Length > maxLength)
        {
            errors.Add(new FieldError(field, $"En fazla {maxLength} karakter olabilir."));
        }
        else if (!pattern.IsMatch(value))
        {
            errors.Add(new FieldError(field, patternMessage));
        }
    }

    private static bool TryValidateDate(string raw, string field, List<FieldError> errors, out DateOnly date)
    {
        var value = raw.Trim();
        if (value.Length == 0)
        {
            errors.Add(Required(field));
            date = default;
            return false;
        }

        if (!DateOnly.TryParseExact(value, SupportedDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            errors.Add(new FieldError(field,
                "Tarih biçimi geçersiz. Desteklenen biçimler: yyyy-MM-dd, dd.MM.yyyy, dd/MM/yyyy."));
            return false;
        }

        return true;
    }

    private static FieldError Required(string field) => new(field, "Zorunlu alan boş bırakılamaz.");
}
