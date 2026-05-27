using System.Text;
using SharePointToPostgresMigrator.Profile;

namespace SharePointToPostgresMigrator.Sql;

/// <summary>
/// Streaming writer that emits chunked, transactional INSERT statements for one target table.
/// Caller feeds in pre-formatted SQL expressions per column per row (literals or subqueries).
/// </summary>
public sealed class SqlEmitter : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly TargetTable _target;
    private readonly IReadOnlyList<string> _columns;
    private readonly int _batchSize;
    private readonly string _onConflictClause;
    private readonly string _qualifiedTable;
    private readonly string _columnList;
    private readonly List<string> _buffer = new();
    private int _firstLine = -1;
    private int _lastLine = -1;
    private bool _firstStatement = true;

    public int RowsWritten { get; private set; }

    public SqlEmitter(string outputPath, TargetTable target, IReadOnlyList<string> columns, int batchSize, string? onConflictClause)
    {
        _writer = new StreamWriter(outputPath, append: false, new UTF8Encoding(false));
        _target = target;
        _columns = columns;
        _batchSize = Math.Max(1, batchSize);
        _onConflictClause = onConflictClause ?? "";
        _qualifiedTable = SqlIdentifier.QualifiedTable(target.Schema, target.Table);
        _columnList = string.Join(", ", columns.Select(SqlIdentifier.Quote));
        _writer.WriteLine($"-- target: {target.Schema}.{target.Table}");
        _writer.WriteLine("BEGIN;");
        _writer.WriteLine();
    }

    public void AppendRow(IReadOnlyList<string> valueExpressions, int sourceLine)
    {
        if (valueExpressions.Count != _columns.Count)
            throw new InvalidOperationException($"Row has {valueExpressions.Count} values but target expects {_columns.Count}");
        _buffer.Add("(" + string.Join(", ", valueExpressions) + ")");
        if (_firstLine == -1) _firstLine = sourceLine;
        _lastLine = sourceLine;
        RowsWritten++;
        if (_buffer.Count >= _batchSize) Flush();
    }

    public void Flush()
    {
        if (_buffer.Count == 0) return;
        if (!_firstStatement) _writer.WriteLine();
        _firstStatement = false;
        _writer.WriteLine($"-- rows {_firstLine}..{_lastLine} from source ({_buffer.Count} rows)");
        _writer.Write($"INSERT INTO {_qualifiedTable} ({_columnList}) VALUES");
        _writer.WriteLine();
        for (int i = 0; i < _buffer.Count; i++)
        {
            _writer.Write("  ");
            _writer.Write(_buffer[i]);
            _writer.WriteLine(i == _buffer.Count - 1 ? "" : ",");
        }
        if (!string.IsNullOrEmpty(_onConflictClause))
            _writer.WriteLine(_onConflictClause);
        _writer.WriteLine(";");
        _buffer.Clear();
        _firstLine = -1;
        _lastLine = -1;
    }

    public void Dispose()
    {
        Flush();
        _writer.WriteLine();
        _writer.WriteLine("COMMIT;");
        _writer.Flush();
        _writer.Dispose();
    }
}
