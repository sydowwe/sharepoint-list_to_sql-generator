using System.Globalization;

namespace SharePointToPostgresMigrator.Coercion;

public static class SlovakLocale
{
    private static readonly char[] CurrencyChars = { '€', '$', '£', '¥', 'C', 'Z', 'K', 'k', 'č', '.', ',' };

    public static string StripCurrency(string value)
    {
        var trimmed = value.Trim();
        // Strip a trailing currency token like "€", "EUR", "Kč" — keep digits, separators, and minus
        var sb = new System.Text.StringBuilder();
        foreach (var c in trimmed)
        {
            if (char.IsDigit(c) || c == ',' || c == '.' || c == '-' || c == '+' || c == ' ') sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    public static bool TryParseDecimal(string? value, CultureInfo culture, out decimal result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var cleaned = StripCurrency(value).Replace(" ", "");
        if (decimal.TryParse(cleaned, NumberStyles.Number, culture, out result)) return true;
        if (decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out result)) return true;
        return false;
    }

    public static bool TryParseDateTime(string? value, CultureInfo culture, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (DateTime.TryParse(value, culture, DateTimeStyles.AssumeLocal, out result)) return true;
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out result)) return true;
        return false;
    }
}
