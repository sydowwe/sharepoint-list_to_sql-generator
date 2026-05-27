namespace SharePointToPostgresMigrator.Transforms;

public interface ITransform
{
    string? Apply(string? value);
}
