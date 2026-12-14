using Json2Anything.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace Json2Anything.Persisters;

/// <summary>
/// The persister reads the <see cref="TableModel"/> and creates definitions 
/// and content for each table. Results are fetched by the properties 
/// <see cref="TableStructures"/> and <see cref="TableContents"/>.
/// </summary>
public interface IPersister
{
    /// <summary>
    /// Gets or sets the structure for the tables
    /// </summary>
    Dictionary<string, StringBuilder> TableStructures { get; set; }

    /// <summary>
    /// Gets or sets the rows for the tabls
    /// </summary>
    Dictionary<string, StringBuilder> TableContents { get; set; }

    /// <summary>
    /// Generates the table structures for all tables and populates the
    /// <see cref="TableStructures"/> property.
    /// Also returns it if you prefer.
    /// </summary>
    Dictionary<string, StringBuilder> GenerateTableStructures(TableModel mainTable);

    /// <summary>
    /// Generates the table rows for all tables from data that is already 
    /// in the <see cref="TableModel"/>. 
    /// Populates the <see cref="TableContents"/> property.
    /// Returns the <see cref="TableContents"/> property.
    /// </summary>
    Dictionary<string, StringBuilder> GeneratePreLoadedTableContents(TableModel mainTable);

    /// <summary>
    /// Generates the table rows and populates the
    /// <see cref="TableContents"/> property.
    /// Opens the file for reading and operates on one complete top level object at a time.
    /// Calls <see cref="OnDemandEnumerator"/> for each complete top level object.
    /// </summary>
    /// <param name="mainTable">Used as the model for making the data rows in the tables.</param>
    /// <param name="targetPath">The path to the file or whatever that will be opened 
    /// by the <see cref="OnDemandEnumerator"/>.</param>
    /// <param name="targetEnumerator">The method to call which will read blocks of text from the target.</param>
    /// <param name="outputMaker">The custom method that returns a StringBuilder with the desired output.</param>
    void GenerateOnDemandTableContents(TableModel mainTable, string targetPath, OnDemandEnumerator targetEnumerator);

    /// <summary>
    /// Generates the text for the table structure to be put into the StringBuilder.
    /// </summary>
    /// <param name="mainTable">The data to parse to create the text.</param>
    /// <param name="textBlockCount">If processing blocks of text on demand, provides a block number.</param>
    StringBuilder MakeTableStructureOutput(TableModel mainTable, int textBlockCount);

    /// <summary>
    /// Generates the text for the table rows to be put into the StringBuilder.
    /// </summary>
    /// <param name="mainTable">The data to parse to create the text.</param>
    /// <param name="textBlockCount">If processing blocks of text on demand, provides a block number.</param>
    StringBuilder MakeTableContentOutput(TableModel mainTable, int textBlockCount);
}


/// <summary>
/// The custom method that will return a StringBuilder with the desired text.
/// </summary>
/// <param name="mainTable">The <see cref="TableModel"/> to read.</param>
/// <param name="textBlockCount">Indicates the block number when enumerating the blocks of text.</param>
delegate StringBuilder OutputMaker(TableModel mainTable, int textBlockCount);

public abstract class PersisterBase : IPersister
{
    #region IPersister implementation
    public Dictionary<string, StringBuilder> TableStructures { get; set; }
    public Dictionary<string, StringBuilder> TableContents { get; set; }

    public Dictionary<string, StringBuilder> GenerateTableStructures(TableModel mainTable)
    {
        var tmp = new Dictionary<string, StringBuilder>();
        RecurseThroughTableModel(mainTable, tmp, MakeTableStructureOutput, 0);
        TableStructures = tmp;
        return tmp;
    }
    public Dictionary<string, StringBuilder> GeneratePreLoadedTableContents(TableModel mainTable)
    {
        var tmp = new Dictionary<string, StringBuilder>();
        RecurseThroughTableModel(mainTable, tmp, MakeTableContentOutput, 0);
        TableContents = tmp;
        return tmp;
    }
    public void GenerateOnDemandTableContents(TableModel mainTable, string targetPath, OnDemandEnumerator targetEnumerator)
    {
        try
        {
            //Start with a fresh dictionary
            var tmp = new Dictionary<string, StringBuilder>();

            var serializer = JsonSerializer.CreateDefault();

            //Need the TableModeler to parse the JObject into the TableModel
            var tableModeler = new JsonTableModeler();
            tableModeler.EnableLogging = false;

            //Start with an empty set of data in all tables and reset all row identities.
            mainTable.PurgeAllRows(true);

            int textBlockCount = 0;
            foreach (var line in targetEnumerator(targetPath))
            {
                textBlockCount++;

                //Don't process empty lines
                if (String.IsNullOrWhiteSpace(line)) continue;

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
                        //Put the JObject into the existing mainTable
                        tableModeler.Parse(jsonObject, mainTable);

                        //Append to the values in the dictionary.
                        RecurseThroughTableModel(mainTable, tmp, MakeTableContentOutput, textBlockCount);

                        //Clear out the data in the tables, but don't lose the row identities
                        mainTable.PurgeAllRows(false);
                    }
                    catch (Exception ex)
                    {
                        throw new Exception($"Unable to convert the row# {textBlockCount} json object into table contents.", ex);
                    }
                }

                if (textBlockCount % 1000 == 0)
                {
                    Console.WriteLine($"Processed {textBlockCount} lines of unknown amount");
                }
            }
        }
        catch (Exception ex)
        {
            throw new Exception("Error while looping through file objects.", ex);
        }
    }
    #endregion

    private void RecurseThroughTableModel(TableModel mainTable, Dictionary<string, StringBuilder> output,
        OutputMaker outputMaker, int textBlockCount)
    {
        //Get the output of the maker
        StringBuilder tempOutput = outputMaker(mainTable, textBlockCount);

        //Add a new item to the Dictionary or append to the existing the StringBuilder
        if (output.TryGetValue(mainTable.FQTN, out var existingSb))
            existingSb.Append(tempOutput);  //Append
        else
            output[mainTable.FQTN] = tempOutput;  //Add new


        //Grind through the child tables
        if (mainTable.ChildTables.Count > 0)
        {
            foreach (var table in mainTable.ChildTables)
            {
                RecurseThroughTableModel(table.Value, output, outputMaker, textBlockCount);
            }
        }
    }

    public abstract StringBuilder MakeTableStructureOutput(TableModel mainTable, int textBlockCount);

    public abstract StringBuilder MakeTableContentOutput(TableModel mainTable, int textBlockCount);
}
