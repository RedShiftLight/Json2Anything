using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

public static class JsonMiscStuff
{
    /// <summary>
    /// Returns a list of json strings that were found in an array located at the given nodePath.
    /// Each item in the returned list is a json string representing an object from the array.
    /// Unfortunately, the entire file is read into memory, so this is not suitable for very large files.
    /// </summary>
    /// <param name="filePath">The location of the json file to read.</param>
    /// <param name="nodePath">A period (.) delimited string representing the path 
    /// to the array inside the json of the given file.
    /// Ex: "Response.Payload.Data" -> Data contains an array of something</param>
    public static List<string> GetArrayElementsAsJsonStringsFromFile(string filePath, string nodePath)
    {
        string jsonContent = File.ReadAllText(filePath);
        JsonNode currentNode = JsonNode.Parse(jsonContent);

        foreach (string segment in nodePath.Split('.'))
        {
            currentNode = currentNode?[segment];
            if (currentNode is null)
            {
                return new List<string>();
            }
        }

        if (currentNode is JsonArray dataArray)
        {
            return dataArray
                .Select(element => element?.ToJsonString() ?? "null")
                .ToList();
        }

        return new List<string>();
    }

    public static async Task<List<string>> GetArrayElementsAsJsonStringsFromFileAsync(
        string filePath, string nodePath, CancellationToken cancellationToken = default)
    {
        await using FileStream stream = File.OpenRead(filePath);
        JsonNode currentNode = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        foreach (string segment in nodePath.Split('.'))
        {
            currentNode = currentNode?[segment];
            if (currentNode is null)
            {
                return new List<string>();
            }
        }

        if (currentNode is JsonArray dataArray)
        {
            return dataArray
                .Select(element => element?.ToJsonString() ?? "null")
                .ToList();
        }

        return new List<string>();
    }

    public static List<string> GetArrayElementsAsJsonStringsFromText(string text, string nodePath)
    {
        JsonNode currentNode = JsonNode.Parse(text);

        foreach (string segment in nodePath.Split('.'))
        {
            currentNode = currentNode?[segment];
            if (currentNode is null)
            {
                return new List<string>();
            }
        }

        if (currentNode is JsonArray dataArray)
        {
            return dataArray
                .Select(element => element?.ToJsonString() ?? "null")
                .ToList();
        }

        return new List<string>();
    }
}
