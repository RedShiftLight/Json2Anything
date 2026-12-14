using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace Json2Anything.Tools;

public enum JsonDataSourceType { RawText, TextFile, GzFile, WebUrl }

/// <summary>
/// Contains multiple avenues to provide the json to be deserialized.
/// </summary>
internal class JsonDeserializer
{
    public static JObject Deserialize(TextSource jsonText)
    {
        StringReader stringReader = null;

        if (jsonText.Text.StartsWith("["))
            //It means the file starts with array and not an object
            //Json must start with an object, so add a fake one so it can be deserialized.
            stringReader = new StringReader("{\"TempRootNode\":" + jsonText.Text + "}");
        else
            stringReader = new StringReader(jsonText.Text);

        JsonSerializer d = new JsonSerializer();
        JsonTextReader rdr = new JsonTextReader(stringReader);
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

        return d.Deserialize<JObject>(rdr);
    }

    public static JObject Deserialize(FileSource filePath)
    {
        var json = File.ReadAllText(filePath.Path);
        return Deserialize(new TextSource(json));
    }

    public static JObject Deserialize(WebSource url)
    {
        HttpClient httpClient = url.ProvidedHttpClient ?? new HttpClient();
        string data = httpClient.GetStringAsync(url.Url).GetAwaiter().GetResult();
        return Deserialize(new TextSource(data));
    }
}

public abstract class SourceBase
{
    public OnDemandEnumerator EnumeratorDelegate { get; set; }
    public JsonDataSourceType DataSourceType { get; set; }
    
    protected SourceBase(OnDemandEnumerator enumerator)
    {
        EnumeratorDelegate = enumerator;
    }
}

/// <summary>
/// Use this when providing a string of json
/// </summary>
public class TextSource : SourceBase
{
    public string Text { get; set; }

    public TextSource(string jsonText): base(TextFileLineEnumerator.AllTextOneChunkEnumerator)
    {
        DataSourceType = JsonDataSourceType.TextFile;
        Text = jsonText;
    }
}

/// <summary>
/// Use this when providiing a path to a json file.
/// </summary>
public class FileSource : SourceBase
{
    public string Path { get; set; }

    public FileSource(string filePath)
    {
        DataSourceType = JsonDataSourceType.TextFile;
        Path = filePath;
    }
}

/// <summary>
/// Use this when providiing a path to a Gz compressed json file.
/// </summary>
public class GzFileSource : SourceBase
{
    public string Path { get; set; }

    public GzFileSource(string filePath)
    {
        DataSourceType = JsonDataSourceType.GzFile;
        Path = filePath;
    }
}

/// <summary>
/// Use this when providing a url to use to fetch the json
/// </summary>
public class WebSource : SourceBase
{
    public string Url { get; set; }
    public HttpClient ProvidedHttpClient { get; set; }
    public WebSource(string url, HttpClient client = null)
    {
        DataSourceType = JsonDataSourceType.WebUrl;
        Url = url;
        ProvidedHttpClient = client;
    }
}
