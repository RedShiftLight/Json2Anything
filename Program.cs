using Json2Anything.Persisters;
using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;

namespace Json2Anything;

class Program
{
    static Dictionary<string, Exception> _failedTests = new Dictionary<string, Exception>();
    static bool _enableLogging = false;
    static void Main(string[] args)
    {
        string rootFolderPath = AppContext.BaseDirectory + "SampleJSON\\";
        IPersister sqlPersister = GetPersister(PersisterType.Sqlite);
        IPersister fdfPersister = new FlatFilePersister(FlatFileConfig.WindowsDefaultCsv);

        //TestEverySampleFile(rootFolderPath, null, null);
        //TestEverySampleFile(rootFolderPath, sqlPersister, null);
        //TestEverySampleFile(rootFolderPath, null, fdfPersister);
        //TestEverySampleFile(rootFolderPath, sqlPersister, fdfPersister);
        //return;

        //TestScryfallUrl(sqlPersister, fdfPersister, "https://api.scryfall.com/sets");

        string tempFileName = Path.GetTempFileName();
        Download the url into tempFileName
        //TestScryfallUrl(sqlPersister, fdfPersister, "https://api.scryfall.com/sets", tempFileName);
        TestScryfallFileList(sqlPersister, fdfPersister, tempFileName);
        //File.Delete(tempFileName);
        //return;

        string fileName = string.Empty;
        fileName = @"ArrayContainsObject.json";
        //fileName = @"ArrayWithHighlyNestedObjects.json"; //1st object is an unnamed array - gets a Temp name so it can be deserialized
        //fileName = @"ArrayWithHighlyNestedObjects2.json"; //1st object has 1 property that is an array
        //fileName = @"ArrayWithHighlyNestedObjects3.json"; //1st node of 1st object is an array, then a string property, then another array
        //fileName = @"ArrayWithHighlyNestedObjects4.json"; //Every property on first node is an array
        //fileName = @"Menu.json";
        //fileName = @"MultipleRootObjects.json"; //No exception, but fails to load all the objects. Gets only the 1st.
        //fileName = @"NestedObject.json";
        //fileName = @"NestedArray.json"; // supposed to throw an exception from ModelManager
        //fileName = @"NestedStructures.json";
        //fileName = @"PathConstructor.json";
        //fileName = @"sales.json";
        //fileName = @"SimpleArray.json";
        //fileName = @"SubPathConstructor.json";
        //fileName = @"widget.json";
        //fileName = @"ScryfallSamples\10k.jsonl.gz";
        //fileName = @"ScryfallSamples\Manifest.json";
        //fileName = @"ScryfallSamples\MtgCard-10.jsonl";
        //fileName = @"ScryfallSamples\MtgCard-DoubleFace.json";
        //fileName = @"ScryfallSamples\MtgCard-SingleFace.json";
        //fileName = @"ScryfallSamples\SetList-Flat.json";
        //fileName = @"ScryfallSamples\SetList-Formatted.json";

        string filePath = rootFolderPath + fileName;

        TestSingleSampleFile(filePath, null, null);
        //TestSingleSampleFile(filePath, sqlPersister, null);
        //TestSingleSampleFile(filePath, null, fdfPersister);
        //TestSingleSampleFile(filePath, sqlPersister, fdfPersister);
    }

    static IPersister GetPersister(PersisterType persisterType)
    {
        IPersister persister;

        switch (persisterType)
        {
            case PersisterType.MsSql:
                persister = new MsSqlPersister();
                break;
            case PersisterType.Oracle:
                persister = new OraclePersister();
                break;
            case PersisterType.MySql:
                persister = new MySqlPersister();
                break;
            case PersisterType.Sqlite:
                persister = new SqlitePersister();
                break;
            case PersisterType.FlatFile:
                persister = new FlatFilePersister();
                break;
            default:
                throw new Exception($"Invalid PersisterType ({persisterType})");
        }

        return persister;
    }

    static void TestEverySampleFile(string folderPath, IPersister sqlPersister, IPersister fdfPersister)
    {
        Console.WriteLine($"Testing all files located under: {folderPath}");
        List<string> filePaths = CollectFileNames(folderPath);

        foreach (var filePath in filePaths)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    throw new ArgumentOutOfRangeException(nameof(filePath), $"File not found at: {filePath}");
                }

                Console.WriteLine($"Testing File: {filePath}");
                TableModelManager modelManager = GetTableModelManager(filePath);

                Console.WriteLine("\tDeserializing data and constructing TableModel...");
                modelManager.LoadStructure();

                if (sqlPersister != null)
                {
                    sqlPersister.ModelManager = modelManager;

                    Console.WriteLine("\tConstructing table structure...");
                    sqlPersister.OutputStructures();

                    Console.WriteLine("\tConstructing table content...");
                    sqlPersister.OutputContents();
                }

                if (fdfPersister != null)
                {
                    fdfPersister.ModelManager = modelManager;

                    Console.WriteLine("\tConstructing table structure...");
                    fdfPersister.OutputStructures();

                    Console.WriteLine("\tConstructing table content...");
                    fdfPersister.OutputContents();
                }

                Console.WriteLine("Test File - No Exceptions.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Test File FAILED.");

