using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Parsing;

public sealed class CsvSourceParser : ISourceParser
{
    public IReadOnlyList<string> ReadHeaders(string path)
    {
        using var reader = new StreamReader(path, DetectEncoding(path));
        using var csv = new CsvReader(reader, MakeConfig(","));
        csv.Read();
        csv.ReadHeader();
        return csv.HeaderRecord?.ToList() ?? new List<string>();
    }

    public IEnumerable<RawRow> Read(string path, SourceConfig config)
    {
        var encoding = string.Equals(config.Encoding, "utf-8", StringComparison.OrdinalIgnoreCase)
            ? new UTF8Encoding(false)
            : Encoding.GetEncoding(config.Encoding);
        using var reader = new StreamReader(path, encoding);
        using var csv = new CsvReader(reader, MakeConfig(config.Delimiter));
        csv.Read();
        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? Array.Empty<string>();
        int line = 1;
        while (csv.Read())
        {
            line++;
            var row = new RawRow { LineNumber = line };
            foreach (var h in headers)
            {
                row.Values[h] = csv.GetField(h);
            }
            yield return row;
        }
    }

    private static CsvConfiguration MakeConfig(string delimiter) => new(CultureInfo.InvariantCulture)
    {
        Delimiter = delimiter,
        HasHeaderRecord = true,
        BadDataFound = null,
        MissingFieldFound = null,
        TrimOptions = TrimOptions.None
    };

    private static Encoding DetectEncoding(string path)
    {
        using var fs = File.OpenRead(path);
        Span<byte> buf = stackalloc byte[4];
        var read = fs.Read(buf);
        if (read >= 3 && buf[0] == 0xEF && buf[1] == 0xBB && buf[2] == 0xBF) return new UTF8Encoding(true);
        if (read >= 2 && buf[0] == 0xFF && buf[1] == 0xFE) return Encoding.Unicode;
        if (read >= 2 && buf[0] == 0xFE && buf[1] == 0xFF) return Encoding.BigEndianUnicode;
        return new UTF8Encoding(false);
    }
}
