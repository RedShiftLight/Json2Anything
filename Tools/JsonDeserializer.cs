using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;

namespace Json2Anything.Tools;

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

        JsonTextReader rdr = new JsonTextReader(stringReader);
        JsonSerializer d = new JsonSerializer();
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

/// <summary>
/// Use this when providing a string of json
/// </summary>
public class TextSource
{
    public string Text { get; set; }

    public TextSource(string jsonText)
    {
        Text = jsonText;
    }
}

/// <summary>
/// Use this when providiing a path to a json file.
/// </summary>
public class FileSource
{
    public string Path { get; set; }

    public FileSource(string filePath)
    {
        Path = filePath;
    }
}

/// <summary>
/// Use this when providing a url to use to fetch the json
/// </summary>
public class WebSource
{
    public string Url { get; set; }
    public HttpClient ProvidedHttpClient { get; set; }
    public WebSource(string url, HttpClient client = null)
    {
        Url = url;
        ProvidedHttpClient = client;
    }
}
