using System.Text.RegularExpressions;

namespace DataPdAI.Gateway.Services;

public static class PhoneNormalizer
{
    private static readonly Regex IranianMobile = new(
        @"^09\d{9}$",
        RegexOptions.Compiled);

    public static bool TryNormalize(string? phoneNumber, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(phoneNumber))
            return false;

        var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
            return false;

        if (digits.StartsWith("98", StringComparison.Ordinal) && digits.Length >= 12)
            digits = digits[2..];

        if (digits.Length == 10 && digits[0] == '9')
            digits = "0" + digits;

        if (!IranianMobile.IsMatch(digits))
            return false;

        normalized = digits;
        return true;
    }

    public static string Mask(string phoneNumber)
    {
        if (string.IsNullOrEmpty(phoneNumber) || phoneNumber.Length < 6)
            return "****";

        return phoneNumber[..2] + new string('*', phoneNumber.Length - 6) + phoneNumber[^4..];
    }
}
