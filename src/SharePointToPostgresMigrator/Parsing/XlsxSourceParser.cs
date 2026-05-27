using ClosedXML.Excel;
using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Parsing;

public sealed class XlsxSourceParser : ISourceParser
{
    public IReadOnlyList<string> ReadHeaders(string path)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.First();
        var header = ws.FirstRowUsed();
        if (header is null) return Array.Empty<string>();
        return header.CellsUsed().Select(c => c.GetString()).ToList();
    }

    public IEnumerable<RawRow> Read(string path, SourceConfig config)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.First();
        var rows = ws.RowsUsed().ToList();
        if (rows.Count == 0) yield break;
        var headers = rows[0].CellsUsed().Select(c => c.GetString()).ToList();
        for (int i = 1; i < rows.Count; i++)
        {
            var row = new RawRow { LineNumber = i + 1 };
            for (int col = 0; col < headers.Count; col++)
            {
                var cell = rows[i].Cell(col + 1);
                row.Values[headers[col]] = cell.IsEmpty() ? null : cell.GetString();
            }
            yield return row;
        }
    }
}
