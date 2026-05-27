using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Humanizer;

namespace SharePointToPostgresMigrator.Transforms;

public sealed class TrimTransform : ITransform
{
    public string? Apply(string? value) => value?.Trim();
}

public sealed class CollapseWhitespaceTransform : ITransform
{
    private static readonly Regex Ws = new(@"\s+", RegexOptions.Compiled);
    public string? Apply(string? value) => value is null ? null : Ws.Replace(value, " ");
}

public sealed class UnicodeNormalizeTransform : ITransform
{
    public string? Apply(string? value) => value?.Normalize(NormalizationForm.FormC);
}

public sealed class StripControlCharsTransform : ITransform
{
    public string? Apply(string? value)
    {
        if (value is null) return null;
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c == '\t' || c == '\n' || c == '\r') { sb.Append(c); continue; }
            if (char.IsControl(c)) continue;
            sb.Append(c);
        }
        return sb.ToString();
    }
}

public sealed class StripZeroWidthTransform : ITransform
{
    public string? Apply(string? value)
    {
        if (value is null) return null;
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is '​' or '‌' or '‍' or '﻿') continue;
            sb.Append(c);
        }
        return sb.ToString();
    }
}

public sealed class HtmlStripTransform : ITransform
{
    public string? Apply(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var doc = new HtmlDocument();
        doc.LoadHtml(value);
        return WebUtility.HtmlDecode(doc.DocumentNode.InnerText);
    }
}

public sealed class DecodeHtmlEntitiesTransform : ITransform
{
    public string? Apply(string? value) => value is null ? null : WebUtility.HtmlDecode(value);
}

public sealed class CaseTransform : ITransform
{
    private readonly string _mode;
    public CaseTransform(string mode) => _mode = mode;

    public string? Apply(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return _mode switch
        {
            "upper" => value.ToUpper(CultureInfo.CurrentCulture),
            "lower" => value.ToLower(CultureInfo.CurrentCulture),
            "title" => value.Transform(To.TitleCase),
            "sentence" => value.Transform(To.SentenceCase),
            _ => throw new ArgumentException($"Unknown case mode '{_mode}'")
        };
    }
}

public sealed class SmartQuotesToAsciiTransform : ITransform
{
    public string? Apply(string? value)
    {
        if (value is null) return null;
        return value
            .Replace('‘', '\'').Replace('’', '\'')
            .Replace('“', '"').Replace('”', '"')
            .Replace('–', '-').Replace('—', '-');
    }
}
