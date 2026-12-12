using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml;

namespace Json2Anything;

/// <summary>
/// Defines a table to represent an object from the json.
/// </summary>
public class TableModel
{
    public string TableName { get; set; }
    public TableModel ParentTable { get; set; }
    public TableRowCollection Rows { get; private set; }
    public Dictionary<string, TableModel> ChildTables { get; private set; }
    public TableColumn[] Columns { get { return _columns.ToArray(); } }

    public const string PARENT_ID = "parent_id";
    public const string ID = "_id";
    private List<TableColumn> _columns = new List<TableColumn>();

    public TableModel(string name, TableModel parentTable)
    {
        ParentTable = parentTable;
        TableName = name;

        Rows = new TableRowCollection();
        ChildTables = new Dictionary<string, TableModel>();
        _columns = new List<TableColumn>();

        //The values are not important other than to indicate it is an integer.
        FindOrAddColumn(ID, 0, true);
        if (ParentTable == null)
            FindOrAddColumn($"{PARENT_ID}", 0, true);
        else
            FindOrAddColumn($"{ParentTable.TableName}{ID}", 0, true);
    }

    /// <summary>
    /// Finds exsisting table and returns it with a False.
    /// Else, Creates a table, adds it as a child and returns it with a True.
    /// </summary>
    /// <returns>True if created, False if found.</returns>
    public bool FindOrAddChildTable(string tableName, out TableModel table)
    {
        //See if there already is a child table with this name
        if (ChildTables.TryGetValue(tableName, out TableModel childTable))
        {
            table = childTable;
            return false;
        }
        else
        {
            TableModel newChildTable = new TableModel(tableName, this);
            ChildTables.Add(tableName, newChildTable);
            table = newChildTable;
            return true;
        }
    }

    /// <summary>
    /// Finds exsisting column and returns it with a False.
    /// Else, Creates a column, adds it to the collection and returns it with a True.
    /// </summary>
    /// <param name="fieldName">Column name</param>
    /// <param name="fieldValue">The value present in the data when the column is added.</param>
    /// <param name="isIdentityField">The system creates an <see cref="ID"/> for the 
    /// row and a <see cref="PARENT_ID"/> to point to the parent
    /// table's row to be used as a foreign key. Only these 2 columns are set to True.
    /// All data that comes from the json are set to False.</param>
    /// <returns>True if created, False if found.</returns>
    public bool FindOrAddColumn(string fieldName, object fieldValue, bool isIdentityField)
    {
        TableColumn myColumn = Columns.Where(field => field.FieldName == fieldName).FirstOrDefault();
        if (myColumn == null)
        {
            myColumn = new TableColumn(fieldName, isIdentityField);
            _columns.Add(myColumn);
            myColumn.CountInferredDataType(fieldValue);
            return true;
        }
        else
        {
            myColumn.CountInferredDataType(fieldValue);
            return false;
        }
    }

    public string FQTN
    {
        get
        {
            if (ParentTable == null)
            {
                return TableName;
            }

            return $"{ParentTable?.FQTN}.{TableName}";
        }
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append($"Table: {TableName}: Rows: {Rows.RowCount} ");

        var headers = Columns.Select(x => x.FieldName).ToArray();
        sb.Append($"Cols: {headers.Count()} Names: {string.Join(", ", headers)}");

        return sb.ToString();
    }
}

/// <summary>
/// A collection of rows for a table.
/// </summary>
public class TableRowCollection
{
    public List<TableRow> TableRows { get { return _rows; } }
    public int RowCount { get { return _rows.Count; } }

    private List<TableRow> _rows;

    private int _rowid = 0;

    public TableRowCollection()
    {
        _rows = new List<TableRow>();
    }

    public TableRow PopLastRow()
    {
        var row = _rows.Last();
        _rowid--;
        _rows.RemoveAt(_rowid);
        return row;
    }
    public void Add(TableRow row)
    {
        _rowid++;
        row.RowId = _rowid;
        _rows.Add(row);
    }
    public override string ToString()
    {
        return $"RowCollection: {_rows.Count} rows";
    }
}

/// <summary>
/// Defines a row of data for a table.
/// </summary>
public class TableRow
{
    public int ParentTableRowId { get; set; }
    public int RowId { get; set; }

    /// <summary>
    /// The data for the row.
    /// </summary>
    public List<Field> Fields { get; set; }

    public TableRow()
    {
        Fields = new List<Field>();
    }

