using Json2Anything.Persisters;
using Json2Anything.Tools;
using Newtonsoft.Json.Linq;
using System;
using System.Text;

namespace Json2Anything.Managers;

public enum JsonDataSource
{
    Text,
    File,
    Web
}

public class JsonLoadManager
{
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTableModel { get; private set; }

    public void ClearAllData()
    {
        RootJsonObject = null;
        RootTableModel = null;
    }

    /// <summary>
    /// Convert the json string into json objects.
    /// This is here so the user can inject a custom HttpClient to the WebSource if special headers are needed.
    /// </summary>
    /// <param name="webSource">Points to the location on the web to get the json.</param>
    public void Convert2JObject(WebSource webSource)
    {
        try
        {
            //Clear dependent variables
            ClearAllData();
            RootJsonObject = JsonDeserializer.Deserialize(webSource);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to deserialize the json text.", ex);
        }
    }

    public void Convert2JObject(JsonDataSource jsonDataSource, string dataSourceValue)
    {
        try
        {
            //Clear dependent variables
            ClearAllData();

            switch (jsonDataSource)
            {
                case JsonDataSource.Text:
                    RootJsonObject = JsonDeserializer.Deserialize(new TextSource(dataSourceValue));
                    break;
                case JsonDataSource.File:
                    RootJsonObject = JsonDeserializer.Deserialize(new FileSource(dataSourceValue));
                    break;
                case JsonDataSource.Web:
                    RootJsonObject = JsonDeserializer.Deserialize(new WebSource(dataSourceValue));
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
    public void Convert2TableModel(JObject jsonObject, bool enableLogging = false)
    {
        try
        {
            //Clear dependent variables
            RootTableModel = null;

            var converter = new JsonTableModeler();
            converter.EnableLogging = enableLogging;
            RootTableModel = converter.Parse(jsonObject);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to convert the json objects into a table structure.", ex);
        }
    }

    /// <summary>
    /// Calls all 4 methods so you don't have to.
    /// </summary>
    public void ConvertBoth(JsonDataSource jsonDataSource, string dataSourceValue)
    {
        Convert2JObject(jsonDataSource, dataSourceValue);
        Convert2TableModel(RootJsonObject);
    }

    /// <summary>
    /// Calls all 4 methods so you don't have to.
    /// This is here so the user can inject a custom HttpClient to the WebSource if special headers are needed.
    /// </summary>
    /// <param name="webSource">Points to the location on the web to get the json.</param>
    public void ConvertBoth(WebSource webSource)
    {
        Convert2JObject(webSource);
        Convert2TableModel(RootJsonObject);
    }
}
