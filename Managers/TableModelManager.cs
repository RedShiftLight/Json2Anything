using Json2Anything.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Managers;

/// <summary>
/// Manages the loading of the data source, 
/// deserializing it into <see cref="RootJsonObject"/>,
/// and constructing the <see cref="RootTableModel"/>
/// with table structure information.
/// Does not load data rows.
/// </summary>
public class TableModelManager
{
    public bool EnableLogging { get; private set; }
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTableModel { get; private set; }
    public SourceBase SourceBase { get; private set; }

    #region Static methods to save the content to a file
    /// <summary>
    /// Saves the content to a file.
    /// </summary>
    public static void SaveTextToFile(TextSource source, string filePath)
    {
        File.WriteAllText(filePath, source.Text);
    }

    /// <summary>
    /// Downloads the content into a temp file, then renames it to the given <see cref="filePath"/>.
    /// If an Exception is thrown, the existing file at that path is untouched.
    /// </summary>
    public static void DownloadToFile(WebSource source, string filePath)
    {
        string tempFilePath = Path.GetTempFileName();

        using var request = new HttpRequestMessage(HttpMethod.Get, source.Url);

        // ResponseHeadersRead prevents HttpClient from buffering the entire body in memory
        using HttpResponseMessage response = source.HttpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        using Stream responseStream = response.Content.ReadAsStream();

        try
        {
            using FileStream fileStream = File.Create(tempFilePath);
            responseStream.CopyTo(fileStream);
            File.Move(tempFilePath, filePath);
        }
        catch
        {
            if (File.Exists(tempFilePath))
            {
                try
                {
                    File.Delete(tempFilePath);
                }
                catch
                {
                    // Suppress cleanup errors to preserve the original exception
                }
            }

            throw;
        }
    }

    /// <summary>
    /// Downloads the content into a temp file, then renames it to the given <see cref="filePath"/>.
    /// If an Exception is thrown, the existing file at that path is untouched.
    /// </summary>
    public static async Task DownloadToFileAsync(WebSource source, string filePath, CancellationToken cancellationToken = default)
    {
        // 1. Open the HTTP response stream (headers are read, body is not buffered in memory)
        await using Stream responseStream = await source.HttpClient.GetStreamAsync(source.Url, cancellationToken);
        string tempFilePath = Path.GetTempFileName();

        try
        {
            // 2. Create the destination file and stream the bytes directly to disk
            await using FileStream fileStream = File.Create(tempFilePath);
            await responseStream.CopyToAsync(fileStream, cancellationToken);
            File.Move(tempFilePath, filePath);
        }
        catch
        {
            // Clean up the partial file if the download or write is canceled/fails
            if (File.Exists(tempFilePath))
            {
                try
                {
                    File.Delete(tempFilePath);
                }
                catch
                {
                    // Suppress cleanup errors to preserve the original exception
                }
            }

            throw;
        }
    }

