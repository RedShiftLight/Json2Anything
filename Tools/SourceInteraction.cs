using System.Collections.Generic;
using System.Net.Http;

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
        ExtraPackage = new Dictionary<string, object>();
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

/// <summary>
/// Implemented just so the SourceInteractionConverter could have methods
/// to Decompress a Gzip file into a string or an uncompressed file.
/// </summary>
public class GzSourceInteraction : DataSourceInteraction
{
    public GzSourceInteraction(string input, SourceEnumerator enumerator) : base(DataSourceType.GzFile, input, enumerator)
    {
    }
}

/// <summary>
/// Holds properties required for interaction with a url.
/// </summary>
public class WebDataSourceInteraction : DataSourceInteraction
{
    public WebDataSourceInteraction(string url, SourceEnumerator enumerator, HttpClient httpClient) :
        base(DataSourceType.WebUrl, null, enumerator)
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

}
