#region Using directives
using System;
using UAManagedCore;
using FTOptix.NetLogic;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using FTOptix.Core;
using System.Globalization;
using System.Reflection;
using FTOptix.HMIProject;
#endregion

public class BackupAndRestoreTagValues : BaseNetLogic
{
    public override void Stop()
    {
        longRunningTask?.Dispose();
        longRunningTask = null;
    }

    /// <summary>
    /// Starts a background task for backing up tag values.
    /// </summary>
    /// <remarks>
    /// A long-running task is initiated with the specified logic object.
    /// </remarks>
    [ExportMethod]
    public void BackupTagValues()
    {
        longRunningTask = new LongRunningTask(BackupTagValuesImpl, LogicObject);
        longRunningTask.Start();
    }

    /// <summary>
    /// Starts a background task for restoring tag values.
    /// </summary>
    /// <remarks>
    /// A long-running task is initiated with the specified logic object.
    /// </remarks>
    [ExportMethod]
    public void RestoreTagValues()
    {
        longRunningTask = new LongRunningTask(RestoreTagValuesImpl, LogicObject);
        longRunningTask.Start();
    }

    private LongRunningTask longRunningTask;

    #region BackupTagValues
    /// <summary>
    /// This method is responsible for backing up tag values to a CSV file.
    /// It retrieves the CSV file path, field delimiter, and wrap fields settings from the logic object.
    /// The method iterates through the tags, writing their values to the CSV file.
    /// If any errors occur during the process, they are logged.
    /// </summary>
    private void BackupTagValuesImpl()
    {
        var csvPath = GetCSVFilePath();
        if (string.IsNullOrEmpty(csvPath))
        {
            Log.Error("BackupAndRestoreTagValues", "No CSV file chosen, please fill the CSVPath variable");
            return;
        }

        char? fieldDelimiter = GetFieldDelimiter();
        if (fieldDelimiter == null || fieldDelimiter == '\0')
            return;

        var wrapFields = GetWrapFields();
        var timeout = GetTimeout();

        // Get the parent node from which the tags must be exported
        var parentNodeVariable = LogicObject.GetVariable("ParentNode");
        if (parentNodeVariable == null)
        {
            Log.Error("BackupAndRestoreTagValues", "Unable to retrieve the ParentNode variable. Tags backup aborted");
            return;
        }

        var parentNode = InformationModel.Get(parentNodeVariable.Value);
        if (parentNode == null)
        {
            Log.Error("BackupAndRestoreTagValues", "Specified parent node is null. Tags backup aborted");
            return;
        }

        var parentNodeTags = parentNode.ChildrenRemoteRead(timeout);

        try
        {
            using (var csvWriter = new CSVFileWriter(csvPath) { FieldDelimiter = fieldDelimiter.Value,
                                                                WrapFields = wrapFields })
            {
                var header = new string[] { "Index", "RelativePath", "Value", "DataType" };
                csvWriter.WriteLine(header);

                foreach (var tag in parentNodeTags)
                {
                    var relativePath = tag.RelativePath;
                    var currentTagVariable = parentNode.GetVariable(relativePath);
                    if (!(currentTagVariable is FTOptix.CommunicationDriver.Tag))
                        continue;

                    var tagValue = tag.Value.Value;
                    if (tagValue == null)
                    {
                        Log.Error("BackupAndRestoreTagValues", $"Skipping tag {relativePath} since its value is null");
                        continue;
                    }

                    // Skip structured tag dimensions information
                    if (tag.RelativePath.Contains("ArrayDimensions"))
                        continue;

                    if (tagValue.GetType().IsArray)
                        BackupTagArrayValue(relativePath, tagValue, csvWriter);
                    else
                        BackupTagScalarValue(relativePath, tagValue, csvWriter);
                }
            }

            Log.Info("BackupAndRestoreTagValues", $"Tags backup successfully written to CSV file {csvPath}");
        }
        catch (Exception e)
        {
            Log.Error("BackupAndRestoreTagValues", $"Unable to write CSV file: {e.Message}");
        }
    }

