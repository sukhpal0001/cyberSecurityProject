using System.Text;

namespace SecureShareHubAspNet.Services;

public static class InputSanitizer
{
    public static string NormalizeUsername(string value)
    {
        return Normalize(value, 50, allowAngleBrackets: false);
    }

    public static string NormalizeDisplayName(string value, string fallback)
    {
        var normalized = Normalize(value, 120, allowAngleBrackets: true)
            .Replace("../", "", StringComparison.Ordinal)
            .Replace("..\\", "", StringComparison.Ordinal)
            .Replace("/", "-", StringComparison.Ordinal)
            .Replace("\\", "-", StringComparison.Ordinal);

        return string.IsNullOrWhiteSpace(normalized) ? fallback : normalized;
    }

    public static string NormalizeSearchTerm(string value)
    {
        return Normalize(value, 100, allowAngleBrackets: false);
    }

    private static string Normalize(string value, int maxLength, bool allowAngleBrackets)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Trim().Length);
        foreach (var ch in value.Trim())
        {
            if (char.IsControl(ch))
            {
                continue;
            }

            if (!allowAngleBrackets && (ch == '<' || ch == '>'))
            {
                continue;
            }

            builder.Append(ch);
        }

        var normalized = builder.ToString().Trim();
        return normalized.Length > maxLength ? normalized[..maxLength] : normalized;
    }
}
