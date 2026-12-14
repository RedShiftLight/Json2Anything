using Json2Anything.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Managers;

public class JsonLoadManager
{
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTableModel { get; private set; }

    private SourceBase _sourceBase;

    #region Static methods to save the content to a file
    /// <summary>
    /// Saves the content to a file.
    /// </summary>
    public static FileSource SaveToFile(TextSource source, string filePath)
    {
        File.WriteAllText(filePath, source.JsonText);
        return new FileSource(filePath);
    }

    /// <summary>
    /// Downloads the content into a temp file, then renames it to the given <see cref="filePath"/>.
    /// If an Exception is thrown, the existing file at that path is untouched.
    /// </summary>
    public static FileSource DownloadToFile(WebSource source, string filePath)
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

        return new FileSource(filePath);
    }

    /// <summary>
    /// Downloads the content into a temp file, then renames it to the given <see cref="filePath"/>.
    /// If an Exception is thrown, the existing file at that path is untouched.
    /// </summary>
    public static async Task<FileSource> DownloadToFileAsync(WebSource source, string filePath, CancellationToken cancellationToken = default)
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

        return new FileSource(filePath);
    }

    /// <summary>
    /// Decompress the content to a file.
    /// </summary>
    public static FileSource DecompressGZipToFile(GzFileSource source, string filePath)
    {
        using FileStream sourceStream = File.OpenRead(source.FilePath);
        using FileStream destinationStream = File.Create(filePath);
        using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        decompressionStream.CopyTo(destinationStream);
        return new FileSource(filePath);
    }

    /// <summary>
    /// Decompress the content to a file.
    /// </summary>
    public static async Task<FileSource> DecompressGZipToFileAsync(GzFileSource source, string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            await using FileStream sourceStream = File.OpenRead(source.FilePath);
            await using FileStream destinationStream = File.Create(filePath);
            await using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
            await decompressionStream.CopyToAsync(destinationStream, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Streams are closed at this point because the try block exited
            if (File.Exists(filePath))
                File.Delete(filePath);

            throw; // Re-throw so the caller knows the operation was canceled
        }

        return new FileSource(filePath);
    }
    #endregion

    public JsonLoadManager(SourceBase source)
    {
        _sourceBase = source;
    }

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

    public void Convert2JObject()
    {
        try
        {
            ClearAllData();
            JObject tmp = null;
            switch (_sourceBase.DataSourceType)
            {
                case JsonDataSourceType.RawText:
                    tmp = JsonDeserializer.Deserialize((TextSource)_sourceBase);
                    break;
                case JsonDataSourceType.TextFile:
                    tmp = JsonDeserializer.Deserialize((FileSource)_sourceBase);
                    break;
                case JsonDataSourceType.GzFile:
                    tmp = JsonDeserializer.Deserialize((GzFileSource)_sourceBase);
                    break;
                case JsonDataSourceType.WebUrl:
                    tmp = JsonDeserializer.Deserialize((WebSource)_sourceBase);
                    break;
                default:
                    break;
            }
            RootJsonObject = tmp;
        }
        catch (Exception ex)
        {
            throw new Exception("Unable to deserialize.", ex);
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
    public void ConvertBoth()
    {
        Convert2JObject();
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
}
