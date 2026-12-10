using Json2Sql.Converters;
using Json2Sql.SqlPersister;
using Json2Sql.SqlPersisters;
using Newtonsoft.Json.Linq;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Dynamic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using static System.Net.Mime.MediaTypeNames;

namespace Json2Sql;

class Program
{
    static void Main(string[] args)
    {
        string folderPath = AppContext.BaseDirectory + "SampleJSON\\";
        ISqlPersister persister = GetPersister(Persistertype.sqlite);

        TestSingleSampleFile(folderPath, persister);
        //TestEverySampleFile(folderPath, persister);

        Console.ReadLine();
    }

    static ISqlPersister GetPersister(Persistertype persisterType)
    {
        ISqlPersister persister;

        switch (persisterType)
        {
            case Persistertype.mssql:
                persister = new MsSqlPersister();
                break;
            case Persistertype.oracle:
                persister = new OraclePersister();
                break;
            case Persistertype.mysql:
                persister = new MySqlPersister();
                break;
            case Persistertype.sqlite:
                persister = new SqlitePersister();
                break;
            default:
                throw new Exception($"Invalid ConverterType ({persisterType})");
        }

        return persister;
    }

    static void TestSingleSampleFile(string folderPath, ISqlPersister persister)
    {
        //var fileName = @"ArrayContainsObject.json";
        //var fileName = @"ArrayWithHighlyNestedObjects.json";
        //var fileName = @"manu.json";
        //var fileName = @"NestedObject.json";
        //var fileName = @"NestetStructures.json";
        //var fileName = @"PathConstructor.json";
        var fileName = @"sales.json";
        //var fileName = @"SimpleArray.json";
        //var fileName = @"SubPathConstructor.json";
        //var fileName = @"widget.json";

        var converter = new Converter();

        try
        {
            string fp = folderPath + fileName;
            Console.WriteLine($"Testing File: {fp}");
            converter.DoEverything(JsonDataSource.File, fp, persister);
            Console.WriteLine("Test PASSED.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Test FAILED.");
            Console.WriteLine(ex);
        }
    }

    static void TestEverySampleFile(string folderPath, ISqlPersister persister)
    {
        Console.WriteLine($"Testing all files located under: {folderPath}");
        List<string> fileNames = CollectFileNames(folderPath);

        var converter = new Converter();

        foreach (var fileName in fileNames)
        {
            try
            {
                Console.WriteLine($"Testing File: {fileName}");

                Console.WriteLine("\tGetting JObject...");
                converter.Convert2JObject(JsonDataSource.File, fileName);

                Console.WriteLine("\tBuilding Schema...");
                converter.Convert2Tables(converter.RootJsonObject);

                Console.WriteLine("\tConstructing DDL script...");
                converter.GenerateDdlScript(converter.RootTable, persister);

                Console.WriteLine("\tConstructing Insert Scripts...");
                converter.GenerateInsertScript(converter.RootTable, persister);

                Console.WriteLine("Test File PASSED.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Test File FAILED.");
                Console.WriteLine(ex);
            }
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

enum Persistertype
{ mssql, oracle, mysql, sqlite }

