using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Json2Anything.Persisters;

public class FlatFilePersister : PersisterBase
{
    public FlatFileConfig Config { get; set; }
    public override StringBuilder MakeTableStructureOutput(TableModel mainTable, int textBlockCount)
    {
        FlatFileWriter w = new FlatFileWriter(Config);

        //Process the headers of mainTable
        var headers = mainTable.Columns.Select(x => x.FieldName).ToArray();
        w.AddRow(headers);
        var sb = w.GetFileContents();
        return sb;
    }
    public override StringBuilder MakeTableContentOutput(TableModel mainTable, int textBlockCount)
    {
        FlatFileWriter w = new FlatFileWriter(Config);

        //Process the rows of mainTable
        foreach (var row in mainTable.Rows.TableRows)
        {
            string[] identities = new string[] { row.RowId.ToString(), (row.ParentTableRow?.RowId ?? 0).ToString() };
            var content = row.Fields.Select(x => x.FieldValue.ToString());

            string[] combined = [.. identities, .. content];
            w.AddRow(combined);
        }

        var sb = w.GetFileContents();
        return sb;
    }

    /// <summary>
    /// Uses <see cref="FlatFileConfig.WindowsDefaultCsv"/> as the Config.
    /// </summary>
    public FlatFilePersister() : this(FlatFileConfig.WindowsDefaultCsv) { }

    /// <summary>
    /// Uses the provided <see cref="FlatFileConfig"/> to determine how to read the file.
    /// </summary>
    public FlatFilePersister(FlatFileConfig config)
    {
        if (config == null)
            throw new ArgumentNullException(nameof(config));
        else
            Config = config;
    }
}