                if (Path.GetFileName(filePath) == "NestedArray.json")
                    Console.WriteLine("***NestedArray.json is supposed to fail***");
                else
                    _failedTests.Add(filePath, ex);
            }

            Console.WriteLine();
        }


        Console.WriteLine();
        Console.WriteLine();
        if (_failedTests.Any())
        {
            Console.WriteLine($"-------------------------FAILURE SUMMARY: Got {_failedTests.Count} Exceptions--------------------------");
            foreach (var item in _failedTests)
            {
                Console.WriteLine($"Failed: {item.Key}");
                Console.WriteLine(item.Value);
                Console.WriteLine("=========");
                Console.WriteLine();
            }
        }
        else
        {
            Console.WriteLine("----------------------EVERYTHING PASSED: No Exceptions-----------------------");
        }
    }

    static void TestSingleSampleFile(string filePath, IPersister sqlPersister, IPersister fdfPersister)
    {
        if (!File.Exists(filePath))
            throw new ArgumentOutOfRangeException(nameof(filePath), $"File not found at: {filePath}");

        TableModelManager modelManager = GetTableModelManager(filePath, _enableLogging);

        try
        {
            Console.WriteLine($"Testing File: {filePath}");
            modelManager.LoadStructure();

            if (sqlPersister != null)
            {
                sqlPersister.ModelManager = modelManager;

                sqlPersister.OutputStructures();
                ShowOutput(sqlPersister.StructuresOutput);

                sqlPersister.OutputContents();
                ShowOutput(sqlPersister.ContentsOutput);
            }

            if (fdfPersister != null)
            {
                fdfPersister.ModelManager = modelManager;

                fdfPersister.OutputStructures();
                ShowOutput(sqlPersister.StructuresOutput);

                fdfPersister.OutputContents();
                ShowOutput(fdfPersister.ContentsOutput);
            }

            Console.WriteLine("SingleFile test - No Exceptions.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("SingleFile test FAILED.");
            Console.WriteLine(ex);
        }
        Console.WriteLine();
    }

    static void TestScryfallUrl(IPersister sqlPersister, IPersister fdfPersister, string url)
    {
        Run it 2 times: 1st as a stream to text, 2nd as a file download and FileReader

        HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        httpClient.DefaultRequestHeaders.Add("User-Agent", "Json2AnythingTest");
        httpClient.DefaultRequestHeaders.Add("Accept", "application/json");

        TableModelManager modelManager = null;
        if (string.IsNullOrEmpty(saveToFilePath))
        {
            var wdsi = new WebDataSourceInteraction(url, SourceEnumeration.EagerString, httpClient);
            modelManager = new TableModelManager(wdsi, _enableLogging);
        }
        else
        {
            SourceInteractionConverter.DownloadToFile(url, httpClient, saveToFilePath);
            var dsi = new DataSourceInteraction(DataSourceType.TextFile, saveToFilePath, SourceEnumeration.EagerFile);
            modelManager = new TableModelManager(dsi, _enableLogging);
        }

        try
        {
            Console.WriteLine($"Testing Scryfall URL: {url}");
            modelManager.LoadStructure();

            if (sqlPersister != null)
            {
                sqlPersister.ModelManager = modelManager;

                sqlPersister.OutputStructures();
                ShowOutput(sqlPersister.StructuresOutput);

                sqlPersister.OutputContents();
                ShowOutput(sqlPersister.ContentsOutput);
            }

            if (fdfPersister != null)
            {
                fdfPersister.ModelManager = modelManager;

                fdfPersister.OutputStructures();
                ShowOutput(fdfPersister.StructuresOutput);

                fdfPersister.OutputContents();
                ShowOutput(fdfPersister.ContentsOutput);
            }

            Console.WriteLine("Scryfall URL test - No Exceptions.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Scryfall URL test FAILED.");
            Console.WriteLine(ex);
        }

        Console.WriteLine();
    }

    static TableModelManager GetTableModelManager(string filePath, bool enableLogging = false)
    {
        TableModelManager modelManager = null;
        var x = new DataSourceInteraction(DataSourceType.GzFile, filePath, SourceEnumeration.LazyGzFile);
        var y = new DataSourceInteraction(DataSourceType.TextFile, filePath, SourceEnumeration.LazyFile);
        var z = new DataSourceInteraction(DataSourceType.TextFile, filePath, SourceEnumeration.EagerFile);

        if (Path.GetFileName(filePath).ToLower().EndsWith(".jsonl.gz"))
            modelManager = new TableModelManager(x, enableLogging);
        else if (Path.GetFileName(filePath).ToLower().EndsWith(".jsonl"))
            modelManager = new TableModelManager(y, enableLogging);
        else
            modelManager = new TableModelManager(z, enableLogging);

        return modelManager;
    }

    private static void ShowOutput(Dictionary<string, StringBuilder> outputData)
    {
        foreach (var kvp in outputData)
        {
            Console.WriteLine(kvp.Value);
        }
    }

    static List<string> CollectFileNames(string folderPath)
    {
        List<string> filePaths = new List<string>();

        string[] filesWithExtension = Directory.GetFiles(folderPath, $"*.json", SearchOption.AllDirectories);
        filePaths.AddRange(filesWithExtension);

        string[] filesWithExtension2 = Directory.GetFiles(folderPath, $"*.jsonl", SearchOption.AllDirectories);
        filePaths.AddRange(filesWithExtension2);

        string[] filesWithExtension3 = Directory.GetFiles(folderPath, $"*.jsonl.gz", SearchOption.AllDirectories);
        filePaths.AddRange(filesWithExtension3);

        //Sort and return the list
        filePaths.Sort();
        return filePaths;
    }
}

enum PersisterType
{ MsSql, Oracle, MySql, Sqlite, FlatFile }

