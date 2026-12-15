using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
    /*  I may not need these properties
    /// <summary>
    /// Returns <see cref="OneChunkString"/>.
    /// Reads the entire text all at once.
    /// Doesn't actually enumerate anything, but it matches the required signature.
    /// </summary>
    public static SourceEnumerator OneChunkStringEnumerator { get { return SourceEnumeration.OneChunkString; } }

    /// <summary>
    /// Returns <see cref="PagedString"/>.
    /// Reads each line of the text and returns one line at a time.
    /// </summary>
    public static SourceEnumerator PagedStringEnumerator { get { return SourceEnumeration.PagedString; } }

    /// <summary>
    /// Returns <see cref="OneChunkFile"/>.
    /// Reads an entire text file and returns all of it at once.
    /// Doesn't actually enumerate anything, but it matches the required signature.
    /// </summary>
    public static SourceEnumerator OneChunkFileEnumerator { get { return SourceEnumeration.OneChunkFile; } }

    /// <summary>
    /// Returns <see cref="PagedFile"/>.
    /// Reads a text file and returns one line at a time.
    /// </summary>
    public static SourceEnumerator PagedFileEnumerator { get { return SourceEnumeration.PagedFile; } }

    /// <summary>
    /// Returns <see cref="GzPagedFile"/>.
    /// Reads a Gzip file and returns one line at a time.
    /// </summary>
    public static SourceEnumerator GzPagedFileEnumerator { get { return SourceEnumeration.GzPagedFile; } }
    */

    /// <summary>
    /// Returns the entire string in one chunk.
    /// Doesn't actually enumerate anything, but it matches the required signature.
    /// </summary>
    public static IEnumerable<string> OneChunkString(string text)
    {
        yield return text;
    }

    /// <summary>
    /// Returns the text one line at a time.
    /// </summary>
    public static IEnumerable<string> PagedString(string text)
    {
        foreach (ReadOnlySpan<char> line in text.EnumerateLines())
        {
            yield return line.ToString();
        }
    }

    /// <summary>
    /// Reads an entire text file and returns all of it at once.
    /// Doesn't actually enumerate anything, but it matches the required signature.
    /// </summary>
    public static IEnumerable<string> OneChunkFile(string filePath)
    {
        yield return File.ReadAllText(filePath);
    }

    /// <summary>
    /// Reads a text file and returns one line at a time.
    /// </summary>
    public static IEnumerable<string> PagedFile(string filePath)
    {
        using var reader = new StreamReader(filePath);

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Reads a Gzip file and returns one line at a time.
    /// </summary>
    public static IEnumerable<string> GzPagedFile(string filePath)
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

#region Data Sources
public abstract class SourceBase
{
    public SourceEnumerator EnumeratorDelegate { get; set; }
    public DataSourceType DataSourceType { get; set; }
    
    /// <summary>
    /// Indicates if the <see cref="EnumeratorDelegate"/>
    /// performs lazy loading (line by line)
    /// or eager loadiing (all at once).
    /// </summary>
    public bool IsLazyLoad { get; set; }

    protected SourceBase(SourceEnumerator enumerator, bool isLazyLoad)
    {
        EnumeratorDelegate = enumerator;
        IsLazyLoad = isLazyLoad;
    }
}

/// <summary>
/// Use this when providing a string of json
/// </summary>
public class TextSource : SourceBase
{
    public static TextSource Paged(string filePath)
    {
        return new TextSource(filePath, SourceEnumeration.PagedString, true);
    }

    public static TextSource OneChunk(string filePath)
    {
        return new TextSource(filePath, SourceEnumeration.OneChunkString, false);
    }

    public string Text { get; set; }

    private TextSource(string jsonText, SourceEnumerator enumerator, bool isLazyLoad) : base(enumerator, isLazyLoad)
    {
        DataSourceType = DataSourceType.TextFile;
        Text = jsonText;
    }
}

/// <summary>
/// Use this when providiing a path to a json file.
/// </summary>
public class FileSource : SourceBase
{
    public static FileSource Paged(string filePath)
    {
        return new FileSource(filePath, SourceEnumeration.PagedFile, true);
    }

    public static FileSource OneChunk(string filePath)
    {
        return new FileSource(filePath, SourceEnumeration.OneChunkFile, false);
    }

    public string Path { get; set; }

    private FileSource(string filePath, SourceEnumerator enumerator, bool isLazyLoad) : base(enumerator, isLazyLoad)
    {
        DataSourceType = DataSourceType.TextFile;
        Path = filePath;
    }
}

/// <summary>
/// Use this when providiing a path to a Gz compressed json file.
/// </summary>
public class GzFileSource : SourceBase
{
    public static GzFileSource GzPaged(string filePath)
    {
        return new GzFileSource(filePath, SourceEnumeration.GzPagedFile, true);
    }

    public static GzFileSource GzOneChunk(string filePath)
    {
        return new GzFileSource(filePath, SourceEnumeration.OneChunkFile, false);
    }

    public string Path { get; set; }

    private GzFileSource(string filePath, SourceEnumerator enumerator, bool isLazyLoad) : base(enumerator, isLazyLoad)
    {
        DataSourceType = DataSourceType.GzFile;
        Path = filePath;
    }
}

/// <summary>
/// Use this when providing a url to use to fetch the json
/// </summary>
public class WebSource : SourceBase
{
    public static WebSource Paged(string filePath)
    {
        return new WebSource(filePath, SourceEnumeration.PagedFile, true);
    }

    public static WebSource OneChunk(string filePath)
    {
        return new WebSource(filePath, SourceEnumeration.OneChunkFile, false);
    }

    public string Url { get; set; }
    public HttpClient HttpClient { get; set; } = new HttpClient();
    private WebSource(string url, SourceEnumerator enumerator, bool isLazyLoad) : base(enumerator, isLazyLoad)
    {
        DataSourceType = DataSourceType.WebUrl;
        Url = url;
    }
}
#endregion
