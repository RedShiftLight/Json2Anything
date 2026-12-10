using Json2Sql.Converters;
using System.Text;

namespace Json2Sql.SqlPersister;

public interface ISqlPersister
{
    StringBuilder DdlScript { get; set; }
    StringBuilder TableScript { get; set; }
    StringBuilder GenerateDdlScript(DbTable mainTable);
    StringBuilder GenerateInsertScript(DbTable mainTable);
    void GenerateBothScripts(DbTable mainTable);
}

public abstract class SqlPersisterBase : ISqlPersister
{
    public StringBuilder DdlScript { get; set; }
    public StringBuilder TableScript { get; set; }

    public virtual StringBuilder GenerateDdlScript(DbTable mainTable)
    {
        TableScript = new StringBuilder();
        CreateDdlScript(mainTable, TableScript);
        return TableScript;
    }

    public virtual StringBuilder GenerateInsertScript(DbTable mainTable)
    {
        DdlScript = new StringBuilder();
        CreateInsertScript(mainTable, DdlScript);
        return DdlScript;
    }

    public virtual void GenerateBothScripts(DbTable mainTable)
    {
        GenerateDdlScript(mainTable);
        GenerateInsertScript(mainTable);
    }

    protected abstract void CreateDdlScript(DbTable mainTable, StringBuilder outputScript);

    protected abstract void CreateInsertScript(DbTable mainTable, StringBuilder outputScript);

}
