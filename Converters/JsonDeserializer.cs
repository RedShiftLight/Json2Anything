using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;

namespace Json2Sql.Converters;

/// <summary>
/// Contains multiple avenues to provide the json to be deserialized.
/// </summary>
internal class JsonDeserializer
{
    public static IDictionary<string, JToken> Deserialize2(JsonText jsonText)
    {
        StringReader stringReader = null;
        if (jsonText.Text.StartsWith("["))        //It means it is starting with array and not an object
            stringReader = new StringReader("{\"root\":" + jsonText.Text + "}");
        else
            stringReader = new StringReader(jsonText.Text);

        JsonTextReader rdr = new JsonTextReader(stringReader);
        JsonSerializer d = new JsonSerializer();

        return d.Deserialize<IDictionary<string, JToken>>(rdr);
    }

    public static JObject Deserialize(JsonText jsonText)
    {
        StringReader stringReader = null;
        if (jsonText.Text.StartsWith("["))        //It means it is starting with array and not an object
            stringReader = new StringReader("{\"root\":" + jsonText.Text + "}");
        else
            stringReader = new StringReader(jsonText.Text);

        JsonTextReader rdr = new JsonTextReader(stringReader);
        JsonSerializer d = new JsonSerializer();
        return d.Deserialize<JObject>(rdr);
    }

    public static JObject Deserialize(FilePath filePath)
    {
        var json = File.ReadAllText(filePath.Path);
        return Deserialize(new JsonText(json));
    }

    public static JObject Deserialize(Url url)
    {
        HttpClient httpClient = new HttpClient();
        string data = httpClient.GetStringAsync(url.URL).GetAwaiter().GetResult();
        return Deserialize(new JsonText(data));
    }
}

/// <summary>
/// Use this when providiing a path to a json file.
/// </summary>
public class FilePath
{
    public FilePath(string filePath)
    {
        Path = filePath;
    }

    public string Path { get; set; }
}

/// <summary>
/// Use this when providing a string of json
/// </summary>
public class JsonText
{
    public JsonText(string jsonText)
    {
        Text = jsonText;
    }

    public string Text { get; set; }
}

/// <summary>
/// Use this when providing a url to use to fetch the json
/// </summary>
public class Url
{
    public Url(string url)
    {
        URL = url;
    }
    public string URL { get; set; }
}