    /// <summary>
    /// This method handles the case where the tag value is an array.
    /// </summary>
    /// <param name="relativePath"> The relative path of the tag.</param>
    /// <param name="tagValue"> The value of the tag, which is an array.</param>
    /// <param name="csvWriter"> The CSV writer object used to write the data.</param>
    private void BackupTagArrayValue(string relativePath, object tagValue, CSVFileWriter csvWriter)
    {
        var tagArray = (Array)tagValue;
        if (tagArray == null)
        {
            Log.Error("BackupAndRestoreTagValues", $"Unable to retrieve array value of tag {relativePath}");
            return;
        }

        int rows = tagArray.GetLength(0);
        int columns;

        var arrayRank = tagArray.Rank;
        if (arrayRank == 1)
        {
            csvWriter.WriteLine(new string[] { $"ARRAY:{rows}", "", "", "" });
            for (int i = 0; i < rows; i++)
                BackupTagScalarValue(relativePath, tagArray.GetValue(i), csvWriter, i.ToString());
        }
        else if (arrayRank == 2)
        {
            columns = tagArray.GetLength(1);
            csvWriter.WriteLine(new string[] { $"ARRAY:{rows}x{columns}", "", "", "" });
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < columns; j++)
                    BackupTagScalarValue(relativePath, tagArray.GetValue(i, j), csvWriter, $"{i}.{j}");
            }
        }
        else
        {
            Log.Error("BackupAndRestoreTagValues", $"Only one- and two-dimensional arrays are supported. Tag {relativePath} will be skipped");
            return;
        }
    }

    /// <summary>
    /// This method backs up the scalar value of a given tag into a CSV file.
    /// <example>
    /// For example:
    /// <code>
    /// BackupTagScalarValue("C:/path/to/file.csv", "MyTagName", null, "IndexValue");
    /// </code>
    /// Results in writing data to the specified CSV file with the provided index.
    /// </example>
    /// </summary>
    /// <param name="relativePath">Relative path where the data will be written.</param>
    /// <param name="tagValue">The scalar value to back up.</param>
    /// <param name="csvWriter">The CSV writer instance to write the data to.</param>
    /// <param name="index">An optional index to append to the row.</param>
    /// <remarks>
    /// The method handles different types of numeric values by formatting them appropriately before writing them to the CSV file.
    /// It also checks if a DataTypeName can be determined for the type of the tag value and logs an error if it cannot.
    /// If no DataTypeName can be determined, the tag backup process is skipped.
    /// </remarks>
    private void BackupTagScalarValue(string relativePath, object tagValue, CSVFileWriter csvWriter, string index = "")
    {
        var currentRow = new string[4];

        // Set Index
        currentRow[0] = String.Empty;
        if (index != String.Empty)
            currentRow[0] = index;

        // Set Value and Relative Path
        currentRow[1] = relativePath;

        // Floating point values must be handled specifically. Note that System.Single is an alias for float.
        // See https://docs.microsoft.com/it-it/dotnet/standard/base-types/standard-numeric-format-strings#RFormatString
        // DateTime values are serialized using standard format ISO 8601.
        // See https://docs.microsoft.com/en-us/dotnet/standard/base-types/standard-date-and-time-format-strings#the-round-trip-o-o-format-specifier
        // Other values (integer, booleans, strings) has no formatting problems.
        var tagNetType = tagValue.GetType();
        switch (Type.GetTypeCode(tagNetType))
        {
            case TypeCode.Single:
                currentRow[2] = String.Format(CultureInfo.InvariantCulture, "{0:G9}", tagValue);
                break;
            case TypeCode.Double:
                currentRow[2] = String.Format(CultureInfo.InvariantCulture, "{0:G17}", tagValue);
                break;
            case TypeCode.DateTime:
                var date = (DateTime)tagValue;
                if (date.Kind != DateTimeKind.Utc)
                    date = date.ToUniversalTime();
                currentRow[2] = date.ToString("O");
                break;
            default:
                currentRow[2] = tagValue.ToString();
                break;
        }

        // Set value Type
        var tagValueString = DataTypesHelper.GetDataTypeNameByNetType(tagNetType.GetTypeInfo());
        if (string.IsNullOrEmpty(tagValueString))
        {
            Log.Error("BackupAndRestoreTagValues", $"DataTypeId for Type {tagNetType} in tag {relativePath} was not found. Tag backup will be skipped");
            return;
        }

        currentRow[3] = tagValueString;

        csvWriter.WriteLine(currentRow);
    }
    #endregion

    #region RestoreTagValues
    /// <summary>
    /// This method restores tag values from a CSV file.
    /// It retrieves the CSV file path, field delimiter, and wrap fields settings from the logic object.
    /// The method reads the CSV file and updates the tag values in the parent node.
    /// If any errors occur during the process, they are logged.
    /// </summary>
    private void RestoreTagValuesImpl()
    {
        var csvPath = GetCSVFilePath();
        if (string.IsNullOrEmpty(csvPath))
        {
            Log.Error("BackupAndRestoreTagValues", "Unable to restore PLC tag values: please specify the input CSV file");
            return;
        }

        var fieldDelimiter = GetFieldDelimiter();
        if (fieldDelimiter == '.')
        {
            Log.Error("BackupAndRestoreTagValues", $"Unable to restore PLC tag values: CSV separator {fieldDelimiter} is not supported");
            return;
        }

        var wrapFields = GetWrapFields();
        var timeout = GetTimeout();

        if (!File.Exists(csvPath))
        {
            Log.Error("BackupAndRestoreTagValues", $"Unable to restore PLC tag values: CSV file {csvPath} not found");
            return;
        }

        var parentNodeVariable = LogicObject.GetVariable("ParentNode");
        if (parentNodeVariable == null)
        {
            Log.Error("BackupAndRestoreTagValues", "Specified parent node variable is null. Tags backup aborted");
            return;
        }

        var parentNode = InformationModel.Get(parentNodeVariable.Value);
        if (parentNode == null)
        {
            Log.Error("BackupAndRestoreTagValues", "Specified parent node is null. Tags backup aborted");
            return;
        }

        try
        {
            using (var csvReader = new CSVFileReader(csvPath) { FieldDelimiter = fieldDelimiter.Value,
                                                                WrapFields = wrapFields })
            {
                if (csvReader.EndOfFile())
                {
                    Log.Error("BackupAndRestoreTagValues", $"The CSV file {csvPath} is empty");
                    return;
                }

                try
                {
                    parentNode.ChildrenRemoteWrite(PrepareValuesToWrite(csvReader, parentNode), timeout);
                    Log.Info("BackupAndRestoreTagValues", $"Tags restored successfully to node {parentNode.BrowseName}");
                }
                catch (Exception ex)
                {
                    Log.Error("BackupAndRestoreTagValues", "ChildrenRemoteWrite failed: " + ex.ToString());
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("BackupAndRestoreTagValues", $"Unable to restore PLC tag values: {ex}");
        }

    }

    /// <summary>
    /// This method prepares the values to be written to the parent node from the CSV file.
    /// It reads the CSV file line by line, extracting the index, relative path, value, and data type.
    /// It creates a list of RemoteChildVariableValue objects to be written to the parent node.
    /// If the relative path is not found in the parent node, it skips that line.
    /// If the line is malformed, it throws an exception.
    /// </summary>
    /// <param name="csvReader">The CSV file reader object used to read the CSV file.</param>
    /// <param name="parentNode">The parent node where the values will be written.</param>
    private List<RemoteChildVariableValue> PrepareValuesToWrite(CSVFileReader csvReader, IUANode parentNode)
    {
        // Ignore header line (at least one line exists)
        csvReader.ReadLine();

        var valuesToWrite = new List<RemoteChildVariableValue>();
        while (!csvReader.EndOfFile())
        {
            var fileLine = csvReader.ReadLine();

            var index = fileLine[0];
            if (index.Contains(arrayPlaceholderPrefix)) // Tag array
            {
                var arrayDimensions = index.Substring(arrayPlaceholderPrefix.Length).Split('x');

                int rows = int.Parse(arrayDimensions[0]);
                int columns;

                // Read the first value to get the datatype of the array
                fileLine = csvReader.ReadLine();
                var relativePath = fileLine[1];

                // Skip array restore since the variable could not be found
                if (parentNode.GetVariable(relativePath) == null)
                    continue;

                var valueString = fileLine[2];
                var dataTypeString = fileLine[3];

                var arrayNetType = GetNetTypeFromOPCUAType(dataTypeString);
                var arrayElementValue = CreateUAValueFromString(valueString, arrayNetType);

                Array arrayTagValues;
                var arrayRank = arrayDimensions.Length;
                if (arrayRank == 1)
                {
                    arrayTagValues = Array.CreateInstance(arrayNetType, rows);

                    // Set the already read value as the first element, then all the others
                    arrayTagValues.SetValue(arrayElementValue.Value, 0);
                    for (int i = 1; i < rows; i++)
                    {
                        fileLine = csvReader.ReadLine();
                        arrayElementValue = CreateUAValueFromString(fileLine[2], arrayNetType);
                        arrayTagValues.SetValue(arrayElementValue.Value, i);
                    }
                }
                else if (arrayRank == 2)
                {
                    columns = int.Parse(arrayDimensions[1]);
                    arrayTagValues = Array.CreateInstance(arrayNetType, new int[] { rows, columns });

                    // Set the already read value as the first element, then all the others
                    arrayTagValues.SetValue(arrayElementValue.Value, 0, 0);
                    for (int i = 0; i < rows; i++)
                    {
                        for (int j = 0; j < columns; j++)
                        {
                            if (i == 0 && j == 0) continue;
                            fileLine = csvReader.ReadLine();
                            arrayElementValue = CreateUAValueFromString(fileLine[2], arrayNetType);
                            arrayTagValues.SetValue(arrayElementValue.Value, i, j);
                        }
                    }
                }
                else
                {
                    throw new Exception($"Malformed line {fileLine}");
                }

                valuesToWrite.Add(new RemoteChildVariableValue(relativePath, new UAValue(arrayTagValues)));
            }
            else if (string.IsNullOrEmpty(index)) // Scalar tag value
            {
                var relativePath = fileLine[1];
                if (parentNode.GetVariable(relativePath) == null)
                    continue;

                var valueString = fileLine[2];
                var dataTypeString = fileLine[3];

                var tagUAValue = CreateUAValueFromString(valueString, GetNetTypeFromOPCUAType(dataTypeString));
                valuesToWrite.Add(new RemoteChildVariableValue(relativePath, tagUAValue));
            }
        }

        return valuesToWrite;
    }

    /// <summary>
    /// This method converts a string representation of a numeric value into an appropriate <see cref="UAValue"/>.
    /// Supported types are SByte, Int16, Int32, Int64, Byte, UInt16, UInt32, UInt64, Boolean, Double, Single, String, and DateTime.
    /// The conversion depends on the specified <paramref name="netType"/> parameter.
    /// If the provided <paramref name="netType"/> does not match any supported type, it throws an exception with a descriptive message.
    /// </summary>
    /// <param name="valueString">The string representation of the numeric value.</param>
    /// <param name="netType">The target .NET type that corresponds to the desired UaDataType.</param>
    /// <returns>A <see cref="UAValue"/> object containing the parsed value.</returns>
    /// <remarks>
    /// Supported conversions:
    /// - SByte: Parses the string as an SByte.
    /// - Int16: Parses the string as an Int16.
    /// - Int32: Parses the string as an Int32.
    /// - Int64: Parses the string as an Int64.
    /// - Byte: Parses the string as a Byte.
    /// - UInt16: Parses the string as a UInt16.
    /// - UInt32: Parses the string as a UInt32.
    /// - UInt64: Parses the string as a UInt64.
    /// - Boolean: Parses the string as a Boolean.
    /// - Double: Parses the string as a Double using the culture invariant settings.
    /// - Single: Parses the string as a Single using the culture invariant settings.
    /// - String: Directly parses the string as a string.
    /// - DateTime: Converts the string to a DateTime object, considering UTC time zone.
    /// </remarks>
    private UAValue CreateUAValueFromString(string valueString, Type netType)
    {
        switch (Type.GetTypeCode(netType))
        {
            case TypeCode.SByte: // Int8
                return new UAValue(SByte.Parse(valueString));
            case TypeCode.Int16:
                return new UAValue(Int16.Parse(valueString));
            case TypeCode.Int32:
                return new UAValue(Int32.Parse(valueString));
            case TypeCode.Int64:
                return new UAValue(Int64.Parse(valueString));
            case TypeCode.Byte: // UInt8
                return new UAValue(byte.Parse(valueString));
            case TypeCode.UInt16:
                return new UAValue(UInt16.Parse(valueString));
            case TypeCode.UInt32:
                return new UAValue(UInt32.Parse(valueString));
            case TypeCode.UInt64:
                return new UAValue(UInt64.Parse(valueString));
            case TypeCode.Boolean:
                return new UAValue(Boolean.Parse(valueString));
            case TypeCode.Double:
                return new UAValue(Double.Parse(valueString, CultureInfo.InvariantCulture));
            case TypeCode.Single:
                return new UAValue(Single.Parse(valueString, CultureInfo.InvariantCulture));
            case TypeCode.String:
                return new UAValue(valueString);
            case TypeCode.DateTime:
                var date = DateTime.Parse(valueString, null, DateTimeStyles.RoundtripKind);
                return new UAValue(new DateTime(date.Ticks, DateTimeKind.Utc));
            default:
                throw new Exception($"Unsupported data type {netType} for value {valueString}");
        }
    }

    /// <summary>
    /// Converts an OPC UA data type string into its corresponding .NET type.
    /// If no matching .NET type is found, an exception is thrown indicating that the type could not be found in the OPC UA namespace.
    /// </summary>
    /// <param name="dataTypeString">The OPC UA data type string to convert.</param>
    /// <returns>The corresponding .NET type.</returns>
    private Type GetNetTypeFromOPCUAType(string dataTypeString)
    {
        var netType = DataTypesHelper.GetNetTypeByDataTypeName(dataTypeString);
        if (netType == null)
            throw new Exception($"Type corresponding to {dataTypeString} was not found in OPCUA namespace");
        return netType;
    }
    #endregion

    /// <summary>
    /// This method retrieves the CSV file path from the logic object's variable named 'CSVPath'.
    /// If the variable is not found, it logs an error message and returns an empty string.
    /// </summary>
    private string GetCSVFilePath()
    {
        var csvPathVariable = LogicObject.GetVariable("CSVPath");
        if (csvPathVariable == null)
        {
            Log.Error("BackupAndRestoreTagValues", "CSVPath variable not found");
            return "";
        }

        return new ResourceUri(csvPathVariable.Value).Uri;
    }

    /// <summary>
    /// This method retrieves the field delimiter character from the logic object's variable named 'CharacterSeparator'.
    /// If the variable is not found or if the value is not a single character, it logs an error message and returns null.
    /// </summary>
    private char? GetFieldDelimiter()
    {
        var separatorVariable = LogicObject.GetVariable("CharacterSeparator");
        if (separatorVariable == null)
        {
            Log.Error("BackupAndRestoreTagValues", "CharacterSeparator variable not found");
            return null;
        }

        string separator = separatorVariable.Value;

        if (separator.Length != 1 || separator == String.Empty)
        {
            Log.Error("BackupAndRestoreTagValues", "Wrong CharacterSeparator configuration. Please insert a char");
            return null;
        }

        if (char.TryParse(separator, out char result))
            return result;

        return null;
    }

    /// <summary>
    /// This method checks for the existence of the "WrapFields" variable in the logic object.
    /// If the variable is not found, it logs an error message and returns false.
    /// Otherwise, it returns the value of the variable.
    /// </summary>
    /// <returns>
    /// A boolean indicating whether the "WrapFields" variable was successfully retrieved or not.
    /// </returns>
    private bool GetWrapFields()
    {
        var wrapFieldsVariable = LogicObject.GetVariable("WrapFields");
        if (wrapFieldsVariable == null)
        {
            Log.Error("BackupAndRestoreTagValues", "WrapFields variable not found");
            return false;
        }

        return wrapFieldsVariable.Value;
    }

    /// <summary>
    /// Retrieves the timeout value from a logic object's variable named 'Timeout'.
    /// If the variable is not found, logs an error and returns a default timeout value of 30 seconds.
    /// </summary>
    /// <returns>The timeout value as an integer.</returns>
    private int GetTimeout()
    {
        var timeout = LogicObject.GetVariable("Timeout");
        if (timeout == null)
        {
            Log.Error("BackupAndRestoreTagValues", "Timeout variable not found");
            return 30000;
        }

        return timeout.Value;
    }

    private const string arrayPlaceholderPrefix = "ARRAY:";

    #region CSV Read/Write classes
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
        /// <param name="filePath">The path to the CSV file.</param>
        /// <param name="encoding">The encoding used for reading the CSV file.</param>
        /// <returns>
        /// A CSVFileReader object representing the reader that can be used to read from the CSV file.
        /// </returns>
        public CSVFileReader(string filePath, System.Text.Encoding encoding)
        {
            streamReader = new StreamReader(filePath, encoding);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileReader class by opening the specified file as a text reader with UTF-8 encoding.
        /// </summary>
        /// <param name="filePath">The path to the CSV file.</param>
        /// <remarks>
        /// The constructor creates an instance of StreamReader to read from the given file.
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
        /// results in <c>reader</c>'s streamReader property being set to a StreamReader for file.csv.
        /// </example>
        /// </summary>
        /// <param name="streamReader">The StreamReader used to read from the CSV file.</param>
        /// <returns>
        /// The initialized CSVFileReader object.
        /// </returns>
        /// <remarks>
        /// The CSVFileReader constructor sets up the necessary properties for reading a CSV file using the provided StreamReader.
        /// </remarks>
public CSVFileReader(StreamReader streamReader)
        {
            this.streamReader = streamReader;
        }

        /// <summary>
        /// This method checks if there are no more lines left to read from the StreamReader object.
        /// <example>
        /// For example:
        /// <code>
        /// bool hasMoreLines = EndOfFile(streamReader);
        /// </code>
        /// would return true if there are no more lines, otherwise false.
        /// </example>
        /// </summary>
        /// <param name="streamReader">The StreamReader instance to check for end-of-file status.</param>
        /// <returns>
        /// A boolean value indicating whether the end of file was reached or not.
        /// </returns>
        public bool EndOfFile()
        {
            return streamReader.EndOfStream;
        }

        /// <summary>
        /// Reads a line from the stream reader and processes it based on wrapping fields or parsing without wrapping fields.
        /// If EndOfFile() is true, returns null.
        /// Otherwise, increments the current lineNumber and returns the processed line as a list of strings.
        /// </summary>
        /// <returns>A list containing the parsed line's fields, or null if end of file is reached.</returns>
        /// <remarks>
        /// Assumes that the stream has been properly initialized with StreamReader.
        /// </remarks>
        /// <param name="streamReader">The StreamReader instance for reading lines.</param>
        /// <param name="WrapFields">A boolean indicating whether fields should be wrapped before processing.</param>
        /// <param name="line">The raw line read from the stream.</param>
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
        /// This method reads all lines from an input source into a list of lists.
        /// Each line is added as a sublist to the main list.
        /// The end-of-file condition indicates that there are no more lines to read.
        /// Example usage:
        /// <code>
        /// List<List<string>> lines = ReadAll();
        /// foreach (var lineList in lines)
        /// {
        ///     Console.WriteLine(string.Join(", ", lineList));
        /// }
        /// </code>
        /// Results in each line being printed with its contents separated by commas.
        /// </summary>
        /// <returns>A list containing sublists representing each line read.</returns>
        public List<List<string>> ReadAll()
        {
            var result = new List<List<string>>();
            while (!EndOfFile())
                result.Add(ReadLine());

            return result;
        }

        /// <summary>
        /// This method parses a single line without wrapping fields.
        /// If the line is null or empty and IgnoreMalformedLines is false, it throws an exception.
        /// Otherwise, it splits the line using the specified delimiter into a list.
        /// </summary>
        /// <param name="line">The line to parse.</param>
        /// <returns>A list containing the parsed fields from the line.</returns>
        /// <remarks>
        /// Example usage:
        /// <code>
        /// var fields = ParseLineWithoutWrappingFields("field1|field2", "|");
        /// foreach(var field in fields)
        /// {
        ///     Console.WriteLine(field);
        /// }
        /// </code>
        /// Will output each field on a separate line.
        /// </remarks>
        /// <param name="line">The line to split.</param>
        /// <param name="delimiter">The delimiter used for splitting the line.</param>
        /// <returns>A list of strings representing the fields in the line.</returns>
        private List<string> ParseLineWithoutWrappingFields(string line)
        {
            if (string.IsNullOrEmpty(line) && !IgnoreMalformedLines)
                throw new FormatException($"Error processing line {currentLineNumber}. Line cannot be empty");

            return line.Split(FieldDelimiter).ToList();
        }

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
        /// This method checks if the current character at index 'i' is an escaped quote character.
        /// Escaping occurs when the next character after the escape sequence is also an escape character.
        /// The method returns true if the condition is met, otherwise false.
        /// </summary>
        /// <param name="line">The string containing the characters.</param>
        /// <param name="i">The index of the character to check.</param>
        /// <returns>
        /// A boolean indicating whether the character at index 'i' is an escaped quote character.
        /// </returns>
        /// <remarks>
        /// If the next character after the escape sequence does not exist or is not an escape character,
        /// the function will still consider it as an escaped quote character for purposes of this check.
        /// </remarks>
        private bool IsEscapedQuoteChar(string line, int i)
        {
            return line[i] == QuoteChar && i != line.Length - 1 && line[i + 1] == QuoteChar;
        }

        /// <summary>
        /// This method checks if the character at the specified index in the given string is equal to the quote character.
        /// <example>
        /// For example:
        /// <code>
        /// bool result = IsQuoteChar("Hello", 3);
        /// </code>
        /// results in <c>result</c> being true because the fourth character ('o') matches the quote character (").
        /// </example>
        /// </summary>
        /// <param name="line">The input string.</param>
        /// <param name="i">The index of the character to check.</param>
        /// <returns>
        /// A boolean value indicating whether the character at the specified index is the quote character.
        /// </returns>
        private bool IsQuoteChar(string line, int i)
        {
            return line[i] == QuoteChar;
        }

        /// <summary>
        /// This method checks if the character at the specified index within a string is equal to a field delimiter.
        /// <example>
        /// For example:
        /// <code>
        /// bool result = IsFieldDelimiter("Hello World", 5);
        /// </code>
        /// results in <c>result</c> being true since 'W' (index 5) is a field delimiter.
        /// </example>
        /// </summary>
        /// <param name="line">The string containing fields.</param>
        /// <param name="i">The index of the character to check.</param>
        /// <returns>
        /// A boolean indicating whether the character at the given index is a field delimiter.
        /// </returns>
        private bool IsFieldDelimiter(string line, int i)
        {
            return line[i] == FieldDelimiter;
        }

        /// <summary>
        /// This method checks if the character at the specified index in a string is whitespace.
        /// <example>
        /// For example:
        /// <code>
        /// bool result = IsWhiteSpace("Hello World", 5);
        /// </code>
        /// would result in <c>result</c> being true since ' ', which represents a space, is found at index 5.
        /// </example>
        /// </summary>
        /// <param name="line">The string to check within.</param>
        /// <param name="i">The index of the character to check for whitespace.</param>
        /// <returns>
        /// A boolean value indicating whether the character at the given index is whitespace.
        /// </returns>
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
        /// The Dispose method is called by the garbage collector when an object is no longer in use.
        /// It ensures that resources are properly released before the object is reclaimed.
        /// </summary>
        /// <param name="disposing">
        /// A Boolean indicating whether the call is from a finalizer or from user code.
        /// </param>
        /// <remarks>
        /// If disposing is true, it calls DisposeManagedResources() and DisposeUnmanagedResources().
        /// If disposing is false, it only calls DisposeUnmanagedResources().
        /// </remarks>
        public void Dispose()
        {
            Dispose(true);
        }
        #endregion
    }

    private class CSVFileWriter : IDisposable
    {
        public char FieldDelimiter { get; set; } = ',';

        public char QuoteChar { get; set; } = '"';

        public bool WrapFields { get; set; } = false;

        /// <summary>
        /// Initializes a new instance of the CSVFileWriter class with the specified file path.
        /// </summary>
        /// <param name="filePath">The path of the file to write data to.</param>
        public CSVFileWriter(string filePath)
        {
            streamWriter = new StreamWriter(filePath, false, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileWriter class with the specified file path and encoding.
        /// </summary>
        /// <param name="filePath">The path of the file where the data will be written.</param>
        /// <param name="encoding">The character encoding for writing the file contents.</param>
        public CSVFileWriter(string filePath, System.Text.Encoding encoding)
        {
            streamWriter = new StreamWriter(filePath, false, encoding);
        }

        /// <summary>
        /// Initializes a new instance of the CSVFileWriter class with the specified stream writer.
        /// <example>
        /// For example:
        /// <code>
        /// var csvWriter = new CSVFileWriter(new StreamWriter("output.csv"));
        /// </code>
        /// results in <c>csvWriter</c> pointing to a new instance initialized with the given stream writer.
        /// </example>
        /// </summary>
        /// <param name="streamWriter">The stream writer to use for writing CSV data.</param>
        /// <remarks></remarks>
        /// <returns>
        /// The newly created CSVFileWriter instance.
        /// </returns>
        public CSVFileWriter(StreamWriter streamWriter)
        {
            this.streamWriter = streamWriter;
        }

        /// <summary>
        /// This method writes each field from an array to a stream using specified formatting options.
        /// <example>
        /// For example:
        /// <code>
        /// string[] data = { "Name", "John Doe" };
        /// WriteDataToStream(data, writer);
        /// </code>
        /// will write "Name: John Doe".
        /// </example>
        /// </summary>
        /// <param name="fields">An array containing the fields to be written.</param>
        /// <param name="streamWriter">The stream to which the data will be written.</param>
        /// <param name="quoteChar">The character used for quoting fields when wrapping them.</param>
        /// <param name="fieldDelimiter">The delimiter used to separate fields within the same line.</param>
        /// <param name="wrapFields">A flag indicating whether fields should be wrapped with quotes.</param>
        /// <param name="escapeField">A function that escapes a field for use in the output stream.</param>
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
        /// This method escapes a given field by replacing each occurrence of the quotation character with itself concatenated twice.
        /// <example>
        /// For example:
        /// <code>
        /// string escapedField = EscapeField("Hello, \"world\"!");
        /// </code>
        /// results in <c>escapedField</c> having the value "Hello, \\"world"\!";
        /// </example>
        /// </summary>
        /// <param name="field">The field to be escaped.</param>
        /// <returns>
        /// A string where each occurrence of the quotation character has been replaced with it concatenated twice.
        /// </returns>
        private string EscapeField(string field)
        {
            var quoteCharString = QuoteChar.ToString();
            return field.Replace(quoteCharString, quoteCharString + quoteCharString);
        }

        private StreamWriter streamWriter;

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
        /// The Dispose method is called by the garbage collector when an object is no longer in use.
        /// It ensures that resources are properly released before the object is reclaimed.
        /// </summary>
        /// <param name="disposing">
        /// A Boolean indicating whether the call is from a finalizer or from user code.
        /// </param>
        /// <remarks>
        /// If disposing is true, it calls DisposeManagedResources() and DisposeUnmanagedResources().
        /// If disposing is false, it only calls DisposeUnmanagedResources().
        /// </remarks>
        public void Dispose()
        {
            Dispose(true);
        }

        #endregion
    }
    #endregion
}
