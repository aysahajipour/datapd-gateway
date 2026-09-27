namespace DataPdAI.Gateway.Services.Sms;

/// <summary>
/// Normalizes Iranian mobiles for SMS.ir (10 digits starting with 9).
/// </summary>
public static class SmsIrMobileNormalizer
{
    public static string Normalize(string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
            throw new SmsDeliveryException("Destination is required.", StatusCodes.Status400BadRequest);

        var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
            throw new SmsDeliveryException("Destination is required.", StatusCodes.Status400BadRequest);

        if (digits.StartsWith("98", StringComparison.Ordinal) && digits.Length >= 12)
            digits = digits[2..];

        if (digits.StartsWith('0') && digits.Length == 11)
            digits = digits[1..];

        if (digits.Length != 10 || digits[0] != '9')
            throw new SmsDeliveryException("Invalid mobile number format.", StatusCodes.Status400BadRequest);

        return digits;
    }

    public static bool TryNormalize(string? phoneNumber, out string normalized)
    {
        normalized = string.Empty;
        try
        {
            normalized = Normalize(phoneNumber ?? string.Empty);
            return true;
        }
        catch (SmsDeliveryException)
        {
            return false;
        }
    }

    public static string Mask(string normalizedMobile)
    {
        if (normalizedMobile.Length < 4)
            return "****";

        return new string('*', normalizedMobile.Length - 4) + normalizedMobile[^4..];
    }
}