    public TableRow(int parentRowId) : this()
    {
        ParentTableRowId = parentRowId;
    }
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append($"{RowId}, {ParentTableRowId}, ");
        foreach (var item in Fields)
        {
            sb.Append($"{item}, ");
        }
        sb.Length -= 2;

        return sb.ToString();
    }
}

/// <summary>
/// The data for a cell in a row in a table.
/// Identifies the column name and value.
/// </summary>
public class Field
{
    public string FieldName { get; set; }

    public object FieldValue { get; set; }

    public Field(string name, object value)
    {
        FieldName = name;
        FieldValue = value;
    }
    public override string ToString()
    {
        //return $"{FieldName}: {FieldValue}";
        return FieldValue.ToString();
    }
}

/// <summary>
/// The datatype of the data found in the value of the json property.
/// </summary>
public enum FieldDataType
{
    Integer,
    Double,
    DateTime,
    String
}

/// <summary>
/// Defines a column in a table
/// </summary>
public class TableColumn
{
    public string FieldName { get; set; }
    public object SampleValue { get; private set; }
    public bool IsIdentityField { get; private set; }
    public FieldDataType DataType { get { return GetDataType(); } }
    public bool MapsToRowId { get; private set; }
    public bool MapsToParentRowId { get; private set; }
    private int _enGBDateTypeCount;
    private int _enUSDateTypeCount;
    private int _numberTypeCount;
    private int _stringTypeCount;
    private int _dateTypeCount;
    private bool _isDecimal;

    /// <summary>
    /// Constructs a new <see cref="TableColumn"/> class.
    /// </summary>
    /// <param name="fieldName">Column Name</param>
    /// <param name="isIdentityField">Only True when constructing a system generated column. 
    /// False if the column came from the json.</param>
    public TableColumn(string fieldName, bool isIdentityField)
    {
        FieldName = fieldName;
        IsIdentityField = isIdentityField;
    }

    public string DateCulture
    {
        get
        {
            return _enGBDateTypeCount > _enUSDateTypeCount
                ? "en-GB"
                : _enUSDateTypeCount > _enGBDateTypeCount
                    ? "en-US"
                    : "other";
        }
    }

    /// <summary>
    /// Inspects a sample value and updates the inferred private data type counts.
    /// </summary>
    /// <param name="dataValue">The value to inspect.</param>
    public void CountInferredDataType(object dataValue)
    {
        string value = Convert.ToString(dataValue);
        SampleValue = dataValue;

        Boolean nParsed = Decimal.TryParse(value, out decimal nData);
        bool dGBFound = false, dUSFound = false;

        if (nParsed)
        {
            _numberTypeCount++;
            if (!_isDecimal && value.Contains('.'))
                _isDecimal = true;
        }
        if (DateTime.TryParse(value, System.Globalization.CultureInfo.GetCultureInfo("en-GB").DateTimeFormat, System.Globalization.DateTimeStyles.None, out DateTime date2))
        {
            _enGBDateTypeCount++;
            dGBFound = true;
        }

        if (DateTime.TryParse(value, System.Globalization.CultureInfo.GetCultureInfo("en-US").DateTimeFormat, System.Globalization.DateTimeStyles.None, out date2))
        {
            _enUSDateTypeCount++;
            dUSFound = true;
        }

        if (dGBFound || dUSFound)
        {
            _dateTypeCount++;
        }
        else if (!nParsed)
        {
            // Consider string (by default)
            if (value.Trim().Length > 0)
            {
                _stringTypeCount++;
            }
        }
    }

    /// <summary>
    /// Looks at the counts of the inferred data types to decide the actual data type.
    /// </summary>
    private FieldDataType GetDataType()
    {
        FieldDataType dataType = FieldDataType.String;
        if (_stringTypeCount > 0)
        {
            dataType = FieldDataType.String;
        }

        //if occurance of date found more than any other data type then consider it date because it is not possible 
        //to convert all occurance of date to datetime type because of format privded
        if (_dateTypeCount > _numberTypeCount && _dateTypeCount > _stringTypeCount)
            dataType = FieldDataType.DateTime;
        else
        {
            if (_numberTypeCount > 0 && _dateTypeCount > 0)
                dataType = FieldDataType.Integer;
            else
            {
                if (_numberTypeCount > 0 && _dateTypeCount == 0 && _stringTypeCount == 0)
                    dataType = _isDecimal ? FieldDataType.Double : FieldDataType.Integer;
                else
                    dataType = FieldDataType.String;
            }
        }

        return dataType;
    }
    public override string ToString()
    {
        return $"{FieldName} ({DataType})";
    }
}

