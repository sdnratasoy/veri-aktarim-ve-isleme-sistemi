namespace CustomerImport.Domain.Validation;

/// <summary>
/// T.C. kimlik numarası doğrulaması: 11 haneli, ilk hanesi 0 olmayan ve
/// resmi kontrol hanesi algoritmasına uyan değerler geçerlidir.
/// </summary>
public static class NationalIdValidator
{
    private const int Length = 11;

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length != Length)
        {
            return false;
        }

        var digits = new int[Length];
        for (var i = 0; i < Length; i++)
        {
            var ch = value[i];
            if (ch < '0' || ch > '9')
            {
                return false;
            }

            digits[i] = ch - '0';
        }

        if (digits[0] == 0)
        {
            return false;
        }

        // 10. hane: ((1+3+5+7+9. hanelerin toplamı) * 7 - (2+4+6+8. hanelerin toplamı)) mod 10
        var oddSum = digits[0] + digits[2] + digits[4] + digits[6] + digits[8];
        var evenSum = digits[1] + digits[3] + digits[5] + digits[7];
        var expectedTenth = ((oddSum * 7 - evenSum) % 10 + 10) % 10;
        if (digits[9] != expectedTenth)
        {
            return false;
        }

        // 11. hane: ilk 10 hanenin toplamının mod 10'u
        var firstTenSum = 0;
        for (var i = 0; i < 10; i++)
        {
            firstTenSum += digits[i];
        }

        return digits[10] == firstTenSum % 10;
    }
}
