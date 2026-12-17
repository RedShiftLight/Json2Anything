using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

internal class TableModeler
{
    private const string DEFAULT_ROOT = "root";
    public bool EnableLogging { get; set; }
    public string RootTableName { get; private set; }
    private int _indentLevel = 0;
    private void Indent()
    {
        _indentLevel += 2;
    }
    private void Outdent()
    {
        _indentLevel -= 2;
    }

    private void Message(string msg)
    {
        if (EnableLogging)
            Console.WriteLine($"{new string(' ', _indentLevel)}{msg}");
    }

    private void Message()
    {
        if (EnableLogging)
            Console.WriteLine();
    }

    private TableModel _rootTable;

    public TableModeler(string rootTableName, bool enableLogging)
    {
        if (string.IsNullOrEmpty(RootTableName))
            RootTableName = DEFAULT_ROOT;
        else
            RootTableName = rootTableName;

        EnableLogging = enableLogging;
    }
    
    /// <summary>
    /// Asynchronously kicks off all the work to generate the table structure on a background thread.
    /// </summary>
    public Task<TableModel> ParseAsync(IDictionary<string, JToken> jsonRootNode,
        TableModel appendToModel = null, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Parse(jsonRootNode, appendToModel, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Kicks off all the work to generate the table structure.
    /// </summary>
    /// <returns>Returns the root table.</returns>
    /// <param name="jsonRootNode">The data to parse into the <see cref="TableModel"/></param>
    /// <param name="appendToModel">The <see cref="TableModel"/> to append the new data into.
    /// If null, will create a new <see cref="TableModel"/>. If itterating
    /// one object at a time into the same model, then this value must be provided.</param>
    public TableModel Parse(IDictionary<string, JToken> jsonRootNode, 
        TableModel appendToModel = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Message();
        Message($"Parsing JObject to make Table Model...");

        if (appendToModel == null)
        {
            _rootTable = new TableModel(RootTableName, null);
            Message($"[{RootTableName}] table created.");
        }
        else
        {
            _rootTable = appendToModel;
            Message($"Appending to [{appendToModel.TableName}] model.");
        }

        //Determine if the first level node is only a single property with an array
        bool startWithArray = jsonRootNode.Count() == 1
        && jsonRootNode.First().Value is not IDictionary<string, JToken>
        && jsonRootNode.First().Value.HasValues;

        if (startWithArray)
        {
            //In this case, The first object is just there so the json can be deserialized.
            //Start with the value that is in the object
            var item = jsonRootNode.First();
            IEnumerable<JToken> childAry = item.Value;
            AddArray(childAry, _rootTable, null, cancellationToken);
        }
        else
            AddObjectRow(jsonRootNode, _rootTable, null, cancellationToken);

        if (RemoveEmptyRootTable())
            Message($"Root table was blank. Child table was promoted to root.");

        Message();
        Message();
        return _rootTable;
    }

    /// <summary>
    /// Adds an object with properties
    /// </summary>
    private void AddObjectRow(IDictionary<string, JToken> jsonNode, TableModel mainTable, 
        TableRow parentRow, CancellationToken cancellationToken)
    {
        Indent();
        TableRow row = new TableRow(parentRow);
        mainTable.Rows.Add(row);

        Message($"Object added row {row.RowId} to [{mainTable.FQTN}]");
        int cnt = 0;
        foreach (var item in jsonNode)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cnt++;

            if (item.Value is IDictionary<string, JToken> childDic)
            {
                //An array of objects
                Message($"Object [{mainTable.FQTN}].{cnt}: - Property [{item.Key}] is an Object with {childDic.Count} properties");
                bool isNew = mainTable.FindOrAddChildTable(item.Key, out TableModel childTable);
                if (isNew)
                    Message($" -Made new child table [{childTable.FQTN}] for an Object");
                else
                    Message($"-Found existing child table [{childTable.FQTN}] for an Object");
                Message($" -Calling AddObjectRow for [{childTable.FQTN}]");
                AddObjectRow(childDic, childTable, row, cancellationToken);
            }
            else if (item.Value.HasValues)
            {
                //An array of values
                IEnumerable<JToken> childAry = item.Value;
                Message($"Object [{mainTable.FQTN}].{cnt}: - Property [{item.Key}] is an Array with {childAry.Count()} elements");
                bool isNew = mainTable.FindOrAddChildTable(item.Key, out TableModel childTable);
                if (isNew)
                    Message($"Made new child table [{childTable.FQTN}] for an Array");
                else
                    Message($"Found existing child table [{childTable.FQTN}] for an Array");
                Message($" -Calling AddArray for [{childTable.FQTN}]");
                AddArray(childAry, childTable, row, cancellationToken);
            }
            else
            {
                //A single property and value
                //Add the json property as a column and adds the item to the row of this table
                Message($"Object [{mainTable.FQTN}].{cnt}: - Property [{item.Key}] with value=[{item.Value}])");
                bool isNew = mainTable.FindOrAddColumn(item.Key, item.Value, false);
                if (isNew) Message($" -New column was added to [{mainTable.FQTN}]");
                row.Fields.Add(new Field(item.Key, item.Value));
                Message($" - New data element added for [{item.Key}]");
            }
        }
        Outdent();
    }

    /// <summary>
    /// Adds an array of values to a table.
    /// </summary>
    /// <exception cref="System.Exception">Pukes if we get an array of an array.</exception>
    private void AddArray(IEnumerable<JToken> arl, TableModel mainTable, 
        TableRow parentRow, CancellationToken cancellationToken)
    {
        Indent();
        Message($"Adding an array of {arl.Count()} elements to [{mainTable.TableName}]");
        int cnt = 0;
        foreach (var item in arl)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cnt++;
            if (item is IDictionary<string, JToken> childDic)
            {
                //An object with properties
                Message($" -ArrayItem [{mainTable.TableName}].{cnt}: an Object with {childDic.Count} properties: Calling AddObjectRow for [{mainTable.TableName}]");
                AddObjectRow(childDic, mainTable, parentRow, cancellationToken);
            }
            else if (item.HasValues)
            {
                //An array of an array - this is where things gets crazy!
                //The code below works for a simple case, but it makes a table for every nested array of the first array.
                //This can blow up making tons of table if the json has this situation.
                //So, I have it throw an exception before hitting the code.

                Message($" -ArrayItem has values - an array inside this array? - will throw exception. Can't handle an array of an array.");
                Outdent();
                throw new System.Exception("It looks like there is an array of an array. This condition is not handled. It would make too many tables.");

                /* I tried, but realized this code generates too many tables.
                IEnumerable<JToken> childAry = item;
                Message($" -ArrayItem [{mainTable.FQTN}].{cnt}: - nests another Array with {childAry.Count()} elements");

                //Adding a row just to record the index in this array, then send the values through another loop.
                Message($" -Adding a row to this table just to have a ParentRowId for the nested array's child table.");
                TableRow row = new TableRow(parentRowId);

                mainTable.Rows.Add(row);
                Message($" -Added row {row.RowId} to [{mainTable.FQTN}]");

                bool isNew = mainTable.FindOrAddColumn("NestedArray", item, false);
                if (isNew) Message($" -New column [NestedArray] was added to [{mainTable.FQTN}]");

                row.Fields.Add(new Field("NestedArrayIndex", cnt));
                Message($" -New data element [NestedArrayIndex] with value=[{cnt}] to new row");

                //Send the nested array around for another go.
                isNew = mainTable.FindOrAddChildTable($"{mainTable.TableName}_EmbeddedArray_{cnt}", out TableModel childTable);
                if (isNew)
                    Message($"Made new child table [{childTable.FQTN}] for an Array");
                else
                    Message($"Found existing child table [{childTable.FQTN}] for an Array");

                Message($" -Calling AddArray for [{childTable.FQTN}]");
                AddArray(childAry, childTable, row.RowId);
                */
            }
            else if (item != null)
            {
                //A single value within an array
                Message($" -ArrayItem [{mainTable.TableName}].{cnt}: a single value from an array");
                TableRow row = new TableRow(parentRow);

                mainTable.Rows.Add(row);
                Message($" -Added row {row.RowId} to [{mainTable.FQTN}]");

                bool isNew = mainTable.FindOrAddColumn("DataArray", item, false);
                if (isNew) Message($" -New column [DataArray] was added to [{mainTable.FQTN}]");

                row.Fields.Add(new Field("DataArray", item));
                Message($" -New data element [DataArray] with value=[{item}] to new row");
            }
        }
        Outdent();
    }

    /// <summary>
    /// I don't think this is needed anymore since I changed the code that caused it.
    /// Pops off the top "root" table if it is empty and promotes the next table to "root".
    /// Returns True if root was swapped, else False.
    /// </summary>
    private bool RemoveEmptyRootTable()
    {
        if (_rootTable.Rows.TableRows.Count == 1
            && _rootTable.Rows.TableRows[0].Fields.Count == 0
            && (_rootTable.ChildTables.Count == 1)) //means root table is empty
        {
            Message($"*************Removing empty root table.***************");

            var kvp = _rootTable.ChildTables.First();
            TableModel realRootTable = kvp.Value;
            realRootTable.TableName = RootTableName;
            realRootTable.ParentTable = null;
            _rootTable = realRootTable;

            foreach (var row in _rootTable.Rows.TableRows)
            {
                row.ParentTableRow = null;  //reset parent id becuse parent table is removed
            }

            foreach (var fmd in _rootTable.Columns)
            {
                if (fmd.FieldName.Equals($"{RootTableName}{TableModel.ID}", System.StringComparison.CurrentCultureIgnoreCase))
                {
                    fmd.FieldName = $"{TableModel.PARENT_ID}";
                    break;
                }
            }
            return true;
        }
        return false;
    }
}
