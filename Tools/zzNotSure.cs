using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

internal static class zzNotSure
{
    public static void DownloadToFile(string url, HttpClient httpClient, string filePath)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        // ResponseHeadersRead prevents HttpClient from buffering the entire body in memory
        using HttpResponseMessage response = httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        using Stream responseStream = response.Content.ReadAsStream();
        string tempFilePath = Path.GetTempFileName();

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
}
