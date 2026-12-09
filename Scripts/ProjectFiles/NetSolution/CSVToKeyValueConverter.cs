#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.HMIProject;
using FTOptix.CoreBase;
using FTOptix.NetLogic;
using FTOptix.Core;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Linq;
#endregion

public class CSVToKeyValueConverter : BaseNetLogic
{
    /// <summary>
    /// Imports the CSV file and populates the KeyValue converter with its contents.
    /// If the CSV file is empty or the converter is not found, an error message is logged.
    /// If the CSV file path is invalid, an error message is logged.
    /// If the character separator is not set, an error message is logged.
    /// If the CSV file cannot be read, an error message is logged.
    /// If the data type for the key-value pair is not set, an exception is thrown.
    /// If the data type for the key-value pair is invalid, an error message is logged.
    /// If the CSV file is successfully read, the KeyValue converter is populated with the key-value pairs.
    /// </summary>
    [ExportMethod]
    public void Import()
    {
        var converter = GetConverter();
        if (converter == null)
            return;

        var csvPath = GetCSVFilePath();
        if (string.IsNullOrEmpty(csvPath))
        {
            Log.Error("CSVToKeyValueConverter", "Empty csv file path");
            return;
        }

        char? characterSeparator = GetCharacterSeparator();
        if (characterSeparator == null || characterSeparator == '\0')
            return;

        var wrapFields = GetWrapFields();
        try
        {
            using (var csvReader = new CSVFileReader(csvPath)
            {
                FieldDelimiter = characterSeparator.Value,
                WrapFields = wrapFields
            })
            {
                if (csvReader.EndOfFile())
                {
                    Log.Error("CSVToKeyValueConverter", $"The file {csvPath} is empty");
                    return;
                }

                var fileLines = csvReader.ReadAll();
                if (fileLines.Count == 0 || fileLines[0].Count == 0)
                    return;

                var pairs = converter.GetObject("Pairs");
                var converterDataType = GetDataTypeFrom(pairs);
                pairs.Children.Clear();

                for (var rowNumber = 1; rowNumber < fileLines.Count; ++rowNumber)
                {
                    var csvRow = fileLines[rowNumber];
                    var converterPair = MakePairFrom(csvRow, rowNumber, converterDataType);
                    pairs.Add(converterPair);
                }
            }
        }
        catch (Exception e)
        {
            Log.Error("CSVToKeyValueConverter", $"Could not import key value converter: {e.Message}");
        }
    }

    /// <summary>
    /// This method imports a CSV file and populates the KeyValue converter with its contents.
    /// It reads the CSV file line by line, extracts key-value pairs, and adds them to the converter.
    /// If the CSV file is empty or the converter is not found, an error message is logged.
    /// If the CSV file path is invalid, an error message is logged.
    /// If the character separator is not set, an error message is logged.
    /// If the CSV file cannot be read, an error message is logged.
    /// If the data type for the key-value pair is not set, an exception is thrown.
    /// If the data type for the key-value pair is invalid, an error message is logged.
    /// If the CSV file is successfully read, the KeyValue converter is populated with the key-value pairs.
    /// </summary>
    [ExportMethod]
    public void Export()
    {
        var converter = GetConverter();
        if (converter == null)
            return;

        var csvPath = GetCSVFilePath();
        if (string.IsNullOrEmpty(csvPath))
        {
            Log.Error("CSVToKeyValueConverter", "Empty csv file path");
            return;
        }

        var characterSeparator = (char) GetCharacterSeparator();
        if (characterSeparator == '\0')
            return;

        var wrapFields = GetWrapFields();
        var converterPairs = converter.GetObject("Pairs").Children;

        if (!ValidatePairsDataType(converterPairs.First()))
            Log.Error("CSVToKeyValueConverter", "Invalid data type for exporting KeyValue converter. Available data types are numeric, string and localized text data types.");

        try
        {
            using (var csvWriter = new CSVFileWriter(csvPath) { FieldDelimiter = characterSeparator, WrapFields = wrapFields })
            {
                // write csv header
                csvWriter.WriteLine(new string[] { "Keys", "Values" });

                foreach (var keyValuePair in converterPairs)
                {
                    var key = GetValueToWrite(keyValuePair.GetVariable("Key"));
                    var value = GetValueToWrite(keyValuePair.GetVariable("Value"));
                    csvWriter.WriteLine(new string[] { key, value });
                }
            }

            Log.Info("CSVToKeyValueConverter", $"{converter.BrowseName} successfully exported to {csvPath}");
        }
        catch (Exception e)
        {
            Log.Error("CSVToKeyValueConverter", "Unable to export CSV file: " + e.Message);
        }
    }

