using System.Globalization;
using System.Text;
using CsvHelper;
using SharePointToPostgresMigrator.Validation;

namespace SharePointToPostgresMigrator.Reporting;

public sealed class RejectedRowsWriter : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly CsvWriter _csv;
    private bool _headerWritten;

    public int Count { get; private set; }

    public RejectedRowsWriter(string path)
    {
        _writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        _csv = new CsvWriter(_writer, CultureInfo.InvariantCulture);
    }

    public void Write(RowError error)
    {
        if (!_headerWritten)
        {
            _csv.WriteField("line");
            _csv.WriteField("target");
            _csv.WriteField("column");
            _csv.WriteField("reason");
            _csv.NextRecord();
            _headerWritten = true;
        }
        _csv.WriteField(error.LineNumber);
        _csv.WriteField(error.Target);
        _csv.WriteField(error.Column ?? "");
        _csv.WriteField(error.Reason);
        _csv.NextRecord();
        Count++;
    }

    public void Dispose()
    {
        _csv.Dispose();
        _writer.Dispose();
    }
}
