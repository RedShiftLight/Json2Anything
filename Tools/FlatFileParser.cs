/*
 * This file originated from https://growlofowl.com/2016/11/18/simple-csv-parser-in-c-with-comma-in-cell-support/
 * It has been modified to work for more than CSV files.
 * Allows for leading and trailing encapsulation characters instead of 
 * just a single character for both (usually a double quote).
 * 
 * There is a much more robust CSV parser available in the CsvHelper NuGet package, 
 * but this one is simple and works for my needs.
 * 
 * This is a duplicate of the file from another library I have.
 * So it won't need to reference it. Namespace is changed too.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Json2Anything.Tools;

public class FlatFileConfig
{
    /// <summary>
    /// Use this value to replace any Carrage Returns in the text.
    /// </summary>
    public string CrReplacement { get; private set; } = default!;

    /// <summary>
    /// Use this value to replace any Line Feeds in the text.
    /// </summary>
    public string LfReplacement { get; private set; } = default!;

    /// <summary>
    /// The number of lines to skip when reading a file.
    /// </summary>
    public int SkipLines { get; set; } = 0;

    /// <summary>
    /// The delimiter used between values
    /// </summary>
    public char FieldDelimiter { get; private set; }

    /// <summary>
    /// The character(s) to put at the end of a line.
    /// </summary>
    public string NewLineMark { get; private set; }

    /// <summary>
    /// Gets the leading character used to enclose fields that contain a field delimiter or Encapsulation Marks.
    /// Can be the same as the <see cref="TrailingEncapsulationMark"/>.
    /// </summary>
    public char LeadingEncapsulationMark { get; private set; }

    /// <summary>
    /// Gets the trailing character used to enclose fields that contain a field delimiter or Encapsulation Marks.
    /// Can be the same as the <see cref="LeadingEncapsulationMark"/>.
    /// </summary>
    public char TrailingEncapsulationMark { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the encapsulation is the same.
    /// </summary>
    public bool EncapsulationIsSame { get; private set; }

    public FlatFileConfig(char delimiter, string newLineMark, char leadingEncapsulationMark, char trailingEncapsulationMark)
    {
        if (delimiter == leadingEncapsulationMark)
        {
            throw new ArgumentException("The delimiter and leadingEncapsulationMark are the same character. They must be different.");
        }
        if (delimiter == trailingEncapsulationMark)
        {
            throw new ArgumentException("The delimiter and trailingEncapsulationMark are the same character. They must be different.");
        }
        else if (newLineMark.Contains(delimiter))
        {
            throw new ArgumentException("The newLineMark contains the delimiter. Not allowed.");
        }
        else if (newLineMark.Contains(leadingEncapsulationMark))
        {
            throw new ArgumentException("The newLineMark contains the leadingEncapsulationMark. Not allowed.");
        }
        else if (newLineMark.Contains(trailingEncapsulationMark))
        {
            throw new ArgumentException("The newLineMark contains the trailingEncapsulationMark. Not allowed.");
        }

        FieldDelimiter = delimiter;
        NewLineMark = newLineMark;
        LeadingEncapsulationMark = leadingEncapsulationMark;
        TrailingEncapsulationMark = trailingEncapsulationMark;
        EncapsulationIsSame = leadingEncapsulationMark == trailingEncapsulationMark;

        //Replace with a literal "\r" and "\n" so we know there was a CR or LF located there.
        SetCrLfReplacement("\\r", "\\n");
    }

    public static FlatFileConfig WindowsDefaultCsv
    {
        get { return new FlatFileConfig(',', "\r\n", '\"', '\"'); }
    }

    public static FlatFileConfig LinuxDefaultCsv
    {
        get { return new FlatFileConfig(',', "\n", '\"', '\"'); }
    }

    public static FlatFileConfig WindowsDefaultOther
    {
        get { return new FlatFileConfig('|', "\r\n", '[', ']'); }
    }

    public static FlatFileConfig LinuxDefaultOther
    {
        get { return new FlatFileConfig('|', "\n", '[', ']'); }
    }

    public void SetCrLfReplacement(string crReplacement, string lfReplacement)
    {
        //Test to see if the replacement is what is getting replaced.
        if (crReplacement == null || crReplacement.Contains("\r"))
            throw new ArgumentException("Invalid CR replacement", nameof(crReplacement));
        if (lfReplacement == null || lfReplacement.Contains("\n"))
            throw new ArgumentException("Invalid LF replacement", nameof(lfReplacement));

        CrReplacement = crReplacement;
        LfReplacement = lfReplacement;
    }
}

public class FlatFileWriter
{
    private const string CR = "\r";
    private const string LF = "\n";

    private FlatFileConfig _config;
    private StringBuilder _fileContents;

    public FlatFileWriter(FlatFileConfig config)
    {
        if (config == null)
            throw new ArgumentNullException(nameof(config));
        else
            _config = config;

        _fileContents = new StringBuilder();
    }

    /// <summary>
    /// Checks the cell contents for special characters.
    /// Replaces special characters according to the rules.
    /// </summary>
    private string ParseCell(string cell)
    {
        // cells cannot be multi-line
        cell = cell.Replace(CR, _config.CrReplacement);
        cell = cell.Replace(LF, _config.LfReplacement);

        if (!NeedsToBeEncapsulated(cell))
            return cell;

        // double every encapsulation mark
        cell = cell.Replace(_config.LeadingEncapsulationMark.ToString(), string.Format("{0}{0}", _config.LeadingEncapsulationMark));

        if (!_config.EncapsulationIsSame)
        {
            cell = cell.Replace(_config.TrailingEncapsulationMark.ToString(), string.Format("{0}{0}", _config.TrailingEncapsulationMark));
        }

        // add quotation marks at the beginning and at the end
        cell = _config.LeadingEncapsulationMark + cell + _config.TrailingEncapsulationMark;

        return cell;
    }

    /// <summary>
    /// Determines if the cell requires encapsulation.
    /// </summary>
    private bool NeedsToBeEncapsulated(string cell)
    {
        if (cell.Contains(_config.LeadingEncapsulationMark.ToString()))
            return true;

        if (cell.Contains(_config.TrailingEncapsulationMark.ToString()))
            return true;

        if (cell.Contains(_config.FieldDelimiter.ToString()))
            return true;

        return false;
    }

    public StringBuilder GetFileContentsr()
    {
        return _fileContents;
    }

    public string BuildLine(IEnumerable<string> cells)
    {
        StringBuilder sb = new StringBuilder();
        int i = 0;
        foreach (string cell in cells)
        {
            sb.Append(ParseCell(cell));
            sb.Append(_config.FieldDelimiter);

            i++;
        }

        if (sb.Length > 0) 
            sb.Length--; // remove last delimiter

        return sb.ToString();
    }

    /// <summary>
    /// Builds and adds a new row of text from the given cells.
    /// </summary>
    public void AddRow(IEnumerable<string> cells)
    {
        _fileContents.Append(BuildLine(cells));
        _fileContents.Append(_config.NewLineMark);
    }

    /// <summary>
    /// Adds the row of text and a NewLineMark without checking the contents for any bad data.
    /// </summary>
    public void AddRowRaw(string rowText)
    {
        // cells cannot be multi-line
        rowText = rowText.Replace(CR, _config.CrReplacement);
        rowText = rowText.Replace(LF, _config.LfReplacement);

        _fileContents.Append(rowText);
        _fileContents.Append(_config.NewLineMark);
    }
}

public class FlatFileReader
{
    private FlatFileConfig _config;

    public FlatFileReader(FlatFileConfig config)
    {
        if (config == null)
            throw new ArgumentNullException(nameof(config));
        else
            _config = config;
    }

    public IEnumerable<string[]> ReadFromFile(string filePath)
    {
        int lineNumber = 0;
        using (StreamReader reader = new StreamReader(filePath))
        {
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                if (lineNumber <= _config.SkipLines) continue;

                yield return ParseLine(line);
            }
        }
    }

    public IEnumerable<string[]> ReadFromText(string csvFileContents)
    {
        int lineNumber = 0;
        using (StringReader reader = new StringReader(csvFileContents))
        {
            while (true)
            {
                string? line = reader.ReadLine();
                if (line == null) break;

                lineNumber++;
                if (lineNumber <= _config.SkipLines) continue;

                yield return ParseLine(line);
            }
        }
    }

    /// <summary>
    /// Splits the line of text into an array of cells
    /// </summary>
    public string[] ParseLine(string line)
    {
        Stack<string> result = new Stack<string>();

        int i = 0;
        while (true)
        {
            string cell = ParseNextCell(line, ref i);
            if (cell == null)
                break;
            result.Push(cell);
        }

        // remove last elements if they're empty
        while (string.IsNullOrEmpty(result.Peek()))
        {
            result.Pop();
        }

        var resultAsArray = result.ToArray();
        Array.Reverse(resultAsArray);
        return resultAsArray;
    }

    /// <summary>
    /// Returns iterator after delimiter or after end of string
    /// </summary>
    private string ParseNextCell(string line, ref int i)
    {
        if (i >= line.Length)
            return null;

        if (line[i] != _config.LeadingEncapsulationMark)
            return ParseNotEscapedCell(line, ref i);
        else
            return ParseEscapedCell(line, ref i);
    }

    /// <summary>
    /// Parses an unescaped field from the specified line.
    /// </summary>
    private string ParseNotEscapedCell(string line, ref int i)
    {
        StringBuilder sb = new StringBuilder();
        while (true)
        {
            if (i >= line.Length) // return iterator after end of string
                break;
            if (line[i] == _config.FieldDelimiter)
            {
                i++; // return iterator after delimiter
                break;
            }
            sb.Append(line[i]);
            i++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// Reads the contents for the next cell when the data is encapsulated
    /// </summary>
    private string ParseEscapedCell(string line, ref int i)
    {
        i++; // omit first character (Leading Encapsulation Mark)
        StringBuilder sb = new StringBuilder();
        while (true)
        {
            if (i >= line.Length)
                break;
            if (line[i] == _config.TrailingEncapsulationMark)
            {
                // Advance to the next character to check what it is before making a decision
                i++;

                if (i >= line.Length)
                {
                    // encapsulation mark was closing cell;
                    // return iterator after end of string
                    break;
                }
                if (line[i] == _config.FieldDelimiter)
                {
                    // TrailingEncapsulationMark was closing cell;
                    // return iterator after delimiter
                    i++;
                    break;
                }
                if (line[i] == _config.TrailingEncapsulationMark)
                {
                    // it was a doubled (escaped) TrailingEncapsulationMark;
                    // do nothing -- we've already skipped first mark, so keep this one.
                }

            }
            sb.Append(line[i]);
            i++;
        }

        return sb.ToString();
    }
}
