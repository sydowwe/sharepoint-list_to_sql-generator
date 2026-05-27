namespace SharePointToPostgresMigrator.Transforms;

public static class TransformRegistry
{
    public static ITransform Resolve(string name)
    {
        if (name.StartsWith("case:", StringComparison.OrdinalIgnoreCase))
            return new CaseTransform(name.Substring(5).ToLowerInvariant());
        return name.ToLowerInvariant() switch
        {
            "trim" => new TrimTransform(),
            "collapsewhitespace" => new CollapseWhitespaceTransform(),
            "normalizeunicode" => new UnicodeNormalizeTransform(),
            "stripcontrolchars" => new StripControlCharsTransform(),
            "stripzerowidth" => new StripZeroWidthTransform(),
            "striphtml" => new HtmlStripTransform(),
            "decodehtmlentities" => new DecodeHtmlEntitiesTransform(),
            "smartquotestoascii" => new SmartQuotesToAsciiTransform(),
            _ => throw new ArgumentException($"Unknown transform '{name}'")
        };
    }

    public static IReadOnlyList<ITransform> ResolveAll(IEnumerable<string> names)
        => names.Select(Resolve).ToList();

    public static string? ApplyAll(string? value, IReadOnlyList<ITransform> transforms)
    {
        foreach (var t in transforms)
            value = t.Apply(value);
        return value;
    }
}
