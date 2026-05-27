using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Validation;

public sealed record PreFlightResult(IReadOnlyList<string> Warnings, IReadOnlyList<string> Errors)
{
    public bool HasErrors => Errors.Count > 0;
}

public static class PreFlight
{
    public static PreFlightResult Check(MigrationProfile profile, IReadOnlyList<string> fileHeaders)
    {
        var warnings = new List<string>();
        var errors = new List<string>();
        var headerSet = new HashSet<string>(fileHeaders, StringComparer.OrdinalIgnoreCase);

        var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var target in profile.Targets)
        {
            foreach (var col in target.Columns)
            {
                if (col.Constant || string.IsNullOrEmpty(col.Source) || col.Source == "$expanded") continue;
                referenced.Add(col.Source);
                if (!headerSet.Contains(col.Source))
                    errors.Add($"Target '{target.Table}' column '{col.Target}' references source '{col.Source}' which is not in the input file");
            }
            if (target.ExpandFrom is { } exp)
            {
                referenced.Add(exp.Source);
                if (!headerSet.Contains(exp.Source))
                    errors.Add($"Target '{target.Table}' expandFrom source '{exp.Source}' is not in the input file");
            }
        }

        foreach (var header in fileHeaders)
        {
            if (referenced.Contains(header)) continue;
            if (profile.Source.SkipSystemColumns && SharePoint.SystemColumnFilter.IsSystemColumn(header)) continue;
            warnings.Add($"Input column '{header}' is not mapped by any target");
        }

        return new PreFlightResult(warnings, errors);
    }
}
