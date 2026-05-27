using System.CommandLine;
using SharePointToPostgresMigrator;
using SharePointToPostgresMigrator.Profile;

var profileOption = new Option<string>("--profile") { Description = "Path to the JSON mapping profile", Required = true };
var inputOption = new Option<string?>("--input") { Description = "Path to the SharePoint export file (overrides profile)" };
var outOption = new Option<string>("--out") { Description = "Output directory", DefaultValueFactory = _ => "./out" };
var sampleOption = new Option<int?>("--sample") { Description = "Process only the first N rows" };
var dryRunOption = new Option<bool>("--dry-run") { Description = "Run the full pipeline but delete the generated SQL afterwards (keeps reports)" };
var verboseOption = new Option<bool>("--verbose") { Description = "Verbose logging" };

var runCommand = new Command("run", "Migrate a SharePoint export to PostgreSQL INSERT scripts")
{
    profileOption, inputOption, outOption, sampleOption, dryRunOption, verboseOption
};
runCommand.SetAction(parse =>
{
    var runner = new MigrationRunner();
    return runner.Run(new MigrationRunner.Options(
        parse.GetValue(profileOption)!,
        parse.GetValue(inputOption),
        parse.GetValue(outOption)!,
        parse.GetValue(sampleOption),
        parse.GetValue(dryRunOption),
        parse.GetValue(verboseOption)));
});

var initInputOption = new Option<string>("--input") { Description = "SharePoint export file to read headers from", Required = true };
var initOutOption = new Option<string?>("--out") { Description = "Write the scaffolded profile to this path (default: stdout)" };
var initCommand = new Command("init", "Scaffold a starter mapping profile from the input file's headers")
{
    initInputOption, initOutOption
};
initCommand.SetAction(parse =>
{
    var json = ProfileScaffolder.Scaffold(parse.GetValue(initInputOption)!);
    var outPath = parse.GetValue(initOutOption);
    if (outPath is null) Console.WriteLine(json);
    else File.WriteAllText(outPath, json);
    return 0;
});

var validateProfileOption = new Option<string>("--profile") { Description = "Path to the JSON mapping profile", Required = true };
var validateInputOption = new Option<string?>("--input") { Description = "Path to the input file (overrides profile)" };
var validateCommand = new Command("validate", "Pre-flight check: profile validity + column diff against input file")
{
    validateProfileOption, validateInputOption
};
validateCommand.SetAction(parse =>
{
    var profile = ProfileLoader.Load(parse.GetValue(validateProfileOption)!);
    var inputPath = parse.GetValue(validateInputOption)
                    ?? Path.Combine(Path.GetDirectoryName(parse.GetValue(validateProfileOption)!) ?? ".", profile.Source.File);
    var parser = SharePointToPostgresMigrator.Parsing.SourceParserFactory.ForFormat(profile.Source.Format);
    var headers = parser.ReadHeaders(inputPath);
    var result = SharePointToPostgresMigrator.Validation.PreFlight.Check(profile, headers);
    foreach (var w in result.Warnings) Console.WriteLine($"WARN  {w}");
    foreach (var e in result.Errors) Console.Error.WriteLine($"ERROR {e}");
    if (result.HasErrors) return 3;
    Console.WriteLine("Pre-flight OK.");
    return 0;
});

var batchConfigOption = new Option<string>("--config") { Description = "Path to the batch JSON config file", Required = true };
var batchOutOption = new Option<string?>("--out") { Description = "Output directory root (overrides config)" };
var batchContinueOnErrorOption = new Option<bool>("--continue-on-error") { Description = "Continue running remaining profiles when one fails" };
var batchDryRunOption = new Option<bool>("--dry-run") { Description = "Dry run (no SQL output)" };
var batchVerboseOption = new Option<bool>("--verbose") { Description = "Verbose logging" };

var batchCommand = new Command("batch", "Run multiple profiles sequentially")
{
    batchConfigOption, batchOutOption, batchContinueOnErrorOption, batchDryRunOption, batchVerboseOption
};
batchCommand.SetAction(parse =>
{
    var batchRunner = new BatchRunner();
    return batchRunner.Run(new BatchRunner.Options(
        parse.GetValue(batchConfigOption)!,
        parse.GetValue(batchOutOption),
        parse.GetValue(batchContinueOnErrorOption),
        parse.GetValue(batchDryRunOption),
        parse.GetValue(batchVerboseOption)));
});

var root = new RootCommand("SharePoint → PostgreSQL migration tool")
{
    runCommand, initCommand, validateCommand, batchCommand
};

return root.Parse(args).Invoke();
