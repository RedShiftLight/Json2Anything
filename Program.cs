using Json2Anything.Managers;
using Json2Anything.Persisters;
using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;

namespace Json2Anything;

class Program
{
    static Dictionary<string, Exception> _failedTests = new Dictionary<string, Exception>();

    static void Main(string[] args)
    {
        string rootFolderPath = AppContext.BaseDirectory + "SampleJSON\\";
        IPersister sqlPersister = GetPersister(PersisterType.Sqlite);
        IPersister fdfPersister = new FlatFilePersister(FlatFileConfig.WindowsDefaultCsv);

        TestEverySampleFile(rootFolderPath, null, null);
        //TestEverySampleFile(rootFolderPath, sqlPersister, null);
        //TestEverySampleFile(rootFolderPath, null, fdfPersister);
        //TestEverySampleFile(rootFolderPath, sqlPersister, fdfPersister);

        string tempFileName = Path.GetTempFileName();
        TestScryfallUrl(sqlPersister, fdfPersister, "https://api.scryfall.com/sets");
        TestScryfallUrl(sqlPersister, fdfPersister, "https://api.scryfall.com/sets", tempFileName);
        File.Delete(tempFileName);

        string fileName = string.Empty;
        //fileName = @"ArrayContainsObject.json";
        //fileName = @"ArrayWithHighlyNestedObjects.json"; //1st object is an unnamed array - gets a Temp name so it can be deserialized
        //fileName = @"ArrayWithHighlyNestedObjects2.json"; //1st object has 1 property that is an array
        //fileName = @"ArrayWithHighlyNestedObjects3.json"; //1st node of 1st object is an array, then a string property, then another array
        //fileName = @"ArrayWithHighlyNestedObjects4.json"; //Every property on first node is an array
        //fileName = @"Menu.json";
        //fileName = @"NestedObject.json";
        //fileName = @"NestedArray.json"; // supposed to throw an exception from JsonLoadManager
        //fileName = @"NestedStructures.json";
        //fileName = @"PathConstructor.json";
        //fileName = @"sales.json";
        //fileName = @"SimpleArray.json";
        //fileName = @"SubPathConstructor.json";
        //fileName = @"widget.json";
        //fileName = @"ScryfallSamples\10k.jsonl.gz";
        //fileName = @"ScryfallSamples\Manifest.json";
        //fileName = @"ScryfallSamples\MtgCard-10.json";
        //fileName = @"ScryfallSamples\MtgCard-DoubleFace.json";
        //fileName = @"ScryfallSamples\MtgCard-SingleFace.json";
        //fileName = @"ScryfallSamples\SetList-Flat.json";
        //fileName = @"ScryfallSamples\SetList-Formatted.json";

        string filePath = rootFolderPath + fileName;

        //TestSingleSampleFile(filePath, null, null);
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

                TableModelManager jsonLoadManager = null;
                if (Path.GetFileName(filePath).ToLower().EndsWith(".jsonl.gz"))
                    jsonLoadManager = new TableModelManager(GzFileSource.GzPaged(filePath));
                else if (Path.GetFileName(filePath).ToLower().EndsWith(".jsonl"))
                    jsonLoadManager = new TableModelManager(FileSource.Paged(filePath));
                else
                    jsonLoadManager = new TableModelManager(TextSource.OneChunk(filePath));

                Console.WriteLine("\tDeserializing data and constructing TableModel...");
                jsonLoadManager.BuildTableModel();

                //I am here - pass in the LoadManager instance so the persister can
                //read the roottablemodel and the enumerator
                //Then i wont need a second method for onDemand
                if (sqlPersister != null)
                {
                    Console.WriteLine("\tConstructing table structure...");
                    sqlPersister.GenerateTableStructures(jsonLoadManager.RootTableModel);

                    Console.WriteLine("\tConstructing table content...");
                    sqlPersister.GeneratePreLoadedTableContents(jsonLoadManager.RootTableModel);
                }

                if (fdfPersister != null)
                {
                    Console.WriteLine("\tConstructing table structure...");
                    fdfPersister.GenerateTableStructures(jsonLoadManager.RootTableModel);

                    Console.WriteLine("\tConstructing table content...");
                    fdfPersister.GenerateOnDemandTableContents(jsonLoadManager.RootTableModel,
                        filePath, jsonLoadManager.SourceBase.EnumeratorDelegate);
                }

                Console.WriteLine("Test File PASSED.");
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

        TableModelManager jsonLoadManager = null;
        if (Path.GetFileName(filePath).ToLower().EndsWith(".jsonl.gz"))
            jsonLoadManager = new TableModelManager(new GzFileSource(filePath));
        else if (Path.GetFileName(filePath).ToLower().EndsWith(".jsonl"))
            jsonLoadManager = new TableModelManager(FileSource.Paged(filePath));
        else
            jsonLoadManager = new TableModelManager(new TextSource(filePath));

        try
        {
            Console.WriteLine($"Testing File: {filePath}");
            jsonLoadManager.Convert2JObject();
            jsonLoadManager.Convert2TableModel(jsonLoadManager.RootJsonObject, true);

            if (sqlPersister != null)
            {
                sqlPersister.GenerateTableStructures(jsonLoadManager.RootTableModel);
                ShowOutput(sqlPersister.TableStructures);

                sqlPersister.GeneratePreLoadedTableContents(jsonLoadManager.RootTableModel);
                ShowOutput(sqlPersister.TableContents);
            }

            if (fdfPersister != null)
            {
                fdfPersister.GenerateTableStructures(jsonLoadManager.RootTableModel);
                ShowOutput(sqlPersister.TableStructures);

                fdfPersister.GenerateOnDemandTableContents(jsonLoadManager.RootTableModel,
                    filePath, jsonLoadManager.SourceBase.EnumeratorDelegate);
                ShowOutput(fdfPersister.TableContents);
            }

            Console.WriteLine("SingleFile test PASSED.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("SingleFile test FAILED.");
            Console.WriteLine(ex);
        }
        Console.WriteLine();
    }

    static void TestScryfallUrl(IPersister sqlPersister, IPersister fdfPersister, string url, string saveToFilePath = null)
    {
        HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        httpClient.DefaultRequestHeaders.Add("User-Agent", "Json2AnythingTest");
        httpClient.DefaultRequestHeaders.Add("Accept", "application/json");

        TableModelManager jsonLoadManager = null;
        if (string.IsNullOrEmpty(saveToFilePath))
            jsonLoadManager = new TableModelManager(new WebSource(url, httpClient));
        else
        {
            WebSource ws = new WebSource(url, httpClient);
            TableModelManager.DownloadToFile(ws, saveToFilePath);
            jsonLoadManager = new TableModelManager(FileSource.OneChunk(saveToFilePath));
        }

        try
        {
            Console.WriteLine($"Testing Scryfall URL: {url}");
            jsonLoadManager.Convert2JObject();
            jsonLoadManager.Convert2TableModel(jsonLoadManager.RootJsonObject);

            if (sqlPersister != null)
            {
                sqlPersister.GenerateTableStructures(jsonLoadManager.RootTableModel);
                ShowOutput(sqlPersister.TableStructures);

                sqlPersister.GeneratePreLoadedTableContents(jsonLoadManager.RootTableModel);
                ShowOutput(sqlPersister.TableContents);
            }

            if (fdfPersister != null)
            {
                fdfPersister.GenerateTableStructures(jsonLoadManager.RootTableModel);
                ShowOutput(fdfPersister.TableStructures);

                fdfPersister.GeneratePreLoadedTableContents(jsonLoadManager.RootTableModel);
                ShowOutput(fdfPersister.TableContents);
            }

            Console.WriteLine("Scryfall URL test PASSED.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Scryfall URL test FAILED.");
            Console.WriteLine(ex);
        }

        Console.WriteLine();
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

        //Sort and return the list
        filePaths.Sort();
        return filePaths;
    }
}

enum PersisterType
{ MsSql, Oracle, MySql, Sqlite, FlatFile }

