using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Json2Anything.Legacy;

//TODO: change the Affinity to be abstract. Something like this:
/*
    public abstract class DbProviderType
    {
        public string Name { get; }
        protected DbProviderType(string name) => Name = name;

        // Shared / base options
        public static readonly DbProviderType SqlServer = new SqlServerProvider();
        public static readonly DbProviderType Postgres = new PostgresProvider();
    }

    // Derived "enum" with extra values or behavior
    public class ExtendedDbProviderType : DbProviderType
    {
        protected ExtendedDbProviderType(string name) : base(name) { }
        public static readonly DbProviderType Sqlite = new SqliteProvider();
    }
 */
//TODO: Change Ddl_GenerateScript, Ddl_AppendCreateTable, and Ddl_ToSqliteType to use the abstract DbProviderType instead of hardcoding SQLite types.

internal class SqliteParameter
{
    public string ParameterName { get; set; }
}

public class JsonToDb_Legacy
{
    #region Member variables
    //Shared variables by DDL and Import
    private string _rootTableName = string.Empty;
    private string _rootPrimaryKey = string.Empty;

    //DDL only variables
    private Dictionary<string, TableSpec> _tableSpecList = default!;
    private TableSpec _rootTableSpec = default!;
    private HashSet<string> _childTableNames = default!;

    //Import only variables
    private Dictionary<string, HashSet<string>> _existingTables;
    private Dictionary<string, DbCommand> _insertCommands;
    private HashSet<string> _rootColumns;
    private DbConnection _connection;
    private DbProviderFactory _factory;
    private string _connectionString = string.Empty;
    #endregion

    public JsonToDb_Legacy(DbProviderFactory factory, string connectionString)
    {
        _factory = factory;
        _connectionString = connectionString;
    }

    #region DDL generation -----------------------------------------------------------------------
    /// <summary>
    /// Analyzes JSONL lines and generates SQLite DDL statements for a root table
    /// plus child tables for nested object arrays and key/value objects.
    /// </summary>
    public string Ddl_GenerateFromLines(List<string> jsonLines, string rootTableName, string rootPrimaryKey,
        bool includeForeignKeys = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootTableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPrimaryKey);

        Ddl_Prep(rootTableName, rootPrimaryKey);
        int totalLineCnt = jsonLines.Count;
        string result = default!;
        try
        {

            int cnt = 0;
            foreach (var line in jsonLines)
            {
                cnt++;
                Ddl_GenerateSpecsForLine(line, includeForeignKeys);
                if (cnt % 10000 == 0)
                {
                    Console.WriteLine($"Processed {cnt} lines of {totalLineCnt}");
                }
            }

            result = Ddl_GenerateScript(includeForeignKeys);
        }
        finally
        {
            Ddl_Cleanup();
        }

