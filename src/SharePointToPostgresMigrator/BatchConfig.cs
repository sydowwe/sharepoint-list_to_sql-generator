using System.Text.Json;

namespace SharePointToPostgresMigrator;

public sealed class BatchConfig
{
    public List<string> Profiles { get; set; } = new();
    public string Out { get; set; } = "./out";
    public bool ContinueOnError { get; set; } = false;

    public static BatchConfig Load(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<BatchConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("Failed to deserialize batch config.");
    }
}
