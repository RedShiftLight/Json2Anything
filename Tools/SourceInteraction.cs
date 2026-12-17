using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

/// <summary>
/// Defines the types of data sources.
/// Custom ones can be added by developers.
/// This is simpler than Smart Enum (Enumeration Class) pattern,
/// but doesn't protect againt clashes with the name or value
/// when developers add more.
/// </summary>
public record DataSourceType(string Name, int Value)
{
    public static DataSourceType RawText { get; } = new(nameof(RawText), 1);
    public static DataSourceType TextFile { get; } = new(nameof(TextFile), 2);
    public static DataSourceType GzFile { get; } = new(nameof(GzFile), 3);
    public static DataSourceType WebUrl { get; } = new(nameof(WebUrl), 4);

    public override string ToString() => Name;
}

/// <summary>
/// Defines the data source and how to interact with it.
/// </summary>
/// <example>
///     var x = new <see cref="BaseDataSourceInteraction"/><<see cref="DataSourceType"/>>(<see cref="DataSourceType.GzFile"/>)
///     x.Initialize("myFilePath.jsonl.gz", <see cref="SourceEnumeration.LazyGzFile"/>)
/// </example>
public class BaseDataSourceInteraction
{
    public DataSourceType SourceType { get; }
    public string Input { get; protected set; }
    public SourceEnumerator Enumerator { get; private set; }
    public AsyncSourceEnumerator EnumeratorAsync { get; private set; }
    public Dictionary<string, object> ExtraPackage { get; set; }

    private BaseDataSourceInteraction(DataSourceType sourceType, string input)
    {
        SourceType = sourceType;
        Input = input;
        ExtraPackage = new Dictionary<string, object>();
    }

    public BaseDataSourceInteraction(DataSourceType sourceType, string input, SourceEnumerator enumerator)
        : this(sourceType, input)
    {
        Enumerator = enumerator;
    }

    public BaseDataSourceInteraction(DataSourceType sourceType, string input, AsyncSourceEnumerator enumerator)
        : this(sourceType, input)
    {
        EnumeratorAsync = enumerator;
    }

    /// <summary>
    /// This method is called by <see cref="TableModelManager"/> to provide
    /// the ability of the derrived class to perform work before the 
    /// <see cref="BaseDataSourceInteraction.Input"/> property is accessed 
    /// by the <see cref="BaseDataSourceInteraction.Enumerator"/>.
    /// </summary>
    /// <example>The derrived class may need to download something before enumerating.
    /// It is a way to put off work until needed.</example>
    public virtual void EnsureInput() { }
    public virtual Task EnsureInputAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>
/// Implemented just so the SourceInteractionConverter could have methods
/// to Decompress a Gzip file into a string or an uncompressed file.
/// </summary>
public class GzSourceInteraction : BaseDataSourceInteraction
{
    public GzSourceInteraction(string input, SourceEnumerator enumerator)
        : base(DataSourceType.GzFile, input, enumerator) { }
    public GzSourceInteraction(string input, AsyncSourceEnumerator enumerator)
        : base(DataSourceType.GzFile, input, enumerator) { }
}

/// <summary>
/// Holds properties required for interaction with a url.
/// </summary>
public class WebDataSourceInteraction : BaseDataSourceInteraction
{
    public WebDataSourceInteraction(string url, SourceEnumerator enumerator, HttpClient httpClient)
        : base(DataSourceType.WebUrl, null, enumerator)
    {
        ExtraPackage.Add("Url", url);

        if (httpClient == null)
            ExtraPackage.Add("HttpClient", new HttpClient());
        else
            ExtraPackage.Add("HttpClient", httpClient);
    }

    public WebDataSourceInteraction(string url, AsyncSourceEnumerator enumerator, HttpClient httpClient)
    : base(DataSourceType.WebUrl, null, enumerator)
    {
        ExtraPackage.Add("Url", url);

        if (httpClient == null)
            ExtraPackage.Add("HttpClient", new HttpClient());
        else
            ExtraPackage.Add("HttpClient", httpClient);
    }

    public string Url { get { return (string)ExtraPackage["Url"]; } }
    public HttpClient HttpClient { get { return (HttpClient)ExtraPackage["HttpClient"]; } }

