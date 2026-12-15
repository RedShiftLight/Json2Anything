using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace Json2Anything.Tools;


/// <summary>
/// Contains multiple avenues to provide the json to be deserialized.
/// </summary>
internal class JsonDeserializer
{
    public static JObject Deserialize(string jsonText)
    {
        StringReader stringReader = null;

        if (jsonText.StartsWith("["))
            //It means the string starts with array and not an object
            //Json must start with an object, so add a fake one so it can be deserialized.
            stringReader = new StringReader("{\"TempRootNode\":" + jsonText + "}");
        else
            stringReader = new StringReader(jsonText);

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
        foreach (string line in SourceEnumeration.GzPagedFile(source.Path))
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
