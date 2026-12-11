using System.Collections.Generic;
using System.Text;

namespace Json2Anything.Persisters;

public interface ISqlPersister
{
    StringBuilder DdlScript { get; set; }
    StringBuilder TableScript { get; set; }
    Dictionary<string, StringBuilder> CsvFileContent { get; set; }
    StringBuilder GenerateDdlScript(TableModel mainTable);
    StringBuilder GenerateInsertScript(TableModel mainTable);
    void GenerateBothScripts(TableModel mainTable);
}

public abstract class SqlPersisterBase : ISqlPersister
{
    public StringBuilder DdlScript { get; set; }
    public StringBuilder TableScript { get; set; }
    public Dictionary<string, StringBuilder> CsvFileContent { get; set; }

    public virtual StringBuilder GenerateDdlScript(TableModel mainTable)
    {
        TableScript = new StringBuilder();
        CreateDdlScript(mainTable, TableScript);
        return TableScript;
    }

    public virtual StringBuilder GenerateInsertScript(TableModel mainTable)
    {
        DdlScript = new StringBuilder();
        CreateInsertScript(mainTable, DdlScript);
        return DdlScript;
    }

    public virtual void GenerateBothScripts(TableModel mainTable)
    {
        GenerateDdlScript(mainTable);
        GenerateInsertScript(mainTable);
    }

    protected abstract void CreateDdlScript(TableModel mainTable, StringBuilder outputScript);

    protected abstract void CreateInsertScript(TableModel mainTable, StringBuilder outputScript);

}
