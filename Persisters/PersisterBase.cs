using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
    /// Gets or sets the rows for the tables
    /// </summary>
    Dictionary<string, StringBuilder> ContentsOutput { get; set; }

    /// <summary>
    /// Generates the table structures for all tables and populates the
    /// <see cref="StructuresOutput"/> property.
    /// </summary>
    void OutputStructures(CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously generates the table structures for all tables and populates the
    /// <see cref="StructuresOutput"/> property.
    /// </summary>
    Task OutputStructuresAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates the table rows and populates the <see cref="ContentsOutput"/> property.
    /// </summary>
    void OutputContents(CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously generates the table rows and populates the <see cref="ContentsOutput"/> property.
    /// </summary>
    Task OutputContentsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Appends the content output after the structure output.
    /// </summary>
    Dictionary<string, StringBuilder> GetCombinedNamedOutputs();
    StringBuilder GetCombinedStructureOutput();
    StringBuilder GetCombinedContentOutput();

    /// <summary>
    /// Generates the text for the table structure to be put into the StringBuilder.
    /// </summary>
    StringBuilder MakeStructureOutput(TableModel mainTable, int textBlockCount);

    /// <summary>
    /// Generates the text for the table rows to be put into the StringBuilder.
    /// </summary>
    StringBuilder MakeContentOutput(TableModel mainTable, int textBlockCount);
}

/// <summary>
/// The custom method that will return a StringBuilder with the desired text.
/// </summary>
delegate StringBuilder OutputMaker(TableModel mainTable, int textBlockCount);

public abstract class PersisterBase : IPersister
{
    #region IPersister implementation
    public TableModelManager ModelManager { get; set; }
    public Dictionary<string, StringBuilder> StructuresOutput { get; set; }
    public Dictionary<string, StringBuilder> ContentsOutput { get; set; }

    // 1. Public Synchronous Methods
    public void OutputStructures(CancellationToken cancellationToken = default)
    {
        OutputStructuresCoreAsync(isAsync: false, cancellationToken).GetAwaiter().GetResult();
    }

    public void OutputContents(CancellationToken cancellationToken = default)
    {
        OutputContentsCoreAsync(isAsync: false, cancellationToken).GetAwaiter().GetResult();
    }

    public Dictionary<string, StringBuilder> GetCombinedNamedOutputs()
    {
        Dictionary<string, StringBuilder> tmp = new Dictionary<string, StringBuilder>();

        foreach (var item in StructuresOutput)
            tmp.Add(item.Key, item.Value);

        foreach (var item in ContentsOutput)
            tmp[item.Key].Append(item.Value);

        return tmp;
    }

    public StringBuilder GetCombinedStructureOutput()
    {
        StringBuilder sb = new StringBuilder();
        foreach (var item in StructuresOutput)
            sb.Append(item.Value);
        return sb;
    }

    public StringBuilder GetCombinedContentOutput()
    {
        StringBuilder sb = new StringBuilder();
        foreach (var item in ContentsOutput)
            sb.Append(item.Value);
        return sb;
    }

    // 2. Public Asynchronous Methods
    public Task OutputStructuresAsync(CancellationToken cancellationToken = default)
    {
        return OutputStructuresCoreAsync(isAsync: true, cancellationToken);
    }

    public Task OutputContentsAsync(CancellationToken cancellationToken = default)
    {
        return OutputContentsCoreAsync(isAsync: true, cancellationToken);
    }
    #endregion

    #region Shared Core Implementation

    private async Task OutputStructuresCoreAsync(bool isAsync, CancellationToken cancellationToken)
    {
        if (ModelManager.RootTableModel == null)
        {
            if (isAsync)
                await ModelManager.LoadStructureAsync(cancellationToken).ConfigureAwait(false);
            else
                ModelManager.LoadStructure(cancellationToken);
        }

        var tmp = new Dictionary<string, StringBuilder>();
        RecurseThroughTableModel(ModelManager.RootTableModel, tmp, MakeStructureOutput, 0, cancellationToken);
        StructuresOutput = tmp;
    }

    private async Task OutputContentsCoreAsync(bool isAsync, CancellationToken cancellationToken)
    {
        if (ModelManager.RootTableModel == null)
        {
            if (isAsync)
                await ModelManager.LoadStructureAsync(cancellationToken).ConfigureAwait(false);
            else
                ModelManager.LoadStructure(cancellationToken);
        }

        if (isAsync)
        {
            await ModelManager.LoadDataAsync(
                (model, cnt) => SaveContentToOutput(model, cnt, cancellationToken),
                cancellationToken
            ).ConfigureAwait(false);
        }
        else
        {
            ModelManager.LoadData(
                (model, cnt) => SaveContentToOutput(model, cnt, cancellationToken),
                cancellationToken
            );
        }
    }

    private void SaveContentToOutput(TableModel model, int dataRowCount, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tmp = new Dictionary<string, StringBuilder>();
        RecurseThroughTableModel(ModelManager.RootTableModel, tmp, MakeContentOutput, dataRowCount, cancellationToken);
        ContentsOutput = tmp;
    }

    private void RecurseThroughTableModel(TableModel mainTable,
        Dictionary<string, StringBuilder> output, OutputMaker outputMaker,
        int textBlockCount, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Get the output of the maker
        StringBuilder tempOutput = outputMaker(mainTable, textBlockCount);

        // Add a new item to the Dictionary or append to the existing StringBuilder
        if (output.TryGetValue(mainTable.FQTN, out var existingSb))
            existingSb.Append(tempOutput);
        else
            output[mainTable.FQTN] = tempOutput;

        // Grind through the child tables
        if (mainTable.ChildTables.Count > 0)
        {
            foreach (var table in mainTable.ChildTables)
            {
                RecurseThroughTableModel(table.Value, output, outputMaker, textBlockCount, cancellationToken);
            }
        }
    }

    #endregion

    public abstract StringBuilder MakeStructureOutput(TableModel mainTable, int textBlockCount);

    public abstract StringBuilder MakeContentOutput(TableModel mainTable, int textBlockCount);
}
