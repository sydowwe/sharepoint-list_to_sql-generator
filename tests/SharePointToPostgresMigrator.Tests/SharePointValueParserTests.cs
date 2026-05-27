using FluentAssertions;
using SharePointToPostgresMigrator.SharePoint;
using Xunit;

namespace SharePointToPostgresMigrator.Tests;

public class SharePointValueParserTests
{
    [Theory]
    [InlineData("42;#Jane Doe", "Jane Doe")]
    [InlineData("Jane Doe", "Jane Doe")]
    [InlineData("Jane Doe;#42", "Jane Doe")]
    public void ExtractPersonDisplayName_works(string input, string expected)
        => SharePointValueParser.ExtractPersonDisplayName(input).Should().Be(expected);

    [Theory]
    [InlineData("42;#Jane Doe", "42")]
    [InlineData("Jane Doe;#42", "42")]
    [InlineData("42", "42")]
    [InlineData("Jane Doe", null)]
    public void ExtractPersonId_works(string input, string? expected)
        => SharePointValueParser.ExtractPersonId(input).Should().Be(expected);

    [Fact]
    public void SplitMultiValue_splits_and_trims()
    {
        var result = SharePointValueParser.SplitMultiValue("A; B ;;C", ";");
        result.Should().Equal("A", "B", "C");
    }

    [Theory]
    [InlineData("Yes", true)]
    [InlineData("no", false)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("áno", true)]
    [InlineData("nie", false)]
    [InlineData("maybe", null)]
    public void ParseBoolean_works(string input, bool? expected)
        => SharePointValueParser.ParseBoolean(input).Should().Be(expected);

    [Fact]
    public void SystemColumnFilter_catches_encoded_and_underscore_columns()
    {
        SystemColumnFilter.IsSystemColumn("ContentTypeId").Should().BeTrue();
        SystemColumnFilter.IsSystemColumn("Order_x0020_Number").Should().BeTrue();
        SystemColumnFilter.IsSystemColumn("_Level").Should().BeTrue();
        SystemColumnFilter.IsSystemColumn("Title").Should().BeFalse();
    }
}
