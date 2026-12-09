#region Using directives

using FTOptix.CommunicationDriver;
using FTOptix.Core;
using FTOptix.HMIProject;
using FTOptix.Modbus;
using FTOptix.NetLogic;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;

#endregion

public class ImportExportModbusTagCsvFile : BaseNetLogic
{
    /// <summary>
    /// Disposes of an existing task and starts a new one for exporting tags.
    /// </summary>
    /// <remarks>
    /// The existing task is disposed before starting the new one.
    /// </remarks>
    [ExportMethod]
    public void ExportTags()
    {
        // Create long running task to handle export
        exportTagsTask?.Dispose();
        exportTagsTask = new LongRunningTask(ExportTagsMethod, LogicObject);
        exportTagsTask.Start();
    }

    /// <summary>
    /// This method exports tags recursively from a project node.
    /// If parameters are invalid, it returns without doing anything.
    /// It then generates a CSV file with all tags found at that level.
    /// Finally, it logs a message indicating completion.
    /// </summary>
    private void ExportTagsMethod()
    {
        if (!CheckParameters())
            return;

        var exportedTags = GenerateCsv(GetTagsFromRootRecursively(ClearPathFromProjectInfo(Log.Node(myDriver))));
        Log.Info(MethodBase.GetCurrentMethod().Name, $"Finished exporting {exportedTags} tag(s) to CSV file");
    }

    /// <summary>
    /// Disposes the existing task and starts a new one for importing tags.
    /// <example>
    /// For example:
    /// <code>
    /// importTagsTask?.Dispose(); // First dispose if exists
    /// importTagsTask = new LongRunningTask(ImportTagsMethod, LogicObject); // Start a new task
    /// importTagsTask.Start(); // Begin the long-running task
    /// </code>
    /// </example>
    /// </summary>
    /// <remarks>
    /// If an existing task is disposed before starting a new one, it will be reused.
    /// </remarks>
    [ExportMethod]
    public void ImportTags()
    {
        // Create long running task to handle import
        importTagsTask?.Dispose();
        importTagsTask = new LongRunningTask(ImportTagsMethod, LogicObject);
        importTagsTask.Start();
    }

    /// <summary>
    /// Imports tags from a CSV file based on parameters provided.
    /// If validation fails, no action is taken.
    /// Logs a success message indicating how many tags were successfully imported.
    /// </summary>
    private void ImportTagsMethod()
    {
        if (!CheckParameters())
            return;

        var importedTags = ImportFromCsv(csvFilePath);
        Log.Info(MethodBase.GetCurrentMethod().Name, $"Successfully imported {importedTags} tag(s) from CSV file");
    }

