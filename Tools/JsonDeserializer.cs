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
    public static JObject Deserialize(TextSource source)
    {
        StringReader stringReader = null;

        if (source.Text.StartsWith("["))
            //It means the file starts with array and not an object
            //Json must start with an object, so add a fake one so it can be deserialized.
            stringReader = new StringReader("{\"TempRootNode\":" + source.Text + "}");
        else
            stringReader = new StringReader(source.Text);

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

    public static JObject Deserialize(FileSource source)
    {
        var json = File.ReadAllText(source.Path);
        return Deserialize(new TextSource(json));
    }

    public static JObject Deserialize(WebSource source)
    {
        HttpClient httpClient = source.HttpClient ?? new HttpClient();
        string data = httpClient.GetStringAsync(source.Url).GetAwaiter().GetResult();
        return Deserialize(new TextSource(data));
    }

    public static IEnumerable<JObject> Deserialize(GzFileSource source)
    {
        var serializer = JsonSerializer.CreateDefault();
        int textBlockCount = 0;
        foreach (string line in TextFileLineEnumerator.EnumerateGzTextFileLines(source.Path))
        {
            textBlockCount++;

            //Don't process empty lines
            if (String.IsNullOrWhiteSpace(line)) continue;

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
                yield return jsonObject;
            }

            if (textBlockCount % 1000 == 0)
            {
                Console.WriteLine($"Processed {textBlockCount} lines of unknown amount");
            }
        }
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
    public static FileSource FileSourcePaged(string filePath)
    {
        return new FileSource(filePath, TextFileLineEnumerator.TextLineEnumerator);
    }

    public static FileSource FileSourceAllInOne(string filePath)
    {
        return new FileSource(filePath, TextFileLineEnumerator.AllTextOneChunkEnumerator);
    }

    public string Path { get; set; }

    private FileSource(string filePath, OnDemandEnumerator enumerator) : base(enumerator)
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

    public GzFileSource(string filePath) : base(TextFileLineEnumerator.GzTextFileEnumerator)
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
    public HttpClient HttpClient { get; set; }
    public WebSource(string url, HttpClient client = null) : base(TextFileLineEnumerator.AllTextOneChunkEnumerator)
    {
        DataSourceType = JsonDataSourceType.WebUrl;
        Url = url;
        HttpClient = client;
    }
}