    /// <summary>
    /// This method retrieves the data types associated with a key-value pair from an IUAObject.
    /// If there are children within the object, it extracts the data types from the first child.
    /// Otherwise, it throws a CoreConfigurationException indicating that the data type for the key-value pair has not been set.
    /// The returned <see cref="ConverterPairDataType"/> contains the extracted data types.
    /// </summary>
    /// <param name="converterPair">The IUAObject containing the key-value pair information.</param>
    /// <returns>A <see cref="ConverterPairDataType"/> object representing the extracted data types.</returns>
    private ConverterPairDataType GetDataTypeFrom(IUAObject converterPair)
    {
        ConverterPairDataType pairDataType;

        if (converterPair.Children.Count > 0)
        {
            var firstPair = converterPair.Children.First();
            pairDataType.KeyDataType = firstPair.GetVariable("Key").DataType;
            pairDataType.ValueDataType = firstPair.GetVariable("Value").DataType;
        }
        else
            throw new CoreConfigurationException($"Data type for key-value pair has not been set");

        return pairDataType;
    }

    /// <summary>
    /// This method creates a ValueMapPair object from a given list of strings and converts them into appropriate data types based on specified converters.
    /// <example>
    /// For example:
    /// <code>
    /// IUAObject result = MakePairFrom(new List<string>{"key", "value"}, 1, new ConverterPairDataType { KeyDataType = DataType.String, ValueDataType = DataType.Integer });
    /// </code>
    /// results in <c>result</c> containing an instance of ValueMapPair with keys converted to string type and values as integers.
    /// </example>
    /// </summary>
    /// <param name="stringPair">List of strings representing the pair to be created.</param>
    /// <param name="pairNumber">Index of the pair to be processed.</param>
    /// <param name="converterPairDatatype">Converter settings for key and value datatypes.</param>
    /// <returns>
    /// A ValueMapPair object constructed from the provided strings with appropriate data types applied.
    /// </returns>
    private IUAObject MakePairFrom(List<string> stringPair, int pairNumber, ConverterPairDataType converterPairDatatype)
    {
        var pair = InformationModel.MakeObject($"Pair{pairNumber}", FTOptix.CoreBase.ObjectTypes.ValueMapPair);
        var keyVariable = pair.GetVariable("Key");
        keyVariable.Value = GetValue(stringPair[0], converterPairDatatype.KeyDataType);
        keyVariable.DataType = converterPairDatatype.KeyDataType;

        var valueVariable = pair.GetVariable("Value");
        valueVariable.Value = GetValue(stringPair[1], converterPairDatatype.ValueDataType);
        valueVariable.DataType = converterPairDatatype.ValueDataType;
        return pair;
    }

    /// <summary>
    /// Converts the given UaVariable value to its corresponding string representation based on the data type.
    /// If the data type is LocalizedText, it retrieves the text ID from the localized text object.
    /// Otherwise, it directly returns the value as a string.
    /// </summary>
    /// <param name="variable">The UaVariable containing the value to be converted.</param>
    /// <returns>
    /// A string representing the value of the provided UaVariable.
    /// </returns>
    private string GetValueToWrite(IUAVariable variable)
    {
        if (variable.DataType == OpcUa.DataTypes.LocalizedText)
            return ((LocalizedText)variable.Value).TextId;
        else
            return variable.Value;
    }

