using Json2Anything.Tools;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Json2Anything.Persisters;

public interface IFlatDataFilePersister
{
    FlatFileConfig Config { get; set; }
    Dictionary<string, StringBuilder> FileContent { get; set; }
    Dictionary<string, StringBuilder> GenerateFileContent(TableModel mainTable);
}

public class FlatDataFilePersister : IFlatDataFilePersister
{
    public FlatFileConfig Config { get; set; }

    public Dictionary<string, StringBuilder> FileContent { get; set; }

    public FlatDataFilePersister(FlatFileConfig config)
    {
        Config = config;
    }

    public virtual Dictionary<string, StringBuilder> GenerateFileContent(TableModel mainTable)
    {
        FileContent = new Dictionary<string, StringBuilder>();
        CreateFileContent(mainTable, FileContent);
        return FileContent;
    }

    private void CreateFileContent(TableModel mainTable, Dictionary<string, StringBuilder> fileContent)
    {
        FlatFileWriter w = new FlatFileWriter(Config);

        //Process the content of mainTable
        var headers = mainTable.Columns.Select(x => x.FieldName).ToArray();
        w.AddRow(headers);

        foreach (var row in mainTable.Rows.TableRows)
        {
            string[] identities = new string[] { row.RowId.ToString(), row.ParentTableRowId.ToString() };
            var content = row.Fields.Select(x => x.FieldValue.ToString());

            string[] combined = [.. identities, .. content];
            w.AddRow(combined);
        }

        fileContent.Add(mainTable.TableName, w.GetFileContentsr());

        //Make recursive call for each child table
        foreach (var childTable in mainTable.ChildTables)
        {
            CreateFileContent(childTable.Value, fileContent);
        }
    }

}
