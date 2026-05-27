namespace SharePointToPostgresMigrator.Validation;

public sealed record RowError(int LineNumber, string Target, string? Column, string Reason);