    /// <summary>
    /// This method converts CSV data into an appropriate UaValue based on the specified data type.
    /// If the data type is LocalizedText, it creates a new instance of LocalizedText with the provided CSV data.
    /// Otherwise, it returns the raw CSV data as a string.
    /// </summary>
    /// <param name="csvData">The CSV data to be converted.</param>
    /// <param name="dataType">The data type that determines the format of the returned value.</param>
    /// <returns>
    /// A UaValue object representing the CSV data, or a localized text value if the data type is LocalizedText.
    /// </returns>
    private UAValue GetValue(string csvData, NodeId dataType)
    {
        if (dataType == OpcUa.DataTypes.LocalizedText)
            return new LocalizedText(Project.Current.NodeId.NamespaceIndex, csvData);
        else
            return csvData;
    }

    /// <summary>
    /// Validates if the data types of Key and Value match supported types.
    /// <example>
    /// For example:
    /// <code>
    /// bool isValid = ValidatePairsDataType(nodePair);
    /// </code>
    /// Returns true if both Key and Value have supported data types, false otherwise.
    /// </example>
    /// </summary>
    /// <param name="pair">The node pair to validate.</param>
    /// <returns>
    /// A boolean indicating whether the data types are valid or not.
    /// </returns>
    private bool ValidatePairsDataType(IUANode pair)
    {
        var context = LogicObject.Context;
        var keyDataType = context.GetDataType(pair.GetVariable("Key").DataType);
        var valueDataType = context.GetDataType(pair.GetVariable("Value").DataType);
        return IsSupportedDataType(keyDataType) && IsSupportedDataType(valueDataType);
    }

    /// <summary>
    /// This method checks if the given data type is supported by the OpcUa library.
    /// Supported types are Number, String, and LocalizedText.
    /// </summary>
    /// <param name="dataType">The data type to check.</param>
    /// <returns>
    /// True if the data type is supported, false otherwise.
    /// </returns>
    private bool IsSupportedDataType(IUADataType dataType)
    {
        return dataType.IsSubTypeOf(OpcUa.DataTypes.Number) || dataType.IsSubTypeOf(OpcUa.DataTypes.String) || dataType.IsSubTypeOf(OpcUa.DataTypes.LocalizedText);
    }

    /// <summary>
    /// This method retrieves and validates a CSV to KeyValue converter from an object's variable or value map node.
    /// If the conversion fails, it logs an error message and returns null.
    /// </summary>
    /// <returns>The validated converter node as a ValueMapConverterType, or null if unsuccessful.</returns>
    private ConverterType GetConverter()
    {
        var converterVariable = LogicObject.GetVariable("Converter");
        if (converterVariable == null)
        {
            Log.Error("CSVToKeyValueConverter", "Could not obtain converter variable");
            return null;
        }

        var converterNode = InformationModel.Get<ValueMapConverterType>(converterVariable.Value);
        if (converterNode == null)
            Log.Error("CSVToKeyValueConverter", "Could not obtain converter node");

        return converterNode;
    }

    /// <summary>
    /// This method retrieves the CSV file path from the specified variable.
    /// If the variable is not found, an error message is logged, and an empty string is returned.
    /// Otherwise, it constructs and returns the URI of the resource associated with the CSV file path.
    /// </summary>
    /// <returns>A string representing the URI of the CSV file path.</returns>
    private string GetCSVFilePath()
    {
        var csvPathVariable = LogicObject.GetVariable("CSVFile");
        if (csvPathVariable == null)
        {
            Log.Error("CSVToKeyValueConverter", "CSVPath variable not found");
            return "";
        }

        return new ResourceUri(csvPathVariable.Value).Uri;
    }

    /// <summary>
    /// This method retrieves the value of the 'WrapFields' variable from the logic object.
    /// If the variable is not found, it logs an error message and returns false.
    /// Otherwise, it returns the value of the variable.
    /// </summary>
    /// <returns>
    /// A boolean indicating whether the 'WrapFields' variable was successfully retrieved or not.
    /// </returns>
    private bool GetWrapFields()
    {
        var wrapFieldsVariable = LogicObject.GetVariable("WrapFields");
        if (wrapFieldsVariable == null)
        {
            Log.Error("CSVToKeyValueConverter", "WrapFields variable not found");
            return false;
        }

        return wrapFieldsVariable.Value;
    }

