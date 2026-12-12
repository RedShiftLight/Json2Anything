using Json2Anything.Managers;
using Json2Anything.Persisters;
using Json2Anything.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;

namespace Json2Anything;

class Program
{
    static Dictionary<string, Exception> _failedTests = new Dictionary<string, Exception>();

    static void Main(string[] args)
    {
        string folderPath = AppContext.BaseDirectory + "SampleJSON\\";
        ISqlPersister sqlPersister = GetSqlPersister(SqlPersisterType.sqlite);
        IFlatDataFilePersister fdfPersister = new FlatDataFilePersister(FlatFileConfig.WindowsDefaultCsv);

        //TestEverySampleFile(folderPath, null, null);
        //TestEverySampleFile(folderPath, sqlPersister, null);
        //TestEverySampleFile(folderPath, null, fdfPersister);
        //TestEverySampleFile(folderPath, sqlPersister, fdfPersister);

        //TestScryfallUrl(sqlPersister, fdfPersister);

        string fileName = string.Empty;
        //fileName = @"ArrayContainsObject.json";
        //fileName = @"ArrayWithHighlyNestedObjects.json"; //1st object is an unnamed array - gets a Temp name so it can be deserialized
        //fileName = @"ArrayWithHighlyNestedObjects2.json"; //1st object has 1 property that is an array
        fileName = @"ArrayWithHighlyNestedObjects3.json"; //1st node of 1st object is an array, then a string property, then another array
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

        string filePath = folderPath + fileName;
        //TestSingleSampleFile(filePath, null, null);
        TestSingleSampleFile(filePath, sqlPersister, null);
        //TestSingleSampleFile(filePath, null, fdfPersister);
        //TestSingleSampleFile(filePath, sqlPersister, fdfPersister);
    }

    static ISqlPersister GetSqlPersister(SqlPersisterType persisterType)
    {
        ISqlPersister persister;

        switch (persisterType)
        {
            case SqlPersisterType.mssql:
                persister = new MsSqlPersister();
                break;
            case SqlPersisterType.oracle:
                persister = new OraclePersister();
                break;
            case SqlPersisterType.mysql:
                persister = new MySqlPersister();
                break;
            case SqlPersisterType.sqlite:
                persister = new SqlitePersister();
                break;
            default:
                throw new Exception($"Invalid ConverterType ({persisterType})");
        }

        return persister;
    }

    static void TestEverySampleFile(string folderPath, ISqlPersister sqlPersister, IFlatDataFilePersister fdfPersister)
    {
        Console.WriteLine($"Testing all files located under: {folderPath}");
        List<string> filePaths = CollectFileNames(folderPath);

        var jsonLoadMmanager = new JsonLoadManager();
        var persisterManager = new PersisterManager();

        foreach (var filePath in filePaths)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    throw new ArgumentOutOfRangeException(nameof(filePath), $"File not found at: {filePath}");
                }

                Console.WriteLine($"Testing File: {filePath}");

                Console.WriteLine("\tGetting JObject...");
                jsonLoadMmanager.Convert2JObject(JsonDataSource.File, filePath);

                Console.WriteLine("\tBuilding Schema...");
                jsonLoadMmanager.Convert2TableModel(jsonLoadMmanager.RootJsonObject, false);

                if (sqlPersister != null)
                {
                    Console.WriteLine("\tConstructing DDL script...");
                    persisterManager.GenerateDdlScript(jsonLoadMmanager.RootTableModel, sqlPersister);

                    Console.WriteLine("\tConstructing insert scripts...");
                    persisterManager.GenerateInsertScript(jsonLoadMmanager.RootTableModel, sqlPersister);
                }

                if (fdfPersister != null)
                {
                    Console.WriteLine("\tConstructing flat data files...");
                    persisterManager.GenerateFlatFileContents(jsonLoadMmanager.RootTableModel, fdfPersister);
                }

                Console.WriteLine("Test File PASSED.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Test File FAILED.");

                if (Path.GetFileNameWithoutExtension(filePath) == "NestedArray")
                    Console.WriteLine("***NestedArray is supposed to fail***");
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

    static void TestScryfallUrl(ISqlPersister sqlPersister, IFlatDataFilePersister fdfPersister)
    {
        HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        httpClient.DefaultRequestHeaders.Add("User-Agent", "Json2AnythingTest");
        httpClient.DefaultRequestHeaders.Add("Accept", "application/json");

        string url = "https://api.scryfall.com/sets";
        var jsonLoadManager = new JsonLoadManager();
        var persisterManager = new PersisterManager();
        WebSource webSource = new WebSource(url, httpClient);

        try
        {
            Console.WriteLine($"Testing Scryfall URL: {url}");
            jsonLoadManager.Convert2JObject(webSource);
            jsonLoadManager.Convert2TableModel(jsonLoadManager.RootJsonObject);

            if (sqlPersister != null)
                persisterManager.GenerateBothSqlScripts(jsonLoadManager.RootTableModel, sqlPersister);

            if (fdfPersister != null)
                persisterManager.GenerateFlatFileContents(jsonLoadManager.RootTableModel, fdfPersister);

            Console.WriteLine("Scryfall URL test PASSED.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Scryfall URL test FAILED.");
            Console.WriteLine(ex);
        }
        Console.WriteLine();
    }

    static void TestSingleSampleFile(string filePath, ISqlPersister sqlPersister, IFlatDataFilePersister fdfPersister)
    {
        if (!File.Exists(filePath))
            throw new ArgumentOutOfRangeException(nameof(filePath), $"File not found at: {filePath}");

        var jsonLoadManager = new JsonLoadManager();
        var persisterManager = new PersisterManager();

        try
        {
            Console.WriteLine($"Testing File: {filePath}");
            jsonLoadManager.Convert2JObject(JsonDataSource.File, filePath);
            jsonLoadManager.Convert2TableModel(jsonLoadManager.RootJsonObject, true);

            if (sqlPersister != null)
            {
                persisterManager.GenerateBothSqlScripts(jsonLoadManager.RootTableModel, sqlPersister);
                Console.WriteLine(persisterManager.DdlScript);
                Console.WriteLine(persisterManager.TableScript);
            }

            if (fdfPersister != null)
            {
                persisterManager.GenerateFlatFileContents(jsonLoadManager.RootTableModel, fdfPersister);
                foreach (var item in persisterManager.FileContent)
                {
                    Console.WriteLine($"TableName: {item.Key}");
                    Console.WriteLine($"{item.Value}");
                }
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

enum SqlPersisterType
{ mssql, oracle, mysql, sqlite }

