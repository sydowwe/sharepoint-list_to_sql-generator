using FluentAssertions;
using SharePointToPostgresMigrator.Sql;
using Xunit;

namespace SharePointToPostgresMigrator.Tests;

public class SqlLiteralTests
{
    [Fact]
    public void Format_string_escapes_single_quote()
        => SqlLiteral.Format("O'Brien").Should().Be("'O''Brien'");

    [Fact]
    public void Format_string_with_newline_uses_e_prefix()
        => SqlLiteral.Format("line1\nline2").Should().Be("E'line1\\nline2'");

    [Fact]
    public void Format_null() => SqlLiteral.Format(null).Should().Be("NULL");

    [Fact]
    public void Format_bool() => SqlLiteral.Format(true).Should().Be("TRUE");

    [Fact]
    public void Format_decimal_uses_invariant_culture()
        => SqlLiteral.Format(12.50m).Should().Be("12.50");

    [Fact]
    public void Format_long() => SqlLiteral.Format(42L).Should().Be("42");

    [Fact]
    public void SqlIdentifier_quotes_and_escapes()
    {
        SqlIdentifier.Quote("client").Should().Be("\"client\"");
        SqlIdentifier.Quote("we\"ird").Should().Be("\"we\"\"ird\"");
    }

    [Fact]
    public void SqlInjection_attempt_is_escaped()
        => SqlLiteral.Format("'); DROP TABLE x; --").Should().Be("'''); DROP TABLE x; --'");
}
