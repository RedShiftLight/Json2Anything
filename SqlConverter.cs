using Json2Anything.Tools;
using Json2Anything.Persisters;
using Newtonsoft.Json.Linq;
using System;
using System.Text;

namespace Json2Anything;

public enum JsonDataSource
{
    Text,
    File,
    Uri
}

public class SqlConverter
{
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTable { get; private set; }
    public StringBuilder DdlScript { get; private set; }
    public StringBuilder TableScript { get; private set; }

    /// <summary>
    /// Convert the json string into json objects
    /// </summary>
    /// <param name="jsonDataSource">Indicates how to get the json text.</param>
    /// <param name="dataSourceValue">The value to use when getting the json text.</param>
    public void Convert2JObject(JsonDataSource jsonDataSource, string dataSourceValue)
    {
        try
        {
            //Clear dependant variables
            RootJsonObject = null;
            RootTable = null;
            DdlScript = null;
            TableScript = null;

            switch (jsonDataSource)
            {
                case JsonDataSource.Text:
                    RootJsonObject = JsonDeserializer.Deserialize(new JsonText(dataSourceValue));
                    break;
                case JsonDataSource.File:
                    RootJsonObject = JsonDeserializer.Deserialize(new FilePath(dataSourceValue));
                    break;
                case JsonDataSource.Uri:
                    RootJsonObject = JsonDeserializer.Deserialize(new Url(dataSourceValue));
                    break;
            }
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to deserialize the json text.", ex);
        }
    }

    /// <summary>
    /// Convert the json object and all children into a table structure.
    /// </summary>
    public void Convert2Tables(JObject jsonObject)
    {
        try
        {
            //Clear dependant variables
            RootTable = null;
            DdlScript = null;
            TableScript = null;

            var converter = new JsonTableModeler();
            RootTable = converter.Parse(jsonObject);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to convert the json objects into a table structure.", ex);
        }
    }

    /// <summary>
    /// Converts the table structure into DDL statements.
    /// </summary>
    public void GenerateDdlScript(TableModel rootTable, IPersister persister)
    {
        try
        {
            //Clear dependant variables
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
    public void GenerateInsertScript(TableModel rootTable, IPersister persister)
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
    /// Calls all 4 methods so you don't have to.
    /// </summary>
    public void DoEverything(JsonDataSource jsonDataSource, string dataSourceValue, IPersister persister)
    {
        Convert2JObject(jsonDataSource, dataSourceValue);
        Convert2Tables(RootJsonObject);
        GenerateDdlScript(RootTable, persister);
        GenerateInsertScript(RootTable, persister);
    }
}
