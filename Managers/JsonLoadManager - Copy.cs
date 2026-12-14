using Json2Anything.Persisters;
using Json2Anything.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

namespace Json2Anything.Managerscopy;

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

            var tableModeler = new JsonTableModeler();
            tableModeler.EnableLogging = enableLogging;
            RootTableModel = tableModeler.Parse(jsonObject);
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
    /// Loading the json data and building the TableModel must be done together
    /// due to the size of the json data. In this case, it will enumerate each
    /// line of the file into the JObject, then build/update the TableModel.
    /// Only Table and Column information is kept. The persister will need to
    /// enumerate the file again to generare the insert statements.
    /// </summary>
    public void ConvertGzFile2TableModel(string filePath)
    {
        var serializer = JsonSerializer.CreateDefault();

        //Clear dependent variables
        RootTableModel = null;

        //Prime the TableModeler
        var tableModeler = new JsonTableModeler();
        tableModeler.EnableLogging = false;

        int cnt = 0;
        foreach (var line in TextFileLineEnumerator.EnumerateGzTextFileLines(filePath))
        {
            cnt++;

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
                    var model = tableModeler.Parse(jsonObject);
                    if (RootTableModel == null)
                        RootTableModel = model;
                    else
                        RootTableModel.AbsorbModelStructure(model);
                }
                catch (Exception ex)
                {
                    throw new Exception($"Unable to convert the row# {cnt} json object into a table structure.", ex);
                }
            }

            if (cnt % 1000 == 0)
            {
                Console.WriteLine($"Processed {cnt} lines of unknown amount");
            }
        }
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