    /// <summary>
    /// Downloads the content into a string.
    /// </summary>
    public static string DownloadToText(WebSource source)
    {
        return source.HttpClient.GetStringAsync(source.Url).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Downloads the content into a string.
    /// </summary>
    public static async Task<string> DownloadToTextAsync(WebSource source, CancellationToken cancellationToken = default)
    {
        return await source.HttpClient.GetStringAsync(source.Url, cancellationToken);
    }

    /// <summary>
    /// Decompress the content to a file.
    /// </summary>
    public static void DecompressGZipToFile(GzFileSource source, string filePath)
    {
        using FileStream sourceStream = File.OpenRead(source.Path);
        using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        using FileStream destinationStream = File.Create(filePath);
        decompressionStream.CopyTo(destinationStream);
    }

    /// <summary>
    /// Decompress the content to a file.
    /// </summary>
    public static async Task DecompressGZipToFileAsync(GzFileSource source, string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            await using FileStream sourceStream = File.OpenRead(source.Path);
            await using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
            await using FileStream destinationStream = File.Create(filePath);
            await decompressionStream.CopyToAsync(destinationStream, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Streams are closed at this point because the try block exited
            if (File.Exists(filePath))
                File.Delete(filePath);

            throw; // Re-throw so the caller knows the operation was canceled
        }
    }

    /// <summary>
    /// Decompress the content into a string.
    /// </summary>
    public static string DecompressGZipToText(GzFileSource source)
    {
        using FileStream sourceStream = File.OpenRead(source.Path);
        using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(decompressionStream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Decompress the content into a string.
    /// </summary>
    public static async Task<string> DecompressGZipToText(GzFileSource source, CancellationToken cancellationToken = default)
    {
        await using FileStream sourceStream = File.OpenRead(source.Path);
        await using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(decompressionStream);
        return await reader.ReadToEndAsync(cancellationToken);
    }
    #endregion

    public TableModelManager(SourceBase source, bool enableLogging = false)
    {
        SourceBase = source;
        EnableLogging = enableLogging;
    }

    public void BuildTableModel()
    {
        //Route based on if the data is paged
        if (SourceBase.IsLazyLoad)
            BuildLazy();
        else
            BuildEager();
    }

    /// <summary>
    /// Performs the work in two seperate stages.
    /// First, reads the input data source in one chunk and populates <see cref="RootJsonObject"/>. 
    /// Second, populates <see cref="RootTableModel"/> based off the data rows found in <see cref="RootJsonObject"/>.
    /// </summary>
    private void BuildEager()
    {
        //Get the text
        string jsonText = null;
        switch (SourceBase.DataSourceType)
        {
            case DataSourceType.RawText:
                jsonText = ((TextSource)SourceBase).Text;
                break;
            case DataSourceType.TextFile:
                jsonText = File.ReadAllText(((FileSource)SourceBase).Path);
                break;
            case DataSourceType.GzFile:
                GzFileSource gzSrc = (GzFileSource)SourceBase;
                jsonText = DecompressGZipToText(gzSrc);
                break;
            case DataSourceType.WebUrl:
                WebSource webSrc = (WebSource)SourceBase;
                jsonText = DownloadToText(webSrc);
                break;
            default:
                throw new Exception($"Unknown DataSourceType [{SourceBase.DataSourceType}]");
        }

        //Convert into the TableModel
        try
        {
            RootJsonObject = JsonDeserializer.Deserialize(jsonText);
            TableModeler tm = new TableModeler(EnableLogging);
            RootTableModel = tm.Parse(RootJsonObject);
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to construct the TableModel structure.", ex);
        }
    }

    /// <summary>
    /// Performs the work as each line of the data source is enumerated.
    /// For each line, 
    /// 1. Deserializes the text into a JObject.
    /// 2. Constructs a temporary <see cref="TableModel"/> for the line of data.
    /// 3. Merges the table structure of the temporary <see cref="TableModel"/> 
    /// into <see cref="RootTableModel"/>.
    /// </summary>
    private void BuildLazy()
    {
        //Get the NewtonSoft JsonSerializer
        var serializer = JsonSerializer.CreateDefault();

        //Prime the TableModeler
        TableModeler tm = new TableModeler(EnableLogging);

        //Get the file path or the json text
        string data = null;
        switch (SourceBase.DataSourceType)
        {
            case DataSourceType.RawText:
                data = ((TextSource)SourceBase).Text;
                break;
            case DataSourceType.TextFile:
                data = ((FileSource)SourceBase).Path;
                break;
            case DataSourceType.GzFile:
                data = ((GzFileSource)SourceBase).Path;
                break;
            case DataSourceType.WebUrl:
                WebSource webSrc = (WebSource)SourceBase;
                data = DownloadToText(webSrc);
                break;
            default:
                throw new Exception($"Unknown DataSourceType [{SourceBase.DataSourceType}]");
        }

        //Loop through the data (be it a file or text)
        int cnt = 0;
        foreach (var line in SourceBase.EnumeratorDelegate(data))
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
                    var model = tm.Parse(jsonObject);
                    if (RootTableModel == null)
                        RootTableModel = model;
                    else
                        RootTableModel.AbsorbModelStructure(model);
                }
                catch (Exception ex)
                {
                    throw new Exception($"Unable to convert row# {cnt} into a table structure.", ex);
                }
            }

            if (cnt % 1000 == 0)
            {
                Console.WriteLine($"Processed {cnt} lines of unknown amount");
            }
        }
    }
}