    /// <summary>
    /// This method retrieves the character separator from the 'CSVSeparator' variable.
    /// If the variable is not found or if the separator is invalid, it logs an error message and returns null.
    /// Otherwise, it returns the character separator.
    /// </summary>
    private char? GetCharacterSeparator()
    {
        var separatorVariable = LogicObject.GetVariable("CSVSeparator");
        if (separatorVariable == null)
        {
            Log.Error("CSVToKeyValueConverter", "CharacterSeparator variable not found");
            return null;
        }

        string separator = separatorVariable.Value;

        if (separator.Length != 1 || separator == string.Empty)
        {
            Log.Error("CSVToKeyValueConverter", "Wrong CharacterSeparator configuration. Please insert a char");
            return null;
        }

        if (char.TryParse(separator, out char result))
            return result;

        return null;
    }

    private struct ConverterPairDataType
    {
        public NodeId KeyDataType;
        public NodeId ValueDataType;
    }

    #region CSVFileReader
    private class CSVFileReader : IDisposable
    {
        public char FieldDelimiter { get; set; } = ',';

        public char QuoteChar { get; set; } = '"';

        public bool WrapFields { get; set; } = false;

        public bool IgnoreMalformedLines { get; set; } = false;

        /// <summary>
        /// Initializes a new instance of the CSVFileReader class using the specified file path and encoding.
        /// <example>
        /// For example:
        /// <code>
        /// CSVFileReader reader = new CSVFileReader("path/to/file.csv", Encoding.UTF8);
        /// </code>
        /// results in <c>reader</c> being initialized with the given file path and encoding.
        /// </example>
        /// </summary>
        /// <param name="filePath">The file path to read from.</param>
        /// <param name="encoding">The encoding used for reading the file.</param>
        /// <returns>
        /// A CSVFileReader object initialized with the provided file path and encoding.
        /// </returns>
        public CSVFileReader(string filePath, System.Text.Encoding encoding)
        {
            streamReader = new StreamReader(filePath, encoding);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileReader class using the specified file path.
        /// </summary>
        /// <param name="filePath">The path to the CSV file.</param>
        /// <remarks>
        /// The constructor creates an instance of StreamReader with UTF-8 encoding for reading from the provided file path.
        /// </remarks>
        public CSVFileReader(string filePath)
        {
            streamReader = new StreamReader(filePath, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileReader class with the provided StreamReader.
        /// <example>
        /// For example:
        /// <code>
        /// CSVFileReader reader = new CSVFileReader(new StreamReader("file.csv"));
        /// </code>
        /// results in <c>reader</c>'s streamReader property set to the specified StreamReader object.
        /// </example>
        /// </summary>
        /// <param name="streamReader">The StreamReader used for reading CSV files.</param>
        /// <returns>A new instance of the CSVFileReader class initialized with the given StreamReader.</returns>
        /// <remarks></remarks>
        public CSVFileReader(StreamReader streamReader)
        {
            this.streamReader = streamReader;
        }

        /// <summary>
        /// This method checks if there are no more lines left to read from the file stream.
        /// <example>
        /// For example:
        /// <code>
        /// bool hasMoreLines = EndOfFile(streamReader);
        /// </code>
        /// returns true if there are no more lines, otherwise false.
        /// </example>
        /// </summary>
        /// <param name="streamReader">The file stream reader object.</param>
        /// <returns>
        /// A boolean indicating whether there are more lines to read (true) or not (false).
        /// </returns>
        public bool EndOfFile()
        {
            return streamReader.EndOfStream;
        }

        /// <summary>
        /// Reads a line from the file stream and processes it based on wrapping fields or parsing directly.
        /// If end-of-file is reached, returns null.
        /// </summary>
        /// <returns>A list containing parsed or wrapped field values as strings.</returns>
        /// <remarks>
        /// Wraps fields when `WrapFields` is true; otherwise, parses the line directly into individual string elements.
        /// Increments the current lineNumber after processing each line.
        /// </remarks>
        /// <param name="streamReader">The StreamReader object for reading lines.</param>
        /// <param name="WrapFields">A flag indicating whether to wrap fields before parsing.</param>
        /// <param name="line">The line read from the file.</param>
        /// <returns>A list of strings representing the processed line's fields.</returns>
        public List<string> ReadLine()
        {
            if (EndOfFile())
                return null;

            var line = streamReader.ReadLine();

            var result = WrapFields ? ParseLineWrappingFields(line) : ParseLineWithoutWrappingFields(line);

            currentLineNumber++;
            return result;

        }

        /// <summary>
        /// This method reads all lines from an input source into a list of lists, where each sublist represents a line.
        /// <example>
        /// For example:
        /// <code>
        /// var lines = ReadAll();
        /// foreach (var line in lines)
        /// {
        ///     Console.WriteLine(string.Join(", ", line));
        /// }
        /// </code>
        /// results in reading all lines and printing them one by one with each line separated by a comma.
        /// </example>
        /// </summary>
        /// <returns>
        /// A list containing sublists, each representing a line read from the input source.
        /// </returns>
        public List<List<string>> ReadAll()
        {
            var result = new List<List<string>>();
            while (!EndOfFile())
                result.Add(ReadLine());

            return result;
        }

        /// <summary>
        /// Parses a line without wrapping fields.
        /// If the line is null or empty and IgnoreMalformedLines is false, it throws a FormatException.
        /// Otherwise, it splits the line by FieldDelimiter and converts each part into an element of a list.
        /// </summary>
        /// <param name="line">The line to parse.</param>
        /// <returns>A list containing the parsed parts of the line.</returns>
        /// <remarks>
        /// Example usage:
        /// <code>
        /// var result = ParseLineWithoutWrappingFields("Field1=Value1;Field2=Value2", ";", true);
        /// foreach (var field in result)
        /// {
        ///     Console.WriteLine(field);
        /// }
        /// </code>
        /// will output:
        /// Field1=Value1
        /// Field2=Value2
        /// </remarks>
        private List<string> ParseLineWithoutWrappingFields(string line)
        {
            if (string.IsNullOrEmpty(line) && !IgnoreMalformedLines)
                throw new FormatException($"Error processing line {currentLineNumber}. Line cannot be empty");

            return line.Split(FieldDelimiter).ToList();
        }

        /// <summary>
        /// Parses a line with wrapping fields.
        /// If the line is null or empty and IgnoreMalformedLines is false, it throws a FormatException.
        /// Otherwise, it processes the line character by character, handling escaped quotes and field delimiters.
        /// </summary>
        private List<string> ParseLineWrappingFields(string line)
        {
            var fields = new List<string>();
            var buffer = new StringBuilder("");
            var fieldParsing = false;

            int i = 0;
            while (i < line.Length)
            {
                if (!fieldParsing)
                {
                    if (IsWhiteSpace(line, i))
                    {
                        ++i;
                        continue;
                    }

                    // Line and column numbers must be 1-based for messages to user
                    var lineErrorMessage = $"Error processing line {currentLineNumber}";
                    if (i == 0)
                    {
                        // A line must begin with the quotation mark
                        if (!IsQuoteChar(line, i))
                        {
                            if (IgnoreMalformedLines)
                                return null;
                            else
                                throw new FormatException($"{lineErrorMessage}. Expected quotation marks at column {i + 1}");
                        }

                        fieldParsing = true;
                    }
                    else
                    {
                        if (IsQuoteChar(line, i))
                            fieldParsing = true;
                        else if (!IsFieldDelimiter(line, i))
                        {
                            if (IgnoreMalformedLines)
                                return null;
                            else
                                throw new FormatException($"{lineErrorMessage}. Wrong field delimiter at column {i + 1}");
                        }
                    }

                    ++i;
                }
                else
                {
                    if (IsEscapedQuoteChar(line, i))
                    {
                        i += 2;
                        buffer.Append(QuoteChar);
                    }
                    else if (IsQuoteChar(line, i))
                    {
                        fields.Add(buffer.ToString());
                        buffer.Clear();
                        fieldParsing = false;
                        ++i;
                    }
                    else
                    {
                        buffer.Append(line[i]);
                        ++i;
                    }
                }
            }

            return fields;
        }

        /// <summary>
        /// This method checks if the character at position 'i' in the string 'line'
        /// is an escaped quote character. It returns true if it is, false otherwise.
        /// The function assumes that the escape sequence for quotes is correctly formed,
        /// meaning there are no extra or missing quotes around the character.
        /// </summary>
        /// <param name="line">The input string containing the line to check.</param>
        /// <param name="i">The index of the character within the string 'line'.</param>
        /// <returns>
        /// A boolean indicating whether the character at 'i' is an escaped quote character.
        /// </returns>
        private bool IsEscapedQuoteChar(string line, int i)
        {
            return line[i] == QuoteChar && i != line.Length - 1 && line[i + 1] == QuoteChar;
        }

        /// <summary>
        /// This method checks if the character at the specified index in a string is equal to a quote character.
        /// <example>
        /// For example:
        /// <code>
        /// bool result = IsQuoteChar("Hello, world!", 7);
        /// </code>
        /// results in <c>result</c>'s having the value true because the 8th character ('!') is a quote character.
        /// </example>
        /// </summary>
        /// <param name="line">The string to check characters from.</param>
        /// <param name="i">The index of the character to compare against the quote character.</param>
        /// <returns>
        /// A boolean value indicating whether the character at the given index is a quote character.
        /// </returns>
        private bool IsQuoteChar(string line, int i)
        {
            return line[i] == QuoteChar;
        }

        /// <summary>
        /// This method checks if the character at the specified index within a string represents the field delimiter.
        /// <example>
        /// For instance:
        /// <code>
        /// bool result = IsFieldDelimiter("data", 3);
        /// </code>
        /// would return true if the third character in the string "data" is the field delimiter.
        /// </example>
        /// </summary>
        /// <param name="line">The input string containing the field delimiter.</param>
        /// <param name="i">The index position within the string to check against the field delimiter.</param>
        /// <returns>
        /// A boolean indicating whether the character at the given index is the field delimiter.
        /// </returns>
        private bool IsFieldDelimiter(string line, int i)
        {
            return line[i] == FieldDelimiter;
        }

        /// <summary>
        /// This method checks if the character at the specified index in the string is whitespace.
        /// <example>
        /// For example:
        /// <code>
        /// bool isWhitespace = IsWhiteSpace("Hello World", 4);
        /// </code>
        /// results in <c>isWhitespace</c> being true since 'o' at index 4 is whitespace.
        /// </example>
        /// </summary>
        /// <param name="line">The input string.</param>
        /// <param name="i">The index to check for whitespace.</param>
        /// <returns>
        /// A boolean indicating whether the character at the given index is whitespace.
        /// </returns>
        /// <remarks>
        /// The function assumes that indices are zero-based.
        /// </remarks>
        private bool IsWhiteSpace(string line, int i)
        {
            return Char.IsWhiteSpace(line[i]);
        }

        private StreamReader streamReader;
        private int currentLineNumber = 1;

        #region IDisposable support
        private bool disposed = false;
        
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
                streamReader.Dispose();

            disposed = true;
        }

        /// <summary>
        /// Invokes the finalizer if it has been set up.
        /// </summary>
        /// <param name="disposing"><see langword="true" /> to release managed resources; <see langword="false" /> to release unmanaged resources.</param>
        public void Dispose()
        {
            Dispose(true);
        }
        #endregion
    }
    #endregion CSVFileReader

    #region CSVFileWriter
    private class CSVFileWriter : IDisposable
    {
        public char FieldDelimiter { get; set; } = ',';

        public char QuoteChar { get; set; } = '"';

        public bool WrapFields { get; set; } = false;

        /// <summary>
        /// Initializes a new instance of the CSVFileWriter class with the specified file path.
        /// <example>
        /// For example:
        /// <code>
        /// CSVFileWriter writer = new CSVFileWriter("output.csv");
        /// </code>
        /// results in <c>writer</c>'s streamWriter property being set to an instance of StreamWriter opened for writing to "output.csv".
        /// </example>
        /// </summary>
        /// <param name="filePath">The path of the output CSV file.</param>
        /// <returns>
        /// A CSVFileWriter object initialized with the given file path.
        /// </returns>
        /// <remarks>
        /// The constructor creates a new StreamWriter for writing text files using UTF-8 encoding.
        /// It opens the specified file for writing without appending existing content.
        /// </remarks>
        public CSVFileWriter(string filePath)
        {
            streamWriter = new StreamWriter(filePath, false, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileWriter class with specified file path and encoding.
        /// </summary>
        /// <param name="filePath">The path of the file to write.</param>
        /// <param name="encoding">The encoding used for writing.</param>
        /// </param>
        public CSVFileWriter(string filePath, System.Text.Encoding encoding)
        {
            streamWriter = new StreamWriter(filePath, false, encoding);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileWriter class with the specified StreamWriter.
        /// <example>
        /// For example:
        /// <code>
        /// CSVFileWriter writer = new CSVFileWriter(new StringWriter());
        /// </code>
        /// initializes a new CSVFileWriter object using a StringWriter as its underlying stream.
        /// </example>
        /// </summary>
        /// <param name="streamWriter">The StreamWriter used for writing CSV data.</param>
        /// <remarks></remarks>
        public CSVFileWriter(StreamWriter streamWriter)
        {
            this.streamWriter = streamWriter;
        }

        /// <summary>
        /// Writes an array of strings to the specified stream using custom formatting rules.
        /// <example>
        /// For example:
        /// <code>
        /// string[] fields = { "Name", "Age", "City" };
        /// WriteLine(fields);
        /// </code>
        /// will write the formatted output "{Name}{Age}{City}" to the stream.
        /// </example>
        /// </summary>
        /// <param name="fields">Array containing the fields to be written.</param>
        /// <param name="wrapFields">Boolean indicating whether to wrap each field with quotes and escape characters.</param>
        /// <param name="quoteChar">Character used to quote fields when wrapping them.</param>
        /// <param name="fieldDelimiter">Separator character between fields when not wrapping.</param>
        /// <param name="streamWriter">The stream writer object to which the data will be written.</param>
        public void WriteLine(string[] fields)
        {
            var stringBuilder = new StringBuilder();

            for (var i = 0; i < fields.Length; ++i)
            {
                if (WrapFields)
                    stringBuilder.AppendFormat("{0}{1}{0}", QuoteChar, EscapeField(fields[i]));
                else
                    stringBuilder.AppendFormat("{0}", fields[i]);

                if (i != fields.Length - 1)
                    stringBuilder.Append(FieldDelimiter);
            }

            streamWriter.WriteLine(stringBuilder.ToString());
            streamWriter.Flush();
        }

        /// <summary>
        /// This method escapes a given field by replacing each occurrence of the quoting character with an escaped version containing double occurrences of the same character.
        /// <example>
        /// For example:
        /// <code>
        /// string escapedField = EscapeField("Hello, 'World'!");
        /// </code>
        /// results in <c>escapedField</c>'s having the value "Hello, \\\"World\\\"!".
        /// </example>
        /// </summary>
        /// <param name="field">The field to be escaped.</param>
        /// <returns>
        /// A string representing the escaped field.
        /// </returns>
        private string EscapeField(string field)
        {
            var quoteCharString = QuoteChar.ToString();
            return field.Replace(quoteCharString, quoteCharString + quoteCharString);
        }

        private readonly StreamWriter streamWriter;

        #region IDisposable Support
        private bool disposed = false;
        
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
                streamWriter.Dispose();

            disposed = true;
        }

        /// <summary>
        /// Invokes the finalizer if it has been set up.
        /// </summary>
        /// <param name="disposing"><see langword="true" /> to release managed resources; <see langword="false" /> to release unmanaged resources.</param>
        /// <remarks>
        /// Ensure to release all unmanaged resources and call base.Dispose() if necessary for proper cleanup.
        /// </remarks>
        public void Dispose()
        {
            Dispose(true);
        }

        #endregion
    }
    #endregion CSVFileWriter
}
