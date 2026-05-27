using System.Globalization;
using FluentAssertions;
using SharePointToPostgresMigrator.Coercion;
using SharePointToPostgresMigrator.Profile;
using Xunit;

namespace SharePointToPostgresMigrator.Tests;

public class TypeCoercerTests
{
    private readonly TypeCoercer _sk = new(CultureInfo.GetCultureInfo("sk-SK"));

    [Theory]
    [InlineData("123", 123L)]
    [InlineData("", null)]
    public void Coerce_long(string raw, object? expected)
    {
        var result = _sk.Coerce(raw, new ColumnMapping { Target = "x", Type = "long", NullIfEmpty = true });
        result.Success.Should().BeTrue();
        result.Value.Should().Be(expected);
    }

    [Theory]
    [InlineData("12,50", 12.50)]
    [InlineData("12.50", 12.50)]
    [InlineData("50,00 €", 50.00)]
    [InlineData("1 234,56", 1234.56)]
    public void Coerce_decimal_handles_slovak_locale(string raw, double expectedDouble)
    {
        var result = _sk.Coerce(raw, new ColumnMapping { Target = "x", Type = "decimal" });
        result.Success.Should().BeTrue();
        ((decimal)result.Value!).Should().Be((decimal)expectedDouble);
    }

    [Theory]
    [InlineData("Yes", true)]
    [InlineData("No", false)]
    public void Coerce_bool(string raw, bool expected)
    {
        var result = _sk.Coerce(raw, new ColumnMapping { Target = "x", Type = "bool" });
        result.Success.Should().BeTrue();
        result.Value.Should().Be(expected);
    }

    [Fact]
    public void Coerce_enum_matches_case_insensitively()
    {
        var col = new ColumnMapping { Target = "t", Type = "enum", EnumValues = new() { "Individual", "Company" } };
        var result = _sk.Coerce("individual", col);
        result.Success.Should().BeTrue();
        result.Value.Should().Be("Individual");
    }

    [Fact]
    public void Coerce_enum_rejects_unknown_value()
    {
        var col = new ColumnMapping { Target = "t", Type = "enum", EnumValues = new() { "A", "B" } };
        var result = _sk.Coerce("C", col);
        result.Success.Should().BeFalse();
    }
}
