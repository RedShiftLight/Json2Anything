using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Json2Anything.Tools;

/// <summary>
/// Opens the <see cref="targetPath"/> for reading and returns blocks of text.
/// </summary>
/// <param name="targetPath">The path to the file or whatever to read.</param>
/// <returns>Returns one block of text at a time.</returns>
public delegate IEnumerable<string> OnDemandEnumerator(string targetPath);

public static class TextFileLineEnumerator
{
    /// <summary>
    /// Returns <see cref="ReadAllTextInOneChunk"/>.
    /// Reads an entire text file and returns all of it at once.
    /// Doesn't actually enumerate anything, but it matches the required signature.
    /// </summary>
    public static OnDemandEnumerator AllTextOneChunkEnumerator { get { return TextFileLineEnumerator.ReadAllTextInOneChunk; } }

    /// <summary>
    /// Returns <see cref="EnumerateTextFileLines"/>.
    /// Reads a text file and returns one line at a time.
    /// </summary>
    public static OnDemandEnumerator TextLineEnumerator { get { return TextFileLineEnumerator.EnumerateTextFileLines; } }

    /// <summary>
    /// Returns <see cref="EnumerateGzTextFileLines"/>.
    /// Reads a Gzip file and returns one line at a time.
    /// </summary>
    public static OnDemandEnumerator GzTextFileEnumerator { get { return TextFileLineEnumerator.EnumerateGzTextFileLines; } }

    /// <summary>
    /// Reads an entire text file and returns all of it at once.
    /// Doesn't actually enumerate anything, but it matches the required signature.
    /// </summary>
    public static IEnumerable<string> ReadAllTextInOneChunk(string filePath)
    {
        yield return File.ReadAllText(filePath);
    }

    /// <summary>
    /// Reads a text file and returns one line at a time.
    /// </summary>
    public static IEnumerable<string> EnumerateTextFileLines(string filePath)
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
    public static IEnumerable<string> EnumerateGzTextFileLines(string filePath)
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