        return result;
    }

    /// <summary>
    /// Analyzes JSONL lines and generates SQLite DDL statements for a root table
    /// plus child tables for nested object arrays and key/value objects.
    /// </summary>
    public string Ddl_GenerateFromGz(string gzFilePath, string rootTableName, string rootPrimaryKey,
        bool includeForeignKeys = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gzFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootTableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPrimaryKey);

        Ddl_Prep(rootTableName, rootPrimaryKey);

        string result = default!;
        try
        {
            using var fileStream = new FileStream(
                gzFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 65536);

            using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzipStream);

            int cnt = 0;
            string line;
            while ((line = reader.ReadLine()) is not null)
            {
                cnt++;
                Ddl_GenerateSpecsForLine(line, includeForeignKeys);
                if (cnt % 10000 == 0)
                {
                    Console.WriteLine($"Processed {cnt} lines of unknown amount");
                }
            }

            result = Ddl_GenerateScript(includeForeignKeys);
        }
        finally
        {
            Ddl_Cleanup();
        }

        return result;
    }

    private void Ddl_Prep(string rootTableName, string rootPrimaryKey)
    {
        _rootTableName = rootTableName;
        _rootPrimaryKey = rootPrimaryKey;
        _tableSpecList = new Dictionary<string, TableSpec>(StringComparer.OrdinalIgnoreCase);
        _rootTableSpec = Ddl_GetOrCreateTableSpec(rootTableName, [rootPrimaryKey]);
        _childTableNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    private TableSpec Ddl_GetOrCreateTableSpec(string tableName, IEnumerable<string> pkCols)
    {
        if (!_tableSpecList.TryGetValue(tableName, out var spec))
        {
            spec = new TableSpec(tableName, pkCols);
            _tableSpecList.Add(tableName, spec);
        }
        return spec;
    }

    private void Ddl_GenerateSpecsForLine(string line, bool includeForeignKeys)
    {
        if (string.IsNullOrWhiteSpace(line)) return;

        using var doc = JsonDocument.Parse(line);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return;

        var root = doc.RootElement;
        string? rootKeyValue = root.TryGetProperty(_rootPrimaryKey, out var pkProp) && pkProp.ValueKind == JsonValueKind.String
            ? pkProp.GetString()
            : null;

        bool hasRootKey = rootKeyValue is not null;
        foreach (var prop in root.EnumerateObject())
        {
            Ddl_AnalyzeRootProperty(prop.Name, prop.Value, hasRootKey, includeForeignKeys);
        }
    }

    private void Ddl_AnalyzeRootProperty(string propName, JsonElement value, bool hasRootKey, bool includeForeignKeys)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                _rootTableSpec.Columns.TryAdd(propName, DataTypeAffinity.Text);
                break;

            case JsonValueKind.String:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                Ddl_UpdateColumnAffinity(_rootTableSpec.Columns, propName, Ddl_InferAffinity(value));
                break;

            case JsonValueKind.Array:
                if (HasArrayOfObjects(value) && hasRootKey)
                {
                    // Example: card_faces -> child table "cards_card_faces"
                    var childName = $"{_rootTableSpec.Name}_{SanitizeIdentifier(propName)}";
                    var parentFkCol = $"{_rootTableSpec.Name}_{_rootPrimaryKey}";
                    var indexCol = "item_index";

                    var childTable = Ddl_GetOrCreateTableSpec(childName, [parentFkCol, indexCol]);
                    Ddl_UpdateColumnAffinity(childTable.Columns, indexCol, DataTypeAffinity.Integer);

                    if (includeForeignKeys && !childTable.ForeignKeys.Any(fk => fk.Column == parentFkCol))
                    {
                        childTable.ForeignKeys.Add((parentFkCol, _rootTableSpec.Name, _rootPrimaryKey, "ON DELETE CASCADE"));
                    }

                    _childTableNames.Add(childName);

                    foreach (var item in value.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object)
                            continue;

                        foreach (var itemProp in item.EnumerateObject())
                        {
                            if (itemProp.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                            {
                                // Keep nested maps/arrays on child rows as JSON text
                                Ddl_UpdateColumnAffinity(childTable.Columns, itemProp.Name, DataTypeAffinity.Text);
                            }
                            else
                            {
                                Ddl_UpdateColumnAffinity(childTable.Columns, itemProp.Name, Ddl_InferAffinity(itemProp.Value));
                            }
                        }
                    }
                }
                else
                {
                    // Scalar arrays (e.g., colors, keywords, finishes) stored as JSON text
                    Ddl_UpdateColumnAffinity(_rootTableSpec.Columns, propName, DataTypeAffinity.Text);
                }
                break;

            case JsonValueKind.Object:
                if (IsUniformScalarMap(value) && hasRootKey)
                {
                    // Example: legalities {"standard":"legal",...} or prices {"usd":"0.38",...}
                    var childName = $"{_rootTableSpec.Name}_{SanitizeIdentifier(propName)}";
                    var parentFkCol = $"{_rootTableSpec.Name}_{_rootPrimaryKey}";
                    var keyCol = "entry_key";
                    var valCol = "entry_value";

                    var childTable = Ddl_GetOrCreateTableSpec(childName, [parentFkCol, keyCol]);
                    if (includeForeignKeys && !childTable.ForeignKeys.Any(fk => fk.Column == parentFkCol))
                    {
                        childTable.ForeignKeys.Add((parentFkCol, _rootTableSpec.Name, _rootPrimaryKey, "ON DELETE CASCADE"));
                    }

                    _childTableNames.Add(childName);

                    foreach (var entry in value.EnumerateObject())
                    {
                        var entryAffinity = Ddl_InferAffinity(entry.Value);
                        if (entryAffinity != DataTypeAffinity.None)
                        {
                            Ddl_UpdateColumnAffinity(childTable.Columns, valCol, entryAffinity);
                        }
                        else
                        {
                            childTable.Columns.TryAdd(valCol, DataTypeAffinity.Text);
                        }
                    }
                }
                else
                {
                    // Nested objects with mixed types/URLs (e.g., image_uris) stored as JSON text
                    Ddl_UpdateColumnAffinity(_rootTableSpec.Columns, propName, DataTypeAffinity.Text);
                }
                break;
        }
    }

    private void Ddl_UpdateColumnAffinity(Dictionary<string, DataTypeAffinity> columns, string columnName, DataTypeAffinity incoming)
    {
        if (incoming == DataTypeAffinity.None)
        {
            columns.TryAdd(columnName, DataTypeAffinity.Text);
            return;
        }

        if (!columns.TryGetValue(columnName, out var current) || current == DataTypeAffinity.None)
        {
            columns[columnName] = incoming;
            return;
        }

        //This compares the current and incoming affinity.
        //Defaults to Text when there is a conflict
        columns[columnName] = (current, incoming) switch
        {
            var (a, b) when a == b => a,
            (DataTypeAffinity.Integer, DataTypeAffinity.Real) or (DataTypeAffinity.Real, DataTypeAffinity.Integer) => DataTypeAffinity.Real,
            _ => DataTypeAffinity.Text
        };
    }

    private DataTypeAffinity Ddl_InferAffinity(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => DataTypeAffinity.None,
        JsonValueKind.True or JsonValueKind.False => DataTypeAffinity.Integer,
        JsonValueKind.Number when element.TryGetInt64(out _) => DataTypeAffinity.Integer,
        JsonValueKind.Number => DataTypeAffinity.Real,
        _ => DataTypeAffinity.Text
    };

    private string Ddl_GenerateScript(bool includeForeignKeys)
    {
        StringBuilder ddl = new StringBuilder();
        if (includeForeignKeys)
        {
            ddl.AppendLine("PRAGMA foreign_keys = ON;");
            ddl.AppendLine();
        }

        // Emit root table first, then discovered child tables
        var orderedTables = new List<TableSpec> { _rootTableSpec };
        orderedTables.AddRange(
            _tableSpecList.Values
                .Where(t => !string.Equals(t.Name, _rootTableSpec.Name, StringComparison.OrdinalIgnoreCase))
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase));

        foreach (var table in orderedTables)
        {
            Ddl_AppendCreateTable(ddl, table);
            ddl.AppendLine();
        }

        // Helpful indexes on primary/foreign/lookup columns
        ddl.AppendLine($"CREATE INDEX IF NOT EXISTS {QuoteIdentifier($"idx_{_rootTableSpec.Name}_{_rootPrimaryKey}")} ON {QuoteIdentifier(_rootTableSpec.Name)}({QuoteIdentifier(_rootPrimaryKey)});");
        foreach (var childName in _childTableNames.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
        {
            if (_tableSpecList.TryGetValue(childName, out var childSpec) && childSpec.Columns.ContainsKey($"{_rootTableSpec.Name}_{_rootPrimaryKey}"))
            {
                var fkCol = $"{_rootTableSpec.Name}_{_rootPrimaryKey}";
                ddl.AppendLine($"CREATE INDEX IF NOT EXISTS {QuoteIdentifier($"idx_{childName}_{fkCol}")} ON {QuoteIdentifier(childName)}({QuoteIdentifier(fkCol)});");
            }
        }

        return ddl.ToString().TrimEnd();
    }

    private void Ddl_AppendCreateTable(StringBuilder sb, TableSpec table)
    {
        sb.AppendLine($"CREATE TABLE IF NOT EXISTS {QuoteIdentifier(table.Name)} (");

        var lines = new List<string>();

        foreach (var (colName, affinity) in table.Columns)
        {
            var sqlType = Ddl_ToSqliteType(affinity);
            var isSinglePk = table.PrimaryKeyColumns.Count == 1 &&
                             string.Equals(table.PrimaryKeyColumns[0], colName, StringComparison.OrdinalIgnoreCase);

            var nullability = isSinglePk ? " PRIMARY KEY" : string.Empty;
            lines.Add($"    {QuoteIdentifier(colName)} {sqlType}{nullability}");
        }

        if (table.PrimaryKeyColumns.Count > 1)
        {
            var pkList = string.Join(", ", table.PrimaryKeyColumns.Select(QuoteIdentifier));
            lines.Add($"    PRIMARY KEY ({pkList})");
        }

        foreach (var fk in table.ForeignKeys)
        {
            lines.Add(
                $"    FOREIGN KEY ({QuoteIdentifier(fk.Column)}) REFERENCES {QuoteIdentifier(fk.RefTable)}({QuoteIdentifier(fk.RefColumn)}) {fk.OnDelete}");
        }

        for (int i = 0; i < lines.Count; i++)
        {
            var comma = i < lines.Count - 1 ? "," : string.Empty;
            sb.AppendLine($"{lines[i]}{comma}");
        }

        sb.AppendLine(");");
    }

    private string Ddl_ToSqliteType(DataTypeAffinity affinity) => affinity switch
    {
        DataTypeAffinity.Integer => "INTEGER",
        DataTypeAffinity.Real => "REAL",
        _ => "TEXT"
    };

    private void Ddl_Cleanup()
    {
        _rootTableName = string.Empty;
        _rootPrimaryKey = string.Empty;
        _tableSpecList.Clear();
        _rootTableSpec = default!;
        _childTableNames = default!;
    }
    #endregion

    #region Json Data Importing -----------------------------------------------------------------------
    public void ImportJson_LoadFromGz(string gzFilePath, string rootTableName, string rootPrimaryKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gzFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootTableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPrimaryKey);

        ImportJson_Prep(rootTableName, rootPrimaryKey);

        try
        {
            using var transaction = _connection.BeginTransaction();

            using var fileStream = new FileStream(
                gzFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 65536);

            using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzipStream);

            string line;
            while ((line = reader.ReadLine()) is not null)
            {
                ImportJson_ProcessLine(transaction, line);
            }

            transaction.Commit();
        }
        finally
        {
            ImportJson_Cleanup();
        }
    }

    public void ImportJson_LoadFromLines(List<string> jsonLines, string rootTableName, string rootPrimaryKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootTableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPrimaryKey);

        ImportJson_Prep(rootTableName, rootPrimaryKey);

        try
        {
            using var transaction = _connection.BeginTransaction();

            foreach (var line in jsonLines)
            {
                ImportJson_ProcessLine(transaction, line);
            }

            transaction.Commit();
        }
        finally
        {
            ImportJson_Cleanup();
        }
    }

    private void ImportJson_Prep(string rootTableName, string rootPrimaryKey)
    {
        _rootTableName = rootTableName;
        _rootPrimaryKey = rootPrimaryKey;

        _connection = _factory.CreateConnection();
        _connection.ConnectionString = _connectionString;
        _connection.Open();

        // Discover existing tables & columns from SQLite metadata
        _existingTables = ImportJson_LoadExistingSchema();
        if (!_existingTables.TryGetValue(rootTableName, out _rootColumns) || _rootColumns.Count == 0)
        {
            throw new InvalidOperationException($"Root table '{rootTableName}' does not exist or has no columns.");
        }

        // Cache prepared insert commands per table so we don't re-prepare on every row
        _insertCommands = new Dictionary<string, DbCommand>(StringComparer.OrdinalIgnoreCase);
    }

    private Dictionary<string, HashSet<string>> ImportJson_LoadExistingSchema()
    {
        var schema = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        using var tableCmd = _connection.CreateCommand();
        tableCmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';";

        var tableNames = new List<string>();
        using (var reader = tableCmd.ExecuteReader())
        {
            while (reader.Read() == true)
            {
                tableNames.Add(reader.GetString(0));
            }
        }

        foreach (var tableName in tableNames)
        {
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var pragmaCmd = _connection.CreateCommand();
            pragmaCmd.CommandText = $"PRAGMA table_info({QuoteIdentifier(tableName)});";

            using var colReader = pragmaCmd.ExecuteReader();
            while (colReader.Read() == true)
            {
                cols.Add(colReader.GetString(1)); // column 'name'
            }

            schema[tableName] = cols;
        }

        return schema;
    }

    private void ImportJson_ProcessLine(DbTransaction transaction, string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;

        var doc = JsonDocument.Parse(line);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return;

        var root = doc.RootElement;
        string rootKeyValue = ImportJson_ExtractScalarAsString(root, _rootPrimaryKey);
        if (string.IsNullOrEmpty(rootKeyValue)) return;

        var rootRowValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            [_rootPrimaryKey] = rootKeyValue
        };

        // Collect child rows to insert after the parent root row exists
        var pendingChildInserts = new List<(string Table, List<string> Columns, List<object?> Values)>();
        var parentFkCol = $"{_rootTableName}_{_rootPrimaryKey}";

        ImportJson_ProcessProperties(root, rootKeyValue, rootRowValues, pendingChildInserts, parentFkCol);

        // Insert parent row first so foreign keys succeed
        var orderedRootCols = _rootColumns.ToList();
        var orderedRootVals = orderedRootCols
            .Select(col => rootRowValues.TryGetValue(col, out var val) ? val : DBNull.Value)
            .ToList();

        // Ensure any newly prepared child commands belong to the active transaction
        foreach (var cmd in _insertCommands.Values)
        {
            cmd.Transaction = transaction;
        }

        ImportJson_ExecuteRowInsert(_rootTableName, orderedRootCols, orderedRootVals);

        // Insert child rows
        foreach (var (childTable, childCols, childVals) in pendingChildInserts)
        {
            ImportJson_ExecuteRowInsert(childTable, childCols, childVals);
        }

        return;
    }

    private string ImportJson_ExtractScalarAsString(JsonElement obj, string propertyName)
    {
        if (!obj.TryGetProperty(propertyName, out var prop))
            return null;

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            _ => null
        };
    }

    private void ImportJson_ProcessProperties(JsonElement root, string rootKeyValue,
        Dictionary<string, object?> rootRowValues,
        List<(string Table, List<string> Columns, List<object?> Values)> pendingChildInserts,
        string parentFkCol)
    {
        foreach (var prop in root.EnumerateObject())
        {
            switch (prop.Value.ValueKind)
            {
                case JsonValueKind.Null:
                case JsonValueKind.Undefined:
                    if (_rootColumns.Contains(prop.Name) == true)
                    {
                        rootRowValues[prop.Name] = DBNull.Value;
                    }
                    break;

                case JsonValueKind.String:
                case JsonValueKind.Number:
                case JsonValueKind.True:
                case JsonValueKind.False:
                    if (_rootColumns.Contains(prop.Name) == true)
                    {
                        rootRowValues[prop.Name] = ImportJson_ConvertJsonScalar(prop.Value);
                    }
                    break;

                case JsonValueKind.Array:
                    var childArrayTable = $"{_rootTableName}_{SanitizeIdentifier(prop.Name)}";
                    if (HasArrayOfObjects(prop.Value) && _existingTables.TryGetValue(childArrayTable, out var arrayChildCols) == true)
                    {
                        int idx = 0;
                        foreach (var item in prop.Value.EnumerateArray())
                        {
                            if (item.ValueKind != JsonValueKind.Object)
                            {
                                idx++;
                                continue;
                            }

                            var childCols = new List<string>();
                            var childVals = new List<object?>();

                            foreach (var col in arrayChildCols)
                            {
                                childCols.Add(col);
                                if (string.Equals(col, parentFkCol, StringComparison.OrdinalIgnoreCase))
                                {
                                    childVals.Add(rootKeyValue);
                                }
                                else if (string.Equals(col, "item_index", StringComparison.OrdinalIgnoreCase))
                                {
                                    childVals.Add(idx);
                                }
                                else if (item.TryGetProperty(col, out var itemProp))
                                {
                                    childVals.Add(itemProp.ValueKind is JsonValueKind.Object or JsonValueKind.Array
                                        ? itemProp.GetRawText()
                                        : ImportJson_ConvertJsonScalar(itemProp));
                                }
                                else
                                {
                                    childVals.Add(DBNull.Value);
                                }
                            }

                            pendingChildInserts.Add((childArrayTable, childCols, childVals));
                            idx++;
                        }
                    }
                    else if (_rootColumns.Contains(prop.Name) == true)
                    {
                        rootRowValues[prop.Name] = prop.Value.GetRawText();
                    }
                    break;

                case JsonValueKind.Object:
                    var childMapTable = $"{_rootTableName}_{SanitizeIdentifier(prop.Name)}";
                    if (IsUniformScalarMap(prop.Value) && _existingTables.TryGetValue(childMapTable, out var mapChildCols) == true)
                    {
                        foreach (var entry in prop.Value.EnumerateObject())
                        {
                            var convertedVal = ImportJson_ConvertJsonScalar(entry.Value);
                            if (convertedVal is null or DBNull)
                                continue;

                            var childCols = new List<string>();
                            var childVals = new List<object?>();

                            foreach (var col in mapChildCols)
                            {
                                childCols.Add(col);
                                if (string.Equals(col, parentFkCol, StringComparison.OrdinalIgnoreCase))
                                {
                                    childVals.Add(rootKeyValue);
                                }
                                else if (string.Equals(col, "entry_key", StringComparison.OrdinalIgnoreCase))
                                {
                                    childVals.Add(entry.Name);
                                }
                                else if (string.Equals(col, "entry_value", StringComparison.OrdinalIgnoreCase))
                                {
                                    childVals.Add(convertedVal);
                                }
                                else
                                {
                                    childVals.Add(DBNull.Value);
                                }
                            }

                            pendingChildInserts.Add((childMapTable, childCols, childVals));
                        }
                    }
                    else if (_rootColumns.Contains(prop.Name) == true)
                    {
                        rootRowValues[prop.Name] = prop.Value.GetRawText();
                    }
                    break;
            }
        }
    }

    private object ImportJson_ConvertJsonScalar(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => DBNull.Value,
        JsonValueKind.True => 1L,
        JsonValueKind.False => 0L,
        JsonValueKind.String => element.GetString()!,
        JsonValueKind.Number when element.TryGetInt64(out var l) => l,
        JsonValueKind.Number when element.TryGetDouble(out var d) => d,
        JsonValueKind.Number => element.GetRawText(),
        _ => element.GetRawText()
    };

    private void ImportJson_ExecuteRowInsert(string tableName, List<string> columns, List<object?> values)
    {
        DbCommand GetOrCreateInsertCommand(string tableName, List<string> columns)
        {
            if (_insertCommands.TryGetValue(tableName, out var existingCmd) == true)
            {
                return existingCmd;
            }

            var quotedCols = string.Join(", ", columns.Select(QuoteIdentifier));
            var paramNames = columns.Select((_, idx) => $"$p{idx}").ToList();
            var quotedParams = string.Join(", ", paramNames);

            var cmd = _connection.CreateCommand();
            //cmd.CommandText = $"INSERT OR REPLACE INTO {QuoteIdentifier(tableName)} ({quotedCols}) VALUES ({quotedParams});";
            cmd.CommandText = $"INSERT OR IGNORE INTO {QuoteIdentifier(tableName)} ({quotedCols}) VALUES ({quotedParams});";

            foreach (var pName in paramNames)
            {
                cmd.Parameters.Add(new SqliteParameter { ParameterName = pName });
            }

            _insertCommands[tableName] = cmd;
            return cmd;
        }

        var cmd = GetOrCreateInsertCommand(tableName, columns);
        for (int i = 0; i < values.Count; i++)
        {
            cmd.Parameters[i].Value = values[i] ?? DBNull.Value;
        }
        cmd.ExecuteNonQuery();
    }

    private void ImportJson_Cleanup()
    {
        foreach (var cmd in _insertCommands.Values)
        {
            cmd.Dispose();
        }
        _rootTableName = string.Empty;
        _rootPrimaryKey = string.Empty;
        _insertCommands.Clear();
        _existingTables.Clear();
        _rootColumns.Clear();
        _connection.Close();
    }
    #endregion

    #region Shared methods -----------------------------------------------------------------------
    private bool HasArrayOfObjects(JsonElement arrayElement)
    {
        foreach (var item in arrayElement.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object)
                return true;
        }
        return false;
    }
    private bool IsUniformScalarMap(JsonElement objElement)
    {
        bool foundProperty = false;
        foreach (var prop in objElement.EnumerateObject())
        {
            foundProperty = true;
            if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                return false;
        }
        return foundProperty;
    }
    private string SanitizeIdentifier(string name)
    {
        var chars = name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        return new string(chars);
    }
    private string QuoteIdentifier(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"") + "\"";
    #endregion
}

