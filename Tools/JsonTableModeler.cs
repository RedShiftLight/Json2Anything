using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace Json2Anything.Tools;

internal class JsonTableModeler
{
    private TableModel _rootTable = new TableModel("root", string.Empty);

    /// <summary>
    /// Adds an array of values to a table.
    /// </summary>
    /// <exception cref="System.Exception">Pukes if we get an array of an array.</exception>
    private void AddDataRow(IEnumerable<JToken> arl, TableModel table, int parentRowId, string parentTableName)
    {
        foreach (var item in arl)
        {
            if (item is IDictionary<string, JToken> childRecords)
            {
                //An object with properties
                AddDataRow(childRecords, table, parentRowId, parentTableName);
            }
            else if (item.HasValues)
            {
                //An array of an array.
                // is IEnumerable<JToken> arlist
                //Don't know what to do here????
                //Maybe just build a big string of them and put it into a single field.
                //But what if that second array contains another array. This could get complicated.
                throw new System.Exception("It looks like there is an array of an array. This condition is not coded. Not sure what to do.");
            }
            else if (item != null)
            {
                //An array of values
                TableRow row = new TableRow(parentRowId);
                row.Fields.Add(new Field("DataArray", item));
                table.Rows.Add(row);
                table.AddFieldForMetadata("_Id", row.RowId, true);
                table.AddFieldForMetadata(parentTableName + "_Id", row.ParentTableRowId, true);
                table.AddFieldForMetadata("DataArray", item, false);
            }
        }
    }

    /// <summary>
    /// Adds an object with properties
    /// </summary>
    private void AddDataRow(IDictionary<string, JToken> jsonNode, TableModel mainTable, int parentRowId, string parentTableName)
    {
        TableRow row = new TableRow(parentRowId);
        mainTable.Rows.Add(row);
        mainTable.AddFieldForMetadata("_Id", row.RowId, true);
        mainTable.AddFieldForMetadata(parentTableName + "_Id", row.ParentTableRowId, true);

        foreach (var item in jsonNode)
        {
            if (item.Value is IDictionary<string, JToken> childDic)
            {
                //An array of objects
                TableModel childTable = AddNodeTable(childDic, item.Key, row.RowId, mainTable.TableName);
                mainTable.AddChildTable(item.Key, childTable);
            }
            else if (item.Value.HasValues)
            {
                //An array of values
                IEnumerable<JToken> childAry = item.Value;
                TableModel childTable = AddNodeTable(childAry, item.Key, row.RowId, mainTable.TableName);
                mainTable.AddChildTable(item.Key, childTable);
            }
            else
            {
                //A single property and value
                //Adds the json property as a column and adds the item to the row of this table
                mainTable.AddFieldForMetadata(item.Key, item.Value, false);
                row.Fields.Add(new Field(item.Key, item.Value));
            }
        }
    }

    private TableModel AddNodeTable(IDictionary<string, JToken> childRows, string tableName, int parentRowId, string parentTableName)
    {
        TableModel nodeTable = new TableModel(tableName, parentTableName);
        AddDataRow(childRows, nodeTable, parentRowId, parentTableName);
        return nodeTable;
    }

    private TableModel AddNodeTable(IEnumerable<JToken> childArray, string tableName, int parentRowId, string parentTableName)
    {
        TableModel nodeTable = new TableModel(tableName, parentTableName);
        AddDataRow(childArray, nodeTable, parentRowId, parentTableName);
        return nodeTable;
    }

    /// <summary>
    /// Pops off the top "root" table if it is empty and promotes the next table to "root".
    /// May have a bug.
    /// </summary>
    private void RemoveEmptyRootTable()
    {
        //TODO: Check if this Should check for 0 DataRows instead of > 0
        if (_rootTable.Rows.TableRows.Count > 0
            && _rootTable.Rows.TableRows[0].Fields.Count == 0
            && (_rootTable.ChildTables.Count > 0
                && _rootTable.ChildTables.TryGetValue("root", out TableModel value1))) //means root table is empty
        {
            _rootTable = value1;
            foreach (var row in _rootTable.Rows.TableRows)
            {
                row.ParentTableRowId = 0;  //reset parent id becuse parent table is removed
            }

            foreach (var fmd in _rootTable.FieldMetaData)
            {
                if (fmd.FieldName.Equals("root_id", System.StringComparison.CurrentCultureIgnoreCase))
                {
                    fmd.FieldName = "Parent_Id";
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Kicks off all the work to generate the table structure.
    /// </summary>
    /// <returns>Returns the root table.</returns>
    public TableModel Parse(IDictionary<string, JToken> jsonRootNode)
    {
        AddDataRow(jsonRootNode, _rootTable, 0, "Parent");

        //If jsonRootNode is an array of objects or values, we end up with an empty root table
        RemoveEmptyRootTable();
        return _rootTable;
    }
}
