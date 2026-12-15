using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace Json2Anything.Tools;

/// <summary>
/// Opens the targetPath for reading and returns blocks of text.
/// </summary>
/// <param name="targetPath">The path to the file or whatever to read.</param>
/// <returns>Returns one block of text at a time.</returns>
public delegate IEnumerable<string> SourceEnumerator(string targetPath);

public enum DataSourceType { RawText, TextFile, GzFile, WebUrl }

public static class SourceEnumeration
{
    /// <summary>
    /// Returns the entire string in one chunk.
    /// It only enumerates one time, but it matches the required signature.
    /// </summary>
    public static IEnumerable<string> EagerString(string text)
    {
        yield return text;
    }

    /// <summary>
    /// Returns the text one line at a time.
    /// Since the string is already loaded into memory, the use of this
    /// method might only be know which row is getting processed.
    /// </summary>
    public static IEnumerable<string> LazyString(string text)
    {
        foreach (ReadOnlySpan<char> line in text.EnumerateLines())
        {
            yield return line.ToString();
        }
    }

    /// <summary>
    /// Reads an entire text file and returns all of it at once.
    /// It only enumerates one time, but it matches the required signature.
    /// Good for small to medium size files.
    /// </summary>
    public static IEnumerable<string> EagerFile(string filePath)
    {
        yield return File.ReadAllText(filePath);
    }

    /// <summary>
    /// Reads a text file and returns one line at a time.
    /// Only works with jsonl files or if the json is all in one line.
    /// Formatted json will cause Exceptions when deserializing the text.
    /// </summary>
    public static IEnumerable<string> LazyFile(string filePath)
    {
        using var reader = new StreamReader(filePath);

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Reads a Gzip file and returns all of it at once.
    /// It only enumerates one time, but it matches the required signature.
    /// Think twice before using this method!
    /// Since Gz files are generally large, the use of this method has the
    /// potential to consume much more memory than <see cref="LazyGzFile"/>.
    /// </summary>
    public static IEnumerable<string> EagerGzFile(string filePath)
    {
        using FileStream sourceStream = File.OpenRead(filePath);
        using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(decompressionStream);
        yield return reader.ReadToEnd();
    }

    /// <summary>
    /// Reads a Gzip file and returns one line at a time.
    /// Only works with jsonl.gz files or if the json is all in one line.
    /// Formatted json will cause Exceptions when deserializing the text.
    /// </summary>
    public static IEnumerable<string> LazyGzFile(string filePath)
    {
        using var fileStream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read,
            FileShare.Read, 65536);

        using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzipStream);

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            yield return line;
        }
    }
}

/// <summary>
/// Defines the data source and how to interact with it.
/// </summary>
/// <example>
///     var x = new <see cref="DataSourceInteraction"/><<see cref="DataSourceType"/>>(<see cref="DataSourceType.GzFile"/>)
///     x.Initialize("myFilePath.jsonl.gz", <see cref="SourceEnumeration.LazyGzFile"/>)
/// </example>
public class DataSourceInteraction
{
    public DataSourceType SourceType { get; }
    public string Input { get; protected set; }
    public SourceEnumerator Enumerator { get; private set; }
    public Dictionary<string, object> ExtraPackage { get; set; }
    public DataSourceInteraction(DataSourceType sourceType, string input, SourceEnumerator enumerator)
    {
        SourceType = sourceType;
        Input = input;
        Enumerator = enumerator;
    }

    /// <summary>
    /// This method is called by <see cref="TableModelManager"/> to provide
    /// the ability of the derrived class to perform work before the 
    /// <see cref="DataSourceInteraction.Input"/> property is accessed 
    /// by the <see cref="DataSourceInteraction.Enumerator"/>.
    /// </summary>
    /// <example>The derrived class may need to download something before enumerating.
    /// It is a way to put off work until needed.</example>
    public virtual void EnsureInput() { }
}

public class WebDataSourceInteraction : DataSourceInteraction
{
    public WebDataSourceInteraction(string url, SourceEnumerator enumerator, HttpClient client) : base(DataSourceType.WebUrl, null, enumerator)
    {
        ExtraPackage.Add("URL", url);

        if (client == null)
            ExtraPackage.Add("Client", new HttpClient());
        else
            ExtraPackage.Add("Client", client);
    }

    public HttpClient Client
    {
        get
        {
            return (HttpClient)ExtraPackage["Client"];
        }
    }

    public override void EnsureInput()
    {
        HttpClient client = (HttpClient)ExtraPackage["HttpClient"];
        Input = client.GetStringAsync((string)ExtraPackage["URL"]).GetAwaiter().GetResult();
    }

}