    /// <summary>
    /// This method imports tags from a CSV file located at the specified path.
    /// It reads the CSV file, processes each row, and creates Modbus tags based on the data.
    /// If the CSV file is empty or has no header, it logs an error message.
    /// It also handles text wrapping in the CSV file.
    /// </summary>
    /// <param name="csvPath">The path to the CSV file from which tags will be imported.</param>
    private int ImportFromCsv(string csvPath)
    {
        Log.Info(MethodBase.GetCurrentMethod().Name, $"Importing tag(s) from CSV file at: \"{csvPath}\"");
        var importedTags = 0;

        try
        {
            using var reader = new StreamReader(csvPath);
            var csvTagObjects = new List<CsvTagObject>();

            // Read CSV header
            var headerColumns = reader.ReadLine()?.Split(fieldSeparator).ToList();
            if (headerColumns == null)
            {
                Log.Error(MethodBase.GetCurrentMethod().Name, "CSV file is empty or has no header.");
                return 0;
            }

            // Initialize flag to detect text wrapping
            bool wrapFieldsDetected = false;

            // Read CSV data and create custom class
            while (!reader.EndOfStream)
            {
                var rowData = reader.ReadLine()?.Split(fieldSeparator).ToList();
                if (rowData == null)
                    continue;

                var obj = GetDataFromCsvRow(rowData, headerColumns, ref wrapFieldsDetected);
                if (obj != null)
                {
                    csvTagObjects.Add(obj);
                }
            }

            // Process imported data
            foreach (var item in csvTagObjects)
            {
                AddModbusTag(item);
                importedTags++;
            }
        }
        catch (Exception e)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, e.Message);
        }

        return importedTags;
    }

    /// <summary>
    /// This method adds a Modbus tag by creating and adding it based on the provided parameters.
    /// <example>
    /// For example:
    /// <code>
    /// CsvTagObject tagObject = new CsvTagObject();
    /// AddModbusTag(tagObject);
    /// </code>
    /// will call <see cref="CreateAndAddTag"/> with the appropriate parameters.
    /// </example>
    /// </summary>
    /// <param name="tagObject">The object containing information about the tag to be added.</param>
    /// <remarks>
    /// The method retrieves tag parameters from the given object using the <see cref="GetTagParameters"/>
    /// method and then calls <see cref="CreateAndAddTag"/>.
    /// </remarks>
    private void AddModbusTag(CsvTagObject tagObject)
    {
        // Retrieve tag parameters from the CsvTagObject
        var tagParameters = GetTagParameters(tagObject);

        // Create and add the tag to the project
        CreateAndAddTag(tagParameters);
    }

    /// <summary>
    /// This method retrieves parameters for a CSV tag object and constructs a TagParameters instance based on the provided variables dictionary.
    /// <example>
    /// For example:
    /// <code>
    /// TagParameters params = GetTagParameters(csvTagObject);
    /// </code>
    /// results in <c>params</c> containing the specified tag parameters.
    /// </example>
    /// </summary>
    /// <param name="tagObject">The CSV tag object containing the necessary variables.</param>
    /// <returns>A TagParameters instance with populated fields from the tag object's variables.</returns>
    /// <remarks>
    /// The method extracts various properties such as path, variable name, data type, structure status, element count, update mode, bit offset, coil count, discrete input count, maximum length, memory area, and register number from the provided variables dictionary.
    /// It also determines whether it is the first structure element based on the structure flag and tag path.
    /// </remarks>
    private TagParameters GetTagParameters(CsvTagObject tagObject)
    {
        // Retrieve tag parameters
        var tagPath = GetValueFromDictionary(tagObject.Variables, "Path");
        var tagName = GetValueFromDictionary(tagObject.Variables, "VariableName");
        var type = GetValueFromDictionary(tagObject.Variables, "Type");
        var isStructure = bool.Parse(GetValueFromDictionary(tagObject.Variables, "IsStructure"));
        var arrayElements = uint.Parse(GetValueFromDictionary(tagObject.Variables, "ArrayElements"));
        var arrayUpdateMode = GetValueFromDictionary(tagObject.Variables, "ArrayUpdateMode");
        var BitOffset = uint.Parse(GetValueFromDictionary(tagObject.Variables, "BitOffset"));
        var numCoil = ushort.Parse(GetValueFromDictionary(tagObject.Variables, "NumCoil"));
        var numDiscreteInput = ushort.Parse(GetValueFromDictionary(tagObject.Variables, "NumDiscreteInput"));
        var maximumLength = int.Parse(GetValueFromDictionary(tagObject.Variables, "MaximumLength"));
        var memoryArea = GetValueFromDictionary(tagObject.Variables, "MemoryArea");
        var registerNumber = ushort.Parse(GetValueFromDictionary(tagObject.Variables, "RegisterNumber"));

        // Determine if it's the first structure element
        var isFirstStructureElement = DetermineFirstStructureElement(isStructure, tagPath);

        // Create and return TagParameters object
        return new TagParameters(tagPath, tagName, type, isStructure, arrayElements, arrayUpdateMode, BitOffset,
                                 numCoil, numDiscreteInput, maximumLength, memoryArea, registerNumber, isFirstStructureElement);
    }

    /// <summary>
    /// This method determines whether the first element of a structure path is the start of a new structure.
    /// If the structure flag is set to false, it returns false immediately.
    /// Otherwise, it splits the tag path by slashes, extracts the last part as the structure name,
    /// checks if this is the first occurrence of that structure, updates the last structure name, and finally returns true if it's the first structure element.
    /// </summary>
    /// <param name="isStructure">Flag indicating if the current context is a structure.</param>
    /// <param name="tagPath">The path containing the structure names separated by slashes.</param>
    /// <returns>
    /// A boolean value indicating whether the first structure element is found or not.
    /// </returns>
    private bool DetermineFirstStructureElement(bool isStructure, string tagPath)
    {
        if (!isStructure)
            return false;

        // Split the tag path to get the structure name
        var tempPath = tagPath.Split('/');
        var structureName = tempPath.LastOrDefault();

        // Check if it's the first element of the structure
        var isFirstStructureElement = structureName != lastStructure;
        lastStructure = structureName;

        return isFirstStructureElement;
    }

    /// <summary>
    /// This method creates and adds a new tag based on the provided parameters.
    /// If the tag path already exists, it deletes the existing tag before creating a new one.
    /// It then creates a Modbus tag associated with the given parameters and adds it to the project.
    /// </summary>
    /// <param name="tagParameters">The parameters required for creating the tag.</param>
    private static void CreateAndAddTag(TagParameters tagParameters)
    {
        // Create Folder for the tag if not existing
        if (!CreateFoldersTreeFromPath(tagParameters.TagPath))
            return;

        // Delete the tag if it already exists
        var existingTag = Project.Current.Get($"{tagParameters.TagPath}/{tagParameters.TagName}");
        existingTag?.Delete();

        // Create the tag
        var modbusTag = CreateModbusTag(tagParameters);

        // Add the tag to the project
        AddTagToProject(tagParameters, modbusTag);
    }

    /// <summary>
    /// This method creates a Modbus tag based on the provided parameters.
    /// <example>
    /// For example:
    /// <code>
    /// FTOptix.Modbus.Tag modbusTag = CreateModbusTag(new TagParameters());
    /// </code>
    /// results in <c>modbusTag</c> containing the created Modbus tag object.
    /// </example>
    /// </summary>
    /// <param name="tagParameters">Parameters for creating the Modbus tag.</param>
    /// <returns>
    /// A Modbus tag object representing the specified parameters.
    /// </returns>
    private static FTOptix.Modbus.Tag CreateModbusTag(TagParameters tagParameters)
    {
        // Create Modbus tag based on type
        var typeNodeId = GetTypeNodeId(tagParameters.Type);
        var modbusTag = InformationModel.MakeVariable<FTOptix.Modbus.Tag>(tagParameters.TagName, typeNodeId);

        // Set tag parameters
        modbusTag.BitOffset = tagParameters.BitOffset;
        modbusTag.NumCoil = tagParameters.NumCoil;
        modbusTag.NumDiscreteInput = tagParameters.NumDiscreteInput;
        modbusTag.MaximumLength = tagParameters.MaximumLength;
        modbusTag.NumRegister = tagParameters.RegisterNumber;

        // Set array parameters
        if (tagParameters.ArrayElements > 0)
        {
            var arrayDimensions = new uint[1];
            arrayDimensions[0] = tagParameters.ArrayElements;
            modbusTag.ArrayDimensions = new uint[] { tagParameters.ArrayElements };
        }

        // Set array update mode
        modbusTag.ArrayUpdateMode = tagParameters.ArrayUpdateMode == "Element" ?
                                    TagArrayUpdateMode.Element : TagArrayUpdateMode.Array;

        // Set memory area
        modbusTag.MemoryArea = GetMemoryArea(tagParameters.MemoryArea);

        return modbusTag;
    }

    /// <summary>
    /// Converts the given data type string into its corresponding OpcUa DataTypeId enum value.
    /// <example>
    /// For example:
    /// <code>
    /// NodeId nodeId = GetTypeNodeId("Boolean");
    /// </code>
    /// results in <c>nodeId</c>'s having the value OpcUa.DataTypes.Boolean.
    /// </example>
    /// </summary>
    /// <param name="type">The data type as a string.</param>
    /// <returns>The corresponding OpcUa DataTypeId enum value.</returns>
    private static NodeId GetTypeNodeId(string type)
    {
        // Map type to NodeId
        return type switch
        {
            "Boolean" => OpcUa.DataTypes.Boolean,
            "Int16" => OpcUa.DataTypes.Int16,
            "Int32" => OpcUa.DataTypes.Int32,
            "Int64" => OpcUa.DataTypes.Int64,
            "UInt16" => OpcUa.DataTypes.UInt16,
            "UInt32" => OpcUa.DataTypes.UInt32,
            "UInt64" => OpcUa.DataTypes.UInt64,
            "Float" => OpcUa.DataTypes.Float,
            "Double" => OpcUa.DataTypes.Double,
            "String" => OpcUa.DataTypes.String,
            "Byte" => OpcUa.DataTypes.Byte,
            "SByte" => OpcUa.DataTypes.SByte,
            _ => throw new ArgumentException($"DataType \"{type}\" is not supported by this script"),
        };
    }

    /// <summary>
    /// This method maps a string representation of a memory area to its corresponding enum value.
    /// <example>
    /// For example:
    /// <code>
    /// ModbusMemoryArea memoryArea = GetMemoryArea("HoldingRegister");
    /// </code>
    /// results in <c>memoryArea</c> being set to <see cref="ModbusMemoryArea.HoldingRegister"/>.
    /// </example>
    /// </summary>
    /// <param name="memoryArea">A string representing the type of memory area (e.g., "HoldingRegister", "Coil", etc.).</param>
    /// <returns>
    /// The corresponding <see cref="ModbusMemoryArea"/> enum value based on the input string.
    /// If the provided string does not match any known memory area, an <see cref="ArgumentException"/> is thrown with an appropriate error message.
    /// </returns>
    private static ModbusMemoryArea GetMemoryArea(string memoryArea)
    {
        // Map memory area to ModbusMemoryArea
        return memoryArea switch
        {
            "HoldingRegister" => ModbusMemoryArea.HoldingRegister,
            "Coil" => ModbusMemoryArea.Coil,
            "InputRegister" => ModbusMemoryArea.InputRegister,
            "DiscreteInput" => ModbusMemoryArea.DiscreteInput,
            _ => throw new ArgumentException($"{memoryArea} cannot be mapped to any valid memory area"),
        };
    }

    /// <summary>
    /// Adds a Modbus tag to the specified project structure or directly to the current project node based on the tag parameters.
    /// </summary>
    /// <param name="tagParameters">The parameters containing information about the tag to be added.</param>
    /// <param name="modbusTag">The Modbus tag object to add.</param>
    /// <remarks>
    /// If the tag is part of a structure, it will first delete an existing structure node with the same path before adding a new one.
    /// The function handles both cases where the tag is part of a structure or standalone by appropriately adding the tag to the respective nodes.
    /// </remarks>
    private static void AddTagToProject(TagParameters tagParameters, FTOptix.Modbus.Tag modbusTag)
    {
        if (tagParameters.IsStructure)
        {
            var structureNode = Project.Current.Get<TagStructure>($"{tagParameters.TagPath}/{tagParameters.TagName}");
            if (tagParameters.IsFirstStructureElement)
            {
                structureNode?.Delete();
                structureNode = InformationModel.Make<FTOptix.CommunicationDriver.TagStructure>(tagParameters.TagName);
                structureNode.Add(modbusTag);
                Project.Current.Get(tagParameters.TagPath).Add(structureNode);
            }
            else
            {
                structureNode?.Add(modbusTag);
            }
        }
        else
        {
            Project.Current.Get(tagParameters.TagPath).Add(modbusTag);
        }
    }

    /// <summary>
    /// This method creates a folder tree in the project based on the provided path.
    /// It splits the path into segments and creates folders accordingly.
    /// If a folder already exists, it skips creating that folder.
    /// </summary>
    /// <param name="path">The path where the folder tree should be created.</param>
    private static bool CreateFoldersTreeFromPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return true;

        var segments = path.Split('/').ToList();
        string updatedSegment = "";
        string segmentsAccumulator = "";

        try
        {
            foreach (var segment in segments)
            {
                if (segmentsAccumulator.Length == 0)
                    updatedSegment = segment;
                else
                    updatedSegment = $"{updatedSegment}/{segment}";
                var folder = InformationModel.MakeObject<Folder>(segment);
                var folderAlreadyExists = Project.Current.Get(updatedSegment) != null;
                if (!folderAlreadyExists)
                {
                    if (segmentsAccumulator.Length == 0)
                        Project.Current.Add(folder);
                    else
                        Project.Current.Get(segmentsAccumulator).Children.Add(folder);
                }
                segmentsAccumulator = updatedSegment;
            }
        }
        catch (Exception e)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, $"Cannot create Folder object in current project, error {e.Message}");
            return false;
        }
        return true;
    }

    /// <summary>
    /// This method checks the parameters for the Modbus driver, CSV file path, field separator, and wrap condition.
    /// It validates the Modbus driver, checks if the CSV file path is valid, and ensures that the field separator is a single character.
    /// It also checks if the wrap condition is set correctly.
    /// </summary>
    private bool CheckParameters()
    {
        // Check CommDriver
        myDriver = InformationModel.Get<FTOptix.Modbus.Driver>(LogicObject.GetVariable("ModbusDriver").Value);
        if (myDriver == null)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, "ModbusDriver NodePointer is empty or invalid, please check settings");
            return false;
        }

        // Check CSV file path
        var csvPathVariable = LogicObject.Children.Get<IUAVariable>("CsvPath");
        csvFilePath = new ResourceUri(csvPathVariable.Value).Uri;
        if (string.IsNullOrEmpty(csvFilePath))
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, "Invalid CSV file path, please check settings");
            return false;
        }

        // Check field separator
        var separatorVariable = LogicObject.GetVariable("FieldSeparator");
        if (separatorVariable == null)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, "Field Separator variable not found");
            return false;
        }
        string separator = separatorVariable.Value;
        if (separator.Length != 1)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, "Wrong Field Separator configuration. Please insert a valid character");
            return false;
        }
        if (char.TryParse(separator, out char result))
        {
            fieldSeparator = result;
        }
        else
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, "Field separator cannot be parsed, please check syntax");
        }

        // Check wrap condition
        wrapFields = LogicObject.GetVariable("WrapFields").Value;

        return true;
    }

    /// <summary>
    /// This method retrieves all tags from the project starting from the specified root path.
    /// It recursively traverses the project structure, collecting all tags found in folders and structures.
    /// It also checks for forbidden characters in the tag names and paths.
    /// </summary>
    /// <param name="root">The root path from which to start searching for tags.</param>
    private ICollection<IUANode> GetTagsFromRootRecursively(string root)
    {
        var objectsInFolder = new List<IUANode>();
        foreach (var childNode in Project.Current.Get(root).Children)
        {
            // Check if forbidden characters were used
            if (!wrapFields)
            {
                if (childNode.BrowseName.Contains(fieldSeparator))
                {
                    Log.Warning(MethodBase.GetCurrentMethod().Name,
                                $"Tag name \"{childNode.BrowseName}\" cannot contain the separator character, please enable the WrapFields option. This tag will not be exported.");
                    continue;
                }
                if (Log.Node(childNode).Contains(fieldSeparator))
                {
                    Log.Warning(MethodBase.GetCurrentMethod().Name,
                                $"Tag path \"{Log.Node(childNode)}\" cannot contain the separator character, please enable the WrapFields option. This tag will not be exported.");
                    continue;
                }
            }
            // Check for object type
            switch (childNode)
            {
                case FTOptix.Modbus.Tag:
                    objectsInFolder.Add(childNode);
                    break;

                case Folder:
                case TagStructure:
                case UAObject:
                    objectsInFolder.AddRange(GetTagsFromRootRecursively($"{root}/{childNode.BrowseName}"));
                    break;

                default:
                    Log.Debug(MethodBase.GetCurrentMethod().Name, $"Skipping object {Log.Node(childNode)}");
                    break;
            }
        }
        return objectsInFolder;
    }

    /// <summary>
    /// This method generates a CSV file containing information about the Modbus tags.
    /// It writes the header and each tag's details into the CSV file.
    /// It handles exceptions and logs errors if any issues occur during the writing process.
    /// </summary>
    private int GenerateCsv(ICollection<IUANode> nodes)
    {
        Log.Info(MethodBase.GetCurrentMethod().Name, $"Writing {nodes.Count} variable(s) to CSV file");
        int exportedTags = 0;

        try
        {
            using var csvWriter = new CsvFileWriter(csvFilePath) { FieldDelimiter = fieldSeparator, WrapFields = wrapFields };
            // Write header
            csvWriter.WriteLine(new string[] { "VariableName", "Path", "IsStructure", "Type", "ArrayElements", "ArrayUpdateMode", "MaximumLength", "MemoryArea", "RegisterNumber", "BitOffset", "NumCoil", "NumDiscreteInput" });

            // Write content
            foreach (var item in nodes.OfType<FTOptix.Modbus.Tag>())
            {
                var varName = item.BrowseName;
                var path = ClearPathFromProjectInfo(Log.Node(item)).Replace("/" + varName, "");
                string isStructure = "false";
                if (InformationModel.Get(Project.Current.Get(path).NodeId).GetType().Name == "TagStructure")
                    isStructure = "true";
                var type = InformationModel.Get(item.DataType).BrowseName;
                uint[] arrDim = item.ArrayDimensions;
                uint arrayElements = 0;
                if (arrDim.Length > 0)
                    arrayElements = arrDim[0];
                var arrayUpdateMode = item.ArrayUpdateMode;
                var maxLength = item.MaximumLength;
                var memoryArea = item.MemoryArea;
                var registerNumber = item.NumRegister;
                var BitOffset = item.BitOffset;
                var numCoil = item.NumCoil;
                var numDiscreteInput = item.NumDiscreteInput;
                csvWriter.WriteLine(new string[] { varName, path, isStructure, type, arrayElements.ToString(), arrayUpdateMode.ToString(), maxLength.ToString(), memoryArea.ToString(), registerNumber.ToString(), BitOffset.ToString(), numCoil.ToString(), numDiscreteInput.ToString() });
                exportedTags++;
            }
        }
        catch (Exception e)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, "Unable to export Tags, error: " + e);
        }

        return exportedTags;
    }

    /// <summary>
    /// This method clears the project information from a given file path.
    /// If the project name is found within the path, it removes all occurrences of the project's browse name starting from the position after the project name.
    /// <example>
    /// For example:
    /// <code>
    /// string result = ClearPathFromProjectInfo("C:\\My Documents\\project1\\file.txt");
    /// </code>
    /// results in <c>result</c> having the value "file.txt".
    /// </example>
    /// </summary>
    /// <param name="path">The original file path to be processed.</param>
    /// <returns>
    /// A new file path with the project information cleared.
    /// </returns>
    private static string ClearPathFromProjectInfo(string path)
    {
        var projectName = Project.Current.BrowseName + "/";
        var occurrence = path.IndexOf(projectName);
        if (occurrence == -1)
            return path;

        return path[(occurrence + projectName.Length)..];
    }

    /// <summary>
    /// Converts a CSV row into a <see cref="CsvTagObject"/> object.
    /// If text wrapping is detected in the headers or rows, it trims the double quotes around fields.
    /// The method processes each column by mapping it to a corresponding header field.
    /// </summary>
    /// <param name="line">The list containing the values from a CSV row.</param>
    /// <param name="header">The list of headers representing the columns in the CSV file.</param>
    /// <param name="wrapFieldsDetected">A flag indicating whether text wrapping has been detected.</param>
    /// <returns>A <see cref="CsvTagObject"/> instance with mapped values from the CSV row.</returns>
    private static CsvTagObject GetDataFromCsvRow(List<string> line, List<string> header, ref bool wrapFieldsDetected)
    {
        var csvTagObject = new CsvTagObject();

        // Check if text wrapping is present in the header
        if (!wrapFieldsDetected && header.Exists(h => h.StartsWith('\"') && h.EndsWith('\"')))
        {
            Log.Info(MethodBase.GetCurrentMethod().Name, "Text wrapping detected, trimming double quotes from data");
            wrapFieldsDetected = true;
        }

        // If text wrapping has been detected, trim content in the data line
        if (wrapFieldsDetected)
        {
            // Remove leading and trailing double quotes from the header
            header = header.ConvertAll(h => h.Trim('"'));
            // Remove leading and trailing double quotes from the data line
            line = line.ConvertAll(l => l.Trim('"'));
        }

        // Store the data in the CsvTagObject
        for (var columnIndex = 0; columnIndex < header.Count; columnIndex++)
        {
            csvTagObject.Variables.Add(header[columnIndex], line[columnIndex]);
        }

        return csvTagObject;
    }

    private sealed class CsvTagObject
    {
        public Dictionary<string, string> Variables { get; set; } = new Dictionary<string, string>();
    }

    private class CsvFileWriter : IDisposable
    {
        public char FieldDelimiter { get; set; } = ',';

        public char QuoteChar { get; set; } = '"';

        public bool WrapFields { get; set; } = false;

        public CsvFileWriter(string filePath)
        {
            _streamWriter = new StreamWriter(filePath, false, System.Text.Encoding.UTF8);
        }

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

            _streamWriter.WriteLine(stringBuilder.ToString());
            _streamWriter.Flush();
        }

        private string EscapeField(string field)
        {
            var quoteCharString = QuoteChar.ToString();
            return field.Replace(quoteCharString, quoteCharString + quoteCharString);
        }

        private readonly StreamWriter _streamWriter;

        #region IDisposable Support

        private bool _disposed = false;

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
            {
                _streamWriter.Dispose();
            }

            _disposed = true;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion
    }

    /// <summary>
    /// This method retrieves a value from a dictionary given a specific key.
    /// If the key exists in the dictionary, it returns the associated value.
    /// Otherwise, it throws a KeyNotFoundException indicating that the key cannot be found in the dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary containing key-value pairs.</param>
    /// <param name="key">The key to look up in the dictionary.</param>
    /// <returns>The value associated with the provided key if it exists; otherwise, null.</returns>
    private string GetValueFromDictionary(Dictionary<string, string> dictionary, string key)
    {
        if (dictionary.TryGetValue(key, out string value))
            return value;
        
        throw new KeyNotFoundException($"Cannot read value of property \"key\" from CSV file");
    }

    public class TagParameters
    {
        public string TagPath { get; }
        public string TagName { get; }
        public string Type { get; }
        public bool IsStructure { get; }
        public uint ArrayElements { get; }
        public string ArrayUpdateMode { get; }
        public uint BitOffset { get; }
        public ushort NumCoil { get; }
        public ushort NumDiscreteInput { get; }
        public int MaximumLength { get; }
        public string MemoryArea { get; }
        public ushort RegisterNumber { get; }
        public bool IsFirstStructureElement { get; }

        // Constructor
        public TagParameters(string tagPath, string tagName, string type, bool isStructure, uint arrayElements,
                             string arrayUpdateMode, uint bitOffset, ushort numCoil, ushort numDiscreteInput,
                             int maximumLength, string memoryArea, ushort registerNumber,
                             bool isFirstStructureElement)
        {
            TagPath = tagPath;
            TagName = tagName;
            Type = type;
            IsStructure = isStructure;
            ArrayElements = arrayElements;
            ArrayUpdateMode = arrayUpdateMode;
            BitOffset = bitOffset;
            NumCoil = numCoil;
            NumDiscreteInput = numDiscreteInput;
            MaximumLength = maximumLength;
            MemoryArea = memoryArea;
            RegisterNumber = registerNumber;
            IsFirstStructureElement = isFirstStructureElement;
        }
    }

    private FTOptix.Modbus.Driver myDriver;
    private string csvFilePath;
    private char fieldSeparator = ';';
    private bool wrapFields;
    private LongRunningTask importTagsTask;
    private LongRunningTask exportTagsTask;
    private string lastStructure = "";
}
