using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

/// <summary>
/// Opens the targetPath for reading and returns blocks of text.
/// </summary>
/// <param name="targetPath">The path to the file or whatever to read.</param>
/// <returns>Returns one block of text at a time.</returns>
public delegate IEnumerable<string> SourceEnumerator(string targetPath);

/// <summary>
/// Asynchronously opens the targetPath for reading and returns blocks of text.
/// </summary>
/// <param name="targetPath">The path to the file or whatever to read.</param>
/// <param name="cancellationToken">Optional token to cancel enumeration.</param>
/// <returns>Asynchronously returns one block of text at a time.</returns>
public delegate IAsyncEnumerable<string> AsyncSourceEnumerator(
    string targetPath, CancellationToken cancellationToken = default);

/// <summary>
/// Contains all the methods that match when a <see cref="SourceEnumerator"/> 
/// or <see cref="AsyncSourceEnumerator"/> is needed.
/// </summary>
public static class SourceEnumeration
{
    private static string CheckForBadJson(string text)
    {
        if (text.StartsWith("["))
            return "{\"root\":" + text + "}";
        else
            return text;
    }

    #region Synchronous Methods

    public static IEnumerable<string> EagerString(string text)
    {
        yield return CheckForBadJson(text);
    }

    public static IEnumerable<string> LazyString(string text)
    {
        using var reader = new StringReader(text);
        string line;
        while ((line = reader.ReadLine()) is not null)
        {
            yield return line;
        }
    }

    public static IEnumerable<string> EagerFile(string filePath)
    {
        yield return CheckForBadJson(File.ReadAllText(filePath));
    }

    public static IEnumerable<string> LazyFile(string filePath)
    {
        using var reader = new StreamReader(filePath);

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            yield return line;
        }
    }

    public static IEnumerable<string> EagerGzFile(string filePath)
    {
        using FileStream sourceStream = File.OpenRead(filePath);
        using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(decompressionStream);
        yield return reader.ReadToEnd();
    }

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

    #endregion

    #region Asynchronous Methods

    /// <summary>
    /// Asynchronously returns the entire string in one chunk.
    /// </summary>
    public static async IAsyncEnumerable<string> EagerStringAsync(string text,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        yield return CheckForBadJson(text);
        await Task.CompletedTask;
    }

    /// <summary>
    /// Asynchronously returns the text one line at a time.
    /// </summary>
    public static async IAsyncEnumerable<string> LazyStringAsync(string text,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var reader = new StringReader(text);
        string line;
        while ((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Asynchronously reads an entire text file and returns all of it at once.
    /// </summary>
    public static async IAsyncEnumerable<string> EagerFileAsync(string filePath,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        string content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
        yield return CheckForBadJson(content);
    }

    /// <summary>
    /// Asynchronously reads a text file and returns one line at a time.
    /// </summary>
    public static async IAsyncEnumerable<string> LazyFileAsync(string filePath,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(filePath);

        string line;
        while ((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) != null)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Asynchronously reads a Gzip file and returns all of it at once.
    /// </summary>
    public static async IAsyncEnumerable<string> EagerGzFileAsync(string filePath,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using FileStream sourceStream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read,
            FileShare.Read, 4096, useAsync: true);
        await using GZipStream decompressionStream = new GZipStream(sourceStream, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(decompressionStream);

        string content = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        yield return CheckForBadJson(content);
    }

    /// <summary>
    /// Asynchronously reads a Gzip file and returns one line at a time.
    /// </summary>
    public static async IAsyncEnumerable<string> LazyGzFileAsync(string filePath,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var fileStream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read,
            FileShare.Read, 65536, useAsync: true);

        await using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzipStream);

        string line;
        while ((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) != null)
        {
            yield return line;
        }
    }

    #endregion
}
