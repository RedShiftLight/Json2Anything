using Json2Anything.Persisters;
using Json2Anything.Tools;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;

namespace Json2Anything.Managers;

public class PersisterManager
{
    public StringBuilder DdlScript { get; private set; }
    public StringBuilder TableScript { get; private set; }
    public Dictionary<string, StringBuilder> FileContent { get; set; }

    /// <summary>
    /// Converts the table structure into DDL statements.
    /// </summary>
    public void GenerateDdlScript(TableModel rootTable, ISqlPersister persister)
    {
        try
        {
            //Clear dependent variables
            TableScript = null;

            DdlScript = persister.GenerateDdlScript(rootTable);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to convert table structure into Ddl script.", ex);
        }
    }

    /// <summary>
    /// Converts the table structure into insert statements.
    /// </summary>
    public void GenerateInsertScript(TableModel rootTable, ISqlPersister persister)
    {
        try
        {
            TableScript = persister.GenerateInsertScript(rootTable);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to convert table structure into Ddl script.", ex);
        }
    }

    /// <summary>
    /// Calls both Sql Generate methods so you don't have to.
    /// </summary>
    public void GenerateBothSqlScripts(TableModel rootTable, ISqlPersister persister)
    {
        try
        {
            GenerateDdlScript(rootTable, persister);
            GenerateInsertScript(rootTable, persister);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to convert table structure into Ddl/Insert scripts.", ex);
        }
    }

    /// <summary>
    /// Converts the table structure into flat text files.
    /// </summary>
    public void GenerateFlatFileContents(TableModel rootTable, IFlatDataFilePersister persister)
    {
        try
        {
            FileContent = persister.GenerateFileContent(rootTable);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to convert table structure into flat file content.", ex);
        }
    }
}
