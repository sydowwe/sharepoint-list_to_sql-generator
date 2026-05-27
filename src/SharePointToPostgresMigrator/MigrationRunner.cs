using System.Globalization;
using System.Text.RegularExpressions;
using SharePointToPostgresMigrator.Coercion;
using SharePointToPostgresMigrator.Parsing;
using SharePointToPostgresMigrator.Profile;
using SharePointToPostgresMigrator.Reporting;
using SharePointToPostgresMigrator.SharePoint;
using SharePointToPostgresMigrator.Sql;
using SharePointToPostgresMigrator.Transforms;
using SharePointToPostgresMigrator.Validation;

namespace SharePointToPostgresMigrator;

public sealed class MigrationRunner
{
    public sealed record Options(
        string ProfilePath,
        string? InputPath,
        string OutputDir,
        int? Sample,
        bool DryRun,
        bool Verbose);

    public int Run(Options opts)
    {
        var profile = ProfileLoader.Load(opts.ProfilePath);
        var inputPath = opts.InputPath ?? Path.Combine(Path.GetDirectoryName(opts.ProfilePath) ?? ".", profile.Source.File);
        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"Input file not found: {inputPath}");
            return 2;
        }

        Directory.CreateDirectory(opts.OutputDir);
        var culture = CultureInfo.GetCultureInfo(profile.Source.Culture);
        var coercer = new TypeCoercer(culture);

        var parser = SourceParserFactory.ForFormat(profile.Source.Format);
        var headers = parser.ReadHeaders(inputPath);
        Console.WriteLine($"Input: {inputPath}  ({headers.Count} columns)");

        var preflight = PreFlight.Check(profile, headers);
        foreach (var w in preflight.Warnings) Console.WriteLine($"WARN  {w}");
        foreach (var e in preflight.Errors) Console.Error.WriteLine($"ERROR {e}");
        if (preflight.HasErrors)
        {
            Console.Error.WriteLine("Pre-flight failed. Fix profile/file mismatches and re-run.");
            return 3;
        }

        var rawRows = parser.Read(inputPath, profile.Source);
        if (opts.Sample is { } n) rawRows = rawRows.Take(n);
        var allRows = rawRows.ToList();

        var report = new MigrationReport
        {
            Profile = opts.ProfilePath,
            Input = inputPath,
            RowsRead = allRows.Count,
            Warnings = preflight.Warnings.ToList()
        };

        if (profile.NaturalKey.Count > 0)
        {
            var dupes = DuplicateDetector.Detect(allRows, profile.NaturalKey);
            foreach (var d in dupes)
            {
                Console.WriteLine($"WARN  duplicate natural key '{d.Key}' on lines: {string.Join(", ", d.LineNumbers)}");
                report.Duplicates.Add(new DuplicateReport { Key = d.Key, LineNumbers = d.LineNumbers.ToList() });
            }
        }

        var rejectedPath = Path.Combine(opts.OutputDir, "rejected_rows.csv");
        using var rejected = new RejectedRowsWriter(rejectedPath);

        var regexCache = new Dictionary<string, Regex>(StringComparer.Ordinal);
        var defaultTransforms = TransformRegistry.ResolveAll(profile.Defaults.StringTransforms);

        int targetIndex = 0;
        foreach (var target in profile.Targets)
        {
            targetIndex++;
            var outputFile = Path.Combine(opts.OutputDir, $"{targetIndex:D3}_{target.Table}.sql");
            var tr = new TargetReport { Table = target.Table, OutputFile = outputFile };

            var columnNames = BuildColumnList(target);
            var onConflict = OnConflictBuilder.Build(target, profile.Defaults, columnNames);
            using var emitter = new SqlEmitter(outputFile, target, columnNames, profile.Defaults.BatchSize, onConflict);

            foreach (var row in allRows)
            {
                tr.RowsIn++;
                ProcessRow(target, row, columnNames, coercer, defaultTransforms, profile.Defaults, regexCache, emitter, rejected, tr);
            }
            report.Targets.Add(tr);
            Console.WriteLine($"  {target.Table}: in={tr.RowsIn} out={tr.RowsOut} rejected={tr.RowsRejected} skipped={tr.RowsSkipped}  → {Path.GetFileName(outputFile)}");
        }

        report.WriteTo(Path.Combine(opts.OutputDir, "migration_report.json"));
        Console.WriteLine($"Report: {Path.Combine(opts.OutputDir, "migration_report.json")}");
        Console.WriteLine($"Rejected: {rejected.Count} rows → {Path.GetFileName(rejectedPath)}");

        if (opts.DryRun)
        {
            foreach (var t in report.Targets)
                if (t.OutputFile is not null && File.Exists(t.OutputFile))
                    File.Delete(t.OutputFile);
            Console.WriteLine("Dry run: SQL output deleted.");
        }
        return 0;
    }

    private static IReadOnlyList<string> BuildColumnList(TargetTable target)
    {
        var list = new List<string>();
        if (target.ParentRef is not null && target.FkColumn is not null)
            list.Add(target.FkColumn);
        foreach (var c in target.Columns) list.Add(c.Target);
        return list;
    }

    private void ProcessRow(
        TargetTable target,
        RawRow row,
        IReadOnlyList<string> columnNames,
        TypeCoercer coercer,
        IReadOnlyList<ITransform> defaultTransforms,
        ProfileDefaults defaults,
        Dictionary<string, Regex> regexCache,
        SqlEmitter emitter,
        RejectedRowsWriter rejected,
        TargetReport tr)
    {
        if (target.ExpandFrom is { } exp)
        {
            row.Values.TryGetValue(exp.Source, out var raw);
            var parts = SharePointValueParser.SplitMultiValue(raw, exp.Split);
            if (parts.Count == 0) { tr.RowsSkipped++; return; }
            foreach (var part in parts)
            {
                var clone = new RawRow { LineNumber = row.LineNumber, Values = new(row.Values, StringComparer.OrdinalIgnoreCase) };
                clone.Values["$expanded"] = part;
                EmitOne(target, clone, columnNames, coercer, defaultTransforms, defaults, regexCache, emitter, rejected, tr);
            }
        }
        else
        {
            EmitOne(target, row, columnNames, coercer, defaultTransforms, defaults, regexCache, emitter, rejected, tr);
        }
    }

    private void EmitOne(
        TargetTable target,
        RawRow row,
        IReadOnlyList<string> columnNames,
        TypeCoercer coercer,
        IReadOnlyList<ITransform> defaultTransforms,
        ProfileDefaults defaults,
        Dictionary<string, Regex> regexCache,
        SqlEmitter emitter,
        RejectedRowsWriter rejected,
        TargetReport tr)
    {
        if (target.SkipIfAllNull is { } skipCols && skipCols.All(c =>
            !row.Values.TryGetValue(c, out var v) || string.IsNullOrWhiteSpace(v)))
        {
            tr.RowsSkipped++;
            return;
        }

        var rowErrors = new List<RowError>();
        var expressions = new List<string>(columnNames.Count);

        if (target.ParentRef is not null && target.FkColumn is not null)
        {
            var parentLegacyId = row.Values.TryGetValue("ID", out var idVal) ? idVal : row.Values.TryGetValue("Id", out var idVal2) ? idVal2 : null;
            if (string.IsNullOrEmpty(parentLegacyId))
            {
                rejected.Write(new RowError(row.LineNumber, target.Table, target.FkColumn, "Cannot resolve parent FK: source ID is empty"));
                tr.RowsRejected++;
                return;
            }
            var parentSchema = "public";
            expressions.Add($"(SELECT id FROM {SqlIdentifier.QualifiedTable(parentSchema, target.ParentRef)} WHERE \"legacy_sp_id\" = {SqlLiteral.Format(long.Parse(parentLegacyId))} LIMIT 1)");
        }

        foreach (var col in target.Columns)
        {
            var (expr, error) = ProcessColumn(col, row, coercer, defaultTransforms, defaults, regexCache, target.Table);
            if (error is not null) rowErrors.Add(error);
            expressions.Add(expr);
        }

        if (rowErrors.Count > 0)
        {
            foreach (var e in rowErrors) rejected.Write(e);
            tr.RowsRejected++;
            return;
        }

        emitter.AppendRow(expressions, row.LineNumber);
        tr.RowsOut++;
    }

    private (string Expression, RowError? Error) ProcessColumn(
        ColumnMapping col,
        RawRow row,
        TypeCoercer coercer,
        IReadOnlyList<ITransform> defaultTransforms,
        ProfileDefaults defaults,
        Dictionary<string, Regex> regexCache,
        string targetTable)
    {
        string? raw;
        if (col.Constant)
        {
            raw = col.ConstantValue ?? (col.Type == "bool" ? "true" : null);
        }
        else if (col.Source is null)
        {
            raw = null;
        }
        else if (col.Source == "$expanded")
        {
            row.Values.TryGetValue("$expanded", out raw);
        }
        else
        {
            row.Values.TryGetValue(col.Source, out raw);
        }

        if (!string.IsNullOrEmpty(col.Sharepoint) && raw is not null)
        {
            raw = col.Sharepoint.ToLowerInvariant() switch
            {
                "persondisplayname" or "lookupdisplay" => SharePointValueParser.ExtractPersonDisplayName(raw),
                "personid" or "lookupid" => SharePointValueParser.ExtractPersonId(raw),
                _ => raw
            };
        }

        if (raw is string s && col.Type is "text" or "enum" or "lookup")
        {
            var transforms = col.Transforms is null
                ? defaultTransforms
                : TransformRegistry.ResolveAll(col.Transforms);
            raw = TransformRegistry.ApplyAll(s, transforms);
        }

        if (defaults.EmptyStringAsNull && raw == "")
            raw = null;

        var validationError = ColumnValidator.Validate(raw, col, regexCache);
        if (validationError is not null)
            return ("NULL", new RowError(row.LineNumber, targetTable, col.Target, validationError));

        var coerced = coercer.Coerce(raw, col);
        if (!coerced.Success)
            return ("NULL", new RowError(row.LineNumber, targetTable, col.Target, coerced.Error ?? "coercion failed"));

        var expr = col.Type == "lookup"
            ? LookupResolver.EmitSubquery(col, coerced.Value)
            : SqlLiteral.Format(coerced.Value);
        return (expr, null);
    }
}
