using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Json2Anything.Tools;

/// <summary>
/// Opens the targetPath for reading and returns blocks of text.
/// </summary>
/// <param name="targetPath">The path to the file or whatever to read.</param>
/// <returns>Returns one block of text at a time.</returns>
public delegate IEnumerable<string> SourceEnumerator(string targetPath);


/// <summary>
/// Contains all the methods that match when a <see cref="SourceEnumerator"/> is needed.
/// </summary>
public static class SourceEnumeration
{
    private static string CheckForBadJson(string text)
    {
        //If the text starts with array, add a fake root object
        //so the deserialize will work.
        if (text.StartsWith("["))
            return "{\"root\":" + text + "}";
        else
            return text;
    }

    /// <summary>
    /// Returns the entire string in one chunk.
    /// It only enumerates one time, but it matches the required signature.
    /// </summary>
    public static IEnumerable<string> EagerString(string text)
    {
        yield return CheckForBadJson(text);
    }

    /// <summary>
    /// Returns the text one line at a time.
    /// Since the string is already loaded into memory, the use of this
    /// method might only be know which row is getting processed.
    /// </summary>
    public static IEnumerable<string> LazyString(string text)
    {
        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Reads an entire text file and returns all of it at once.
    /// It only enumerates one time, but it matches the required signature.
    /// Good for small to medium size files.
    /// </summary>
    public static IEnumerable<string> EagerFile(string filePath)
    {
        yield return CheckForBadJson(File.ReadAllText(filePath));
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






