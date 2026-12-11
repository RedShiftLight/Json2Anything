using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Json2Anything;

/// <summary>
/// Defines a table to represent an object from the json.
/// </summary>
public class TableModel
{
    public string TableName { get; set; }
    public string ParentTableName { get; set; }
    public TableRowCollection Rows { get; private set; }
    public Dictionary<string, TableModel> ChildTables { get; private set; }
    public FieldMetaData[] FieldMetaData { get { return _fieldMetaData.ToArray(); }}

    private List<FieldMetaData> _fieldMetaData = new List<FieldMetaData>();

    public TableModel(string name, string parentTableName)
    {
        ParentTableName = parentTableName;
        TableName = name;

        Rows = new TableRowCollection();
        ChildTables = new Dictionary<string, TableModel>();
        _fieldMetaData = new List<FieldMetaData>();
    }

    /// <summary>
    /// Adds a child table to this table if it does not exist.
    /// If child table already exists, appends the rows to it and double checks column names
    /// to see if any new columns need to be added.
    /// </summary>
    /// <param name="tableName">Name of the table.</param>
    /// <param name="table">May contain multiple rows of data to add.</param>
    public void AddChildTable(string tableName, TableModel table)
    {
        if (ChildTables.TryGetValue(tableName, out TableModel childTable))
        {
            //Reset the flag on each row and add them to the existing table.
            foreach (var row in table.Rows.TableRows)
            {
                row.IsAddedInCollection = false;
                childTable.Rows.Add(row);
            }

            //Look for any columns in the new data that have not been added to the existing table yet.
            foreach (var meta in table.FieldMetaData)
            {
                var missingfield = childTable.FieldMetaData.FirstOrDefault(a => a.FieldName == meta.FieldName);
                if (missingfield == null)
                {
                    childTable.AddFieldForMetadata(meta.FieldName, meta.SampleValue, meta.IsIdentityField);
                }
            }
        }
        else
            ChildTables.Add(tableName, table);
    }

    /// <summary>
    /// Adds metadata about a new column to the table.
    /// </summary>
    /// <param name="fieldName">Column name</param>
    /// <param name="fieldValue">The value present in the data when the column is added.</param>
    /// <param name="isIdentityField">The system creates an _Id for the row and a Parent_Id to point to the parent
    /// table's row to be used as a foreign key. Only these 2 columns are set to True.
    /// All data that comes from the json are set to False.</param>
    public void AddFieldForMetadata(string fieldName, object fieldValue, bool isIdentityField)
    {
        FieldMetaData fieldMetaData = FieldMetaData.Where(field => field.FieldName == fieldName).FirstOrDefault();
        if (fieldMetaData == null)
        {
            fieldMetaData = new FieldMetaData(fieldName, isIdentityField);
            _fieldMetaData.Add(fieldMetaData);
        }
        fieldMetaData.CountInferredDataType(fieldValue);
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{TableName} has {FieldMetaData.Count()} columns and {Rows.RowCount} rows");

        var headers = FieldMetaData.Select(x => x.FieldName).ToArray();
        
        sb.AppendLine($"{headers.Count()} columns = {string.Join(", ", headers)}");

        foreach (var row in Rows.TableRows)
        {
            var content = row.Fields.Select(x => x.FieldValue.ToString()).ToArray();
            sb.AppendLine($"{content.Count()} fields = {string.Join(", ", content)}");
        }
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

    /// <summary>
    /// Only adds the row if <see cref="TableRow.IsAddedInCollection"/> is false.
    /// Populates the <see cref="TableRow.RowId"/> and changes 
    /// <see cref="TableRow.IsAddedInCollection"/> to true, if added.
    /// </summary>
    public void Add(TableRow row)
    {
        if (!row.IsAddedInCollection)
        {
            _rowid++;
            row.RowId = _rowid;
            _rows.Add(row);
            row.IsAddedInCollection = true;
        }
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
    internal bool IsAddedInCollection { get; set; }

    public TableRow()
    {
        Fields = new List<Field>();
    }

    public TableRow(int parentRowId) : this()
    {
        ParentTableRowId = parentRowId;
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
public class FieldMetaData
{
    public string FieldName { get; set; }
    public object SampleValue { get; private set; }
    public bool IsIdentityField { get; private set; }
    public FieldDataType DataType { get { return GetDataType(); } }

    private int _enGBDateTypeCount;
    private int _enUSDateTypeCount;
    private int _numberTypeCount;
    private int _stringTypeCount;
    private int _dateTypeCount;
    private bool _isDecimal;

    /// <summary>
    /// Constructs a new <see cref="FieldMetaData"/> class.
    /// </summary>
    /// <param name="fieldName">Column Name</param>
    /// <param name="isIdentityField">Only True when constructing a system generated column. 
    /// False if the column came from the json.</param>
    public FieldMetaData(string fieldName, bool isIdentityField)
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
}

