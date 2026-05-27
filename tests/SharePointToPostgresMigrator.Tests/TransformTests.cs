using FluentAssertions;
using SharePointToPostgresMigrator.Transforms;
using Xunit;

namespace SharePointToPostgresMigrator.Tests;

public class TransformTests
{
    [Theory]
    [InlineData("  hello  ", "hello")]
    [InlineData(null, null)]
    [InlineData("", "")]
    public void Trim_works(string? input, string? expected)
        => new TrimTransform().Apply(input).Should().Be(expected);

    [Theory]
    [InlineData("a   b\t\nc", "a b c")]
    [InlineData("clean", "clean")]
    public void CollapseWhitespace_works(string input, string expected)
        => new CollapseWhitespaceTransform().Apply(input).Should().Be(expected);

    [Fact]
    public void StripControlChars_keeps_tab_and_newline()
    {
        var input = "a\tb\ncd";
        new StripControlCharsTransform().Apply(input).Should().Be("a\tb\ncd");
    }

    [Theory]
    [InlineData("upper", "ahoj svet", "AHOJ SVET")]
    [InlineData("lower", "AHOJ Svet", "ahoj svet")]
    [InlineData("title", "ahoj svet", "Ahoj Svet")]
    public void CaseTransform_works(string mode, string input, string expected)
        => new CaseTransform(mode).Apply(input).Should().Be(expected);

    [Fact]
    public void HtmlStrip_works()
    {
        var input = "<p>Hello <b>World</b>&amp;</p>";
        new HtmlStripTransform().Apply(input).Should().Be("Hello World&");
    }

    [Fact]
    public void Registry_resolves_case_with_colon_syntax()
    {
        var t = TransformRegistry.Resolve("case:lower");
        t.Apply("ABC").Should().Be("abc");
    }

    [Fact]
    public void ApplyAll_chains_in_order()
    {
        var transforms = TransformRegistry.ResolveAll(new[] { "trim", "case:title" });
        TransformRegistry.ApplyAll("  john doe  ", transforms).Should().Be("John Doe");
    }
}