public enum DataTypeAffinity
{
    None = 0,
    Integer = 1,
    Real = 2,
    Text = 3
}

public sealed class TableSpec : IEquatable<TableSpec>
{
    public string Name { get; }
    public List<string> PrimaryKeyColumns { get; }
    public List<(string Column, string RefTable, string RefColumn, string OnDelete)> ForeignKeys { get; } = [];
    public Dictionary<string, DataTypeAffinity> Columns { get; } = new(StringComparer.OrdinalIgnoreCase);

    public TableSpec(string name, IEnumerable<string> primaryKeyColumns)
    {
        Name = name;
        PrimaryKeyColumns = primaryKeyColumns.ToList();
        foreach (var pk in PrimaryKeyColumns)
        {
            Columns[pk] = DataTypeAffinity.Text;
        }
    }

    public bool Equals(TableSpec? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;

        return StringComparer.OrdinalIgnoreCase.Equals(Name, other.Name)
            && ListsEqual(PrimaryKeyColumns, other.PrimaryKeyColumns, StringComparer.OrdinalIgnoreCase)
            && ForeignKeysEqual(ForeignKeys, other.ForeignKeys)
            && ColumnsEqual(Columns, other.Columns);
    }

    public override bool Equals(object? obj) => obj is TableSpec other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name, StringComparer.OrdinalIgnoreCase);

        foreach (var pk in PrimaryKeyColumns)
        {
            hash.Add(pk, StringComparer.OrdinalIgnoreCase);
        }

        foreach (var fk in ForeignKeys)
        {
            hash.Add(fk.Column, StringComparer.OrdinalIgnoreCase);
            hash.Add(fk.RefTable, StringComparer.OrdinalIgnoreCase);
            hash.Add(fk.RefColumn, StringComparer.OrdinalIgnoreCase);
            hash.Add(fk.OnDelete, StringComparer.OrdinalIgnoreCase);
        }

        // Order-independent hash for dictionary entries so insertion order doesn't change the hash
        int columnsHash = 0;
        foreach (var (colName, affinity) in Columns)
        {
            var entryHash = HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(colName),
                affinity);
            columnsHash ^= entryHash;
        }
        hash.Add(columnsHash);

        return hash.ToHashCode();
    }

    public static bool operator ==(TableSpec? left, TableSpec? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(TableSpec? left, TableSpec? right) =>
        !(left == right);

    private static bool ListsEqual(
        List<string> left,
        List<string> right,
        StringComparer comparer)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;

        for (int i = 0; i < left.Count; i++)
        {
            if (!comparer.Equals(left[i], right[i]))
                return false;
        }

        return true;
    }

    private static bool ForeignKeysEqual(
        List<(string Column, string RefTable, string RefColumn, string OnDelete)> left,
        List<(string Column, string RefTable, string RefColumn, string OnDelete)> right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;

        for (int i = 0; i < left.Count; i++)
        {
            var a = left[i];
            var b = right[i];

            if (!StringComparer.OrdinalIgnoreCase.Equals(a.Column, b.Column) ||
                !StringComparer.OrdinalIgnoreCase.Equals(a.RefTable, b.RefTable) ||
                !StringComparer.OrdinalIgnoreCase.Equals(a.RefColumn, b.RefColumn) ||
                !StringComparer.OrdinalIgnoreCase.Equals(a.OnDelete, b.OnDelete))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ColumnsEqual(
        Dictionary<string, DataTypeAffinity> left,
        Dictionary<string, DataTypeAffinity> right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left.Count != right.Count) return false;

        foreach (var (key, leftAffinity) in left)
        {
            if (!right.TryGetValue(key, out var rightAffinity))
                return false;

            if (leftAffinity != rightAffinity)
                return false;
        }

        return true;
    }
}