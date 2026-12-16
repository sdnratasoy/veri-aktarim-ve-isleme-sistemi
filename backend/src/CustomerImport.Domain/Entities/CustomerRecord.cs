namespace CustomerImport.Domain.Entities;

/// <summary>Doğrulanmış ve normalize edilmiş müşteri kaydı. Veritabanına yazılabilir durumdadır.</summary>
public sealed record CustomerRecord(
    string CustomerId,
    string FirstName,
    string LastName,
    string NationalId,
    string Email,
    string Phone,
    DateOnly BirthDate,
    DateOnly CreatedDate);
