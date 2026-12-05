namespace DojoMaster.Services.Common;

public static class PasswordPolicy
{
    public const int MinStrongLength = 8;

    public static string Sanitize(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var cleaned = new string(raw
            .Where(c => !char.IsControl(c)
                && c != '\u200B'
                && c != '\u200C'
                && c != '\u200D'
                && c != '\uFEFF')
            .ToArray());

        return cleaned.Trim();
    }

    public static (bool IsValid, string? ErrorCode, string? ErrorMessage) ValidateStrongPassword(string sanitizedPassword)
    {
        if (string.IsNullOrEmpty(sanitizedPassword) || sanitizedPassword.Length < MinStrongLength)
        {
            return (
                false,
                "PASSWORD_POLICY_VIOLATION",
                "A nova senha deve ter pelo menos 8 caracteres, incluindo letras e números.");
        }

        var hasLetter = sanitizedPassword.Any(char.IsLetter);
        var hasDigit = sanitizedPassword.Any(char.IsDigit);

        if (!hasLetter || !hasDigit)
        {
            return (
                false,
                "PASSWORD_POLICY_VIOLATION",
                "A nova senha deve conter pelo menos uma letra e um número.");
        }

        return (true, null, null);
    }
}