    public override void EnsureInput()
    {
        Input = HttpClient.GetStringAsync(Url).GetAwaiter().GetResult();
    }
    public override async Task EnsureInputAsync(CancellationToken cancellationToken = default)
    {
        Input = await HttpClient.GetStringAsync(Url, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>
/// Holds properties required for interaction with a url.
/// Uses the <see cref="DataNodePath"/> to only extract the objects inside
/// the given path.
/// Ex: "Response.Payload.Data" -> Data contains an array of something
/// </summary>
public class MTGListWebExtractDSInteraction : WebDataSourceInteraction
{
    /// <summary>
    /// Downloads an MTG "List" from the web which has a structure like:
    /// {"object":"list","has_more":false,"data":[{...},{...}]}. 
    /// It reads the text, extracts the array found at the "data" node 
    /// and stores it as lines of text <see cref="BaseDataSourceInteraction.Input"/>.
    /// </summary>
    public MTGListWebExtractDSInteraction(string url, SourceEnumerator enumerator, HttpClient httpClient)
        : base(url, enumerator, httpClient)
    {
        ExtraPackage.Add("Url", url);
        ExtraPackage.Add("DataNodePath", "data");

        if (httpClient == null)
            ExtraPackage.Add("HttpClient", new HttpClient());
        else
            ExtraPackage.Add("HttpClient", httpClient);
    }

    public MTGListWebExtractDSInteraction(string url, AsyncSourceEnumerator enumerator, HttpClient httpClient) :
        base(url, enumerator, httpClient)
    {
        ExtraPackage.Add("Url", url);
        ExtraPackage.Add("DataNodePath", "data");

        if (httpClient == null)
            ExtraPackage.Add("HttpClient", new HttpClient());
        else
            ExtraPackage.Add("HttpClient", httpClient);
    }

    public string DataNodePath { get { return (string)ExtraPackage["DataNodePath"]; } }

    public override void EnsureInput()
    {
        string tmp = HttpClient.GetStringAsync(Url).GetAwaiter().GetResult();
        List<string> items = JsonMiscStuff.GetArrayElementsAsJsonStringsFromText(tmp, DataNodePath);
        Input = string.Join("\r\n", items);
    }

    public override async Task EnsureInputAsync(CancellationToken cancellationToken = default)
    {
        string tmp = await HttpClient.GetStringAsync(Url, cancellationToken).ConfigureAwait(false);
        List<string> items = JsonMiscStuff.GetArrayElementsAsJsonStringsFromText(tmp, DataNodePath);
        Input = string.Join("\r\n", items);
    }
}

/// <summary>
/// Opens an MTG "List" file which has a structure like:
/// {"object":"list","has_more":false,"data":[{...},{...}]}. It opens the file, 
/// reads the entire file into memory, extracts the array found at the "data" 
/// node and stores it as lines of text <see cref="BaseDataSourceInteraction.Input"/>.
/// </summary>
public class MTGListFileExtractDSInteraction : BaseDataSourceInteraction
{
    public static MTGListFileExtractDSInteraction Instance(string filePath)
    {
        return new MTGListFileExtractDSInteraction(filePath, SourceEnumeration.LazyString);
    }
    public static MTGListFileExtractDSInteraction InstanceAsync(string filePath)
    {
        return new MTGListFileExtractDSInteraction(filePath, SourceEnumeration.LazyStringAsync);
    }

    private MTGListFileExtractDSInteraction(string filePath, SourceEnumerator enumerator)
        : base(DataSourceType.RawText, null, enumerator)
    {
        ExtraPackage.Add("FilePath", filePath);
        ExtraPackage.Add("DataNodePath", "data");
    }

    private MTGListFileExtractDSInteraction(string filePath, AsyncSourceEnumerator enumerator)
        : base(DataSourceType.RawText, null, enumerator)
    {
        ExtraPackage.Add("FilePath", filePath);
        ExtraPackage.Add("DataNodePath", "data");
    }

    public string FilePath { get { return (string)ExtraPackage["FilePath"]; } }
    public string DataNodePath { get { return (string)ExtraPackage["DataNodePath"]; } }

    public override void EnsureInput()
    {
        string tmp = File.ReadAllText(FilePath);
        List<string> items = JsonMiscStuff.GetArrayElementsAsJsonStringsFromText(tmp, DataNodePath);
        Input = string.Join("\r\n", items);
    }

    public override async Task EnsureInputAsync(CancellationToken cancellationToken = default)
    {
        string tmp = await File.ReadAllTextAsync(FilePath, cancellationToken).ConfigureAwait(false);
        List<string> items = JsonMiscStuff.GetArrayElementsAsJsonStringsFromText(tmp, DataNodePath);
        Input = string.Join("\r\n", items);
    }
}