using System.Globalization;
using System.Text;

namespace SharePointToPostgresMigrator.Sql;

public static class SqlLiteral
{
    public static string Format(object? value) => value switch
    {
        null => "NULL",
        string s => FormatString(s),
        bool b => b ? "TRUE" : "FALSE",
        DateTime dt => "'" + dt.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "'::timestamptz",
        DateOnly d => "'" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'::date",
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        double dbl => dbl.ToString("R", CultureInfo.InvariantCulture),
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        int i => i.ToString(CultureInfo.InvariantCulture),
        Guid g => "'" + g.ToString() + "'",
        _ => FormatString(value.ToString() ?? "")
    };

    public static string FormatString(string s)
    {
        var sb = new StringBuilder(s.Length + 4);
        bool needsEscape = false;
        foreach (var c in s)
        {
            if (c == '\\' || c == '\b' || c == '\f' || c == '\n' || c == '\r' || c == '\t') { needsEscape = true; break; }
        }
        if (needsEscape) sb.Append('E');
        sb.Append('\'');
        foreach (var c in s)
        {
            switch (c)
            {
                case '\'': sb.Append("''"); break;
                case '\\' when needsEscape: sb.Append("\\\\"); break;
                case '\n' when needsEscape: sb.Append("\\n"); break;
                case '\r' when needsEscape: sb.Append("\\r"); break;
                case '\t' when needsEscape: sb.Append("\\t"); break;
                case '\b' when needsEscape: sb.Append("\\b"); break;
                case '\f' when needsEscape: sb.Append("\\f"); break;
                default: sb.Append(c); break;
            }
        }
        sb.Append('\'');
        return sb.ToString();
    }
}
