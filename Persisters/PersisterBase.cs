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
/// <see cref="StructuresOutput"/> and <see cref="ContentsOutput"/>.
/// </summary>
public interface IPersister
{
    TableModelManager ModelManager { get; set; }

    /// <summary>
    /// Gets or sets the structure for the tables
    /// </summary>
    Dictionary<string, StringBuilder> StructuresOutput { get; set; }

    /// <summary>
    /// Gets or sets the rows for the tabls
    /// </summary>
    Dictionary<string, StringBuilder> ContentsOutput { get; set; }

    /// <summary>
    /// Generates the table structures for all tables and populates the
    /// <see cref="StructuresOutput"/> property.
    /// </summary>
    void OutputStructures();

    /// <summary>
    /// Generates the table rows and populates the <see cref="ContentsOutput"/> property.
    /// </summary>
    void OutputContents();

    /// <summary>
    /// Generates the text for the table structure to be put into the StringBuilder.
    /// </summary>
    /// <param name="mainTable">The data to parse to create the text.</param>
    /// <param name="textBlockCount">If processing blocks of text on demand, provides a block number.</param>
    StringBuilder MakeStructureOutput(TableModel mainTable, int textBlockCount);

    /// <summary>
    /// Generates the text for the table rows to be put into the StringBuilder.
    /// </summary>
    /// <param name="mainTable">The data to parse to create the text.</param>
    /// <param name="textBlockCount">If processing blocks of text on demand, provides a block number.</param>
    StringBuilder MakeContentOutput(TableModel mainTable, int textBlockCount);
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
    public TableModelManager ModelManager { get; set; }
    public Dictionary<string, StringBuilder> StructuresOutput { get; set; }
    public Dictionary<string, StringBuilder> ContentsOutput { get; set; }

    public void OutputStructures()
    {
        //Not desired situation, but at least it will work.
        //The user may want to call ModelManager.LoadStructure at an earlier stage.
        if (ModelManager.RootTableModel == null) ModelManager.LoadStructure();

        //No callback needed for this operation.
        //This is because the entire structure must be built before making the output.
        var tmp = new Dictionary<string, StringBuilder>();
        RecurseThroughTableModel(ModelManager.RootTableModel, tmp, MakeStructureOutput, 0);
        StructuresOutput = tmp;
    }

    public void OutputContents()
    {
        //Not desired situation, but at least it will work.
        //The user may want to call ModelManager.LoadStructure at an earlier stage.
        if (ModelManager.RootTableModel == null) ModelManager.LoadStructure();

        //This methid requires a callback because it enumerates the input data.
        //When the data is loaded, this callback will write the output to the property.
        ModelManager.LoadData(SaveContentToOutput);
    }
    #endregion

    private void SaveContentToOutput(TableModel model, int dataRowCount)
    {
        var tmp = new Dictionary<string, StringBuilder>();
        RecurseThroughTableModel(ModelManager.RootTableModel, tmp, MakeContentOutput, dataRowCount);
        ContentsOutput = tmp;
    }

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

    public abstract StringBuilder MakeStructureOutput(TableModel mainTable, int textBlockCount);

    public abstract StringBuilder MakeContentOutput(TableModel mainTable, int textBlockCount);
}
