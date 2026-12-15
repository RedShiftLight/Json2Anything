using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;

namespace Json2Anything.Tools;

/// <summary>
/// Manages the loading of the data source, 
/// deserializing it into <see cref="RootJsonObject"/>,
/// and constructing the <see cref="RootTableModel"/>
/// with table structure information.
/// Does not load data rows.
/// </summary>
public class TableModelManager
{
    public DataSourceInteraction DsInteraction { get; private set; }
    public bool EnableLogging { get; private set; }
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTableModel { get; private set; }

    public TableModelManager(DataSourceInteraction dsInteraction, bool enableLogging = false)
    {
        DsInteraction = dsInteraction;
        EnableLogging = enableLogging;
    }

    private void CycleThroughDataInput(Action<TableModel, int> callback)
    {
        //Get the NewtonSoft JsonSerializer
        var serializer = JsonSerializer.CreateDefault();

        //Prime the TableModeler
        TableModeler tm = new TableModeler(EnableLogging);

        //Get the file path or the json text
        DsInteraction.EnsureInput();

        //Loop through the data (be it a file or text)
        int cnt = 0;
        foreach (var line in DsInteraction.Enumerator(DsInteraction.Input))
        {
            cnt++;

            /*  The default JsonTextReader and JObject.Parse() have 2 settings to understand...
             *  1. DateParseHandling = DateParseHandling.DateTime:
             *     Automatically converts ISO-formatted strings (like "2026-12-12T04:30:00Z") 
             *     into DateTime values instead of keeping them as string.
             *  2. FloatParseHandling = FloatParseHandling.Double: 
             *     Parses all floating-point numbers as 64-bit double values rather than decimal, 
             *     which can lose precision on high-precision numbers.
             *     
             *  Add this if you don't want the defaults.
             *   {
             *       DateParseHandling = DateParseHandling.None,     // Keeps date strings as raw strings
             *       FloatParseHandling = FloatParseHandling.Decimal // Preserves exact decimal precision
             *   };
            */

            var jsonReader = new JsonTextReader(new StringReader(line));
            JObject jsonObject = serializer.Deserialize<JObject>(jsonReader);
            if (jsonObject != null)
            {
                try
                {
                    var model = tm.Parse(jsonObject);
                    if (RootTableModel == null)
                    {
                        RootTableModel = model;
                        callback(model, cnt);
                    }
                    else
                        callback(model, cnt);
                }
                catch (Exception ex)
                {
                    throw new Exception($"Unable to convert row# {cnt} into a table structure.", ex);
                }
            }

            if (cnt % 1000 == 0)
            {
                Console.WriteLine($"Processed {cnt} lines of unknown amount");
            }
        }
    }

    /// <summary>
    /// Cycles through the input and calls
    /// <see cref="TableModel.AbsorbModelStructure"/> with each enumeration.
    /// </summary>
    public void LoadStructure()
    {
        Action<TableModel, int> enumerateAction = (model, cnt) => RootTableModel.AbsorbModelStructure(model, cnt);
        CycleThroughDataInput(enumerateAction);
    }

    /// <summary>
    /// Cycles through the input and calls
    /// <see cref="TableModel.OverwriteRowData"/> with each enumeration.
    /// Then calls the callback action which resides in the persister.
    /// </summary>
    public void LoadData(Action<TableModel, int> persisterCallback)
    {
        Action<TableModel, int> enumerateAction = (model, cnt) => IntermediateCallback(model, cnt, persisterCallback);
        CycleThroughDataInput(enumerateAction);
    }

    private void IntermediateCallback(TableModel model, int dataRowCount, Action<TableModel, int> persisterCallback)
    {
        RootTableModel.OverwriteRowData(model, dataRowCount);
        persisterCallback(model, dataRowCount);
    }
}
