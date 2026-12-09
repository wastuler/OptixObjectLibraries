#region Using directives

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FTOptix.CommunicationDriver;
using FTOptix.Core;
using FTOptix.HMIProject;
using FTOptix.NetLogic;
using UAManagedCore;

#endregion

public class ImportExportTags : BaseNetLogic
{
    [ExportMethod]
    /// <summary>
    /// Disposes of the existing task if it exists, then starts a new long-running task for exporting tags.
    /// </summary>
    public void ExportToCsv()
    {
        exportTagsTask?.Dispose();
        exportTagsTask = new LongRunningTask(ExportTagsMethod, LogicObject);
        exportTagsTask.Start();
    }

    /// <summary>
    /// Imports or updates tags from CSV asynchronously using a long-running task.
    /// <example>
    /// For example:
    /// <code>
    /// ImportOrUpdateFromCsv();
    /// </code>
    /// Results in the tag import or update process starting.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The `importTagsTask` is disposed before initiating the new task, ensuring that any existing operation is canceled if necessary.
    /// </remarks>
    [ExportMethod]
    public void ImportOrUpdateFromCsv()
    {
        importTagsTask?.Dispose();
        importTagsTask = new LongRunningTask(ImportTagsMethod, LogicObject);
        importTagsTask.Start();
    }

    /// <summary>
    /// Imports tags into the specified node.
    /// <example>
    /// For example:
    /// <code>
    /// var startingNode = InformationModel.Get(LogicObject.GetVariable("StartingNode").Value);
    /// ImportTagsMethod(startingNode);
    /// </code>
    /// will import tags into the node identified by the variable 'StartingNode'.
    /// </example>
    /// </summary>
    /// <param name="startingNode">The node where tags will be imported.</param>
    /// <remarks>
    /// The method retrieves the logic object associated with the starting node, creates an instance of PlcUtilities using this logic object and the starting node as parameters, logs the start of the import process, and then calls the ImportOrUpdateFromCsv() method on the PlcUtilities instance.
    /// If an exception occurs during the execution of ImportOrUpdateFromCsv(), it catches the exception, logs the error message, and continues without terminating the program.
    /// </remarks>
    private void ImportTagsMethod()
    {
        var startingNode = InformationModel.Get(LogicObject.GetVariable("StartingNode").Value);
        try
        {
            var utilsTags = new PlcUtilities(LogicObject, startingNode);
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Importing tags to {Log.Node(startingNode)}");
            utilsTags.ImportOrUpdateFromCsv();
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, $"Cannot complete the import process, error: {ex.Message}");
        }
    }

    /// <summary>
    /// This method exports tags from a specified node in the logic model.
    /// <example>
    /// For example:
    /// <code>
    /// ExportTagsMethod();
    /// </code>
    /// The method will log information about exporting tags from the starting node and attempt to export them as CSV.
    /// If an exception occurs during the export process, it will log an error message with the specific error details.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The method retrieves the starting node using the LogicObject's variable "StartingNode", then creates an instance of PlcUtilities for that node.
    /// It logs a success or failure message based on whether the export operation completes without errors.
    /// Any exceptions encountered are caught and logged as errors.
    /// </remarks>
    private void ExportTagsMethod()
    {
        var startingNode = InformationModel.Get(LogicObject.GetVariable("StartingNode").Value);
        try
        {
            var utilsTags = new PlcUtilities(LogicObject, startingNode);
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Exporting tags from {Log.Node(startingNode)}");
            utilsTags.ExportToCsv();
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, $"Cannot complete the export process, error: {ex.Message}");
        }
    }

    private LongRunningTask importTagsTask;
    private LongRunningTask exportTagsTask;
}

internal class PlcUtilities
{
    /// <summary>
    /// Initializes the PlcUtilities class with given logic object and starting node.
    /// Validates the station and communication driver based on the provided starting node.
    /// Sets manage subfolder value and initializes the starting node.
    /// Throws an exception if the starting node does not meet the required conditions.
    /// </summary>
    /// <param name="logicObject">Logic object containing variables.</param>
    /// <param name="startingNode">Starting node to validate against.</param>
    /// <remarks>
    /// Ensures that the starting node is either a descendant of a comm driver or a tag folder within a comm driver.
    /// Validates the CSV path by checking its existence and ensuring it's non-empty.
    /// Handles different validation scenarios such as missing CommDriver descendants, incorrect Station types,
    /// and invalid Communication Driver types.
    /// </remarks>
    public PlcUtilities(IUAObject logicObject, IUANode startingNode)
    {
        // Check CSV file path
        var csvPathVariable = logicObject.GetVariable("CsvPath");
        csvFilePath = new ResourceUri(csvPathVariable.Value).Uri;
        if (string.IsNullOrEmpty(csvFilePath))
            throw new ArgumentException("CSV file path must be non-empty");

        ValidationResultCode resultCode = ValidateStationAndCommunicationDriver(startingNode, out var driverType);
        // Check whether all nodes are instances and not types and if we are exporting PLC tags and not other variables
        if (resultCode != ValidationResultCode.Success)
        {
            switch (resultCode)
            {
                case ValidationResultCode.NothingFound:
                    throw new ArgumentException("StartingNode is not a descendant of a CommDriver, only PLC tags can be imported/exported");
                case ValidationResultCode.FoundCommStationType:
                    throw new ArgumentException("StartingNode is a descendant of a Station type, only instances are allowed for import/export");
                case ValidationResultCode.FoundCommDriverType:
                    throw new ArgumentException("StartingNode is a descendant of a Communication Driver type, only instances are allowed for import/export");
            }
        }

        driverTypeName = InformationModel.Get<CommunicationDriver>(driverType).GetType().FullName.Replace(".Driver", "");

        // Check if we are exporting a children of the Tags folder (no Types or other stuff)
        if (!IsChildOfTagsFolder(startingNode))
        {
            throw new ArgumentException("StartingNode is not a descendant of a CommDriver Tags folder, only PLC tags can be imported/exported");
        }
        SetManageSubFolderValue(logicObject);
        this.startingNode = startingNode;
    }
    public void ExportToCsv() => WriteTagsToCsv(startingNode);

    /// <summary>
    /// Imports or updates tags from a CSV file.
    /// </summary>
    /// <remarks>
    /// Reads the CSV file line by line, splits each line into values based on the specified separator,
    /// and creates or updates tags based on the provided headers.
    /// Logs the number of tags created, updated, and structures created.
    /// Handles exceptions during the import process and logs errors.
    /// </remarks>
    public void ImportOrUpdateFromCsv()
    {
        try
        {
            using var reader = new StreamReader(csvFilePath);
            var line = reader.ReadLine();
            var header = line.Split(CsvSeparator);
            while ((line = reader.ReadLine()) != null)
            {
                var values = line.Split(CsvSeparator);
                CreateOrUpdateTagFromCsvLine(values, header);
            }
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Tags updated: {tagsUpdated}");
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Tags created: {tagsCreated}");
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Tag structures created: {tagStructuresCreated}");
            if (manageSubFolders)
                Log.Info(MethodBase.GetCurrentMethod().Name, $"Folder created: {foldersCreated}");
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, ex.Message);
        }
    }

    #region private methods

    /// <summary>
    /// This method sets the value of ManageSubFolders based on the value obtained from the IUAObject's variable 'ManageSubFolders'.
    /// <example>
    /// For example:
    /// <code>
    /// IUAObject myLogicObject = new MyLogicObject();
    /// SetManageSubFolderValue(myLogicObject);
    /// </code>
    /// After execution, 'manageSubFolders' will contain the actual value of 'ManageSubFolders' from the logic object.
    /// </example>
    /// </summary>
    /// <param name="logicObject">The IUAObject instance that contains the variable 'ManageSubFolders'.</param>
    /// <remarks>
    /// The managed subfolder value is retrieved using the logicObject's variable named 'ManageSubFolders', and this value is then assigned to the 'manageSubFolders' variable.
    /// </remarks>
    private static void SetManageSubFolderValue(IUAObject logicObject)
    {
        manageSubFolders = logicObject.GetVariable("ManageSubFolders").Value;
    }

    /// <summary>
    /// Determines if the given node is a child of the Tags folder.
    /// </summary>
    /// <param name="startingNode">The node to check.</param>
    /// <returns>
    /// True if the node is a child of the Tags folder or its owner's Tags folder; otherwise, false.
    /// </returns>
    private static bool IsChildOfTagsFolder(IUANode startingNode)
    {
        return startingNode.BrowseName == "Tags" || (startingNode.NodeId != Project.Current.NodeId && IsChildOfTagsFolder(startingNode.Owner));
    }

    /// <summary>
    /// This method determines the driver type for a given node.
    /// If the node is an instance of FTOptix.CommunicationDriver.CommunicationDriver, it returns the node ID.
    /// If the node's ID matches the project's current node ID, it returns an empty NodeId.
    /// Otherwise, it recursively calls itself with the owner of the starting node until a valid driver type is found.
    /// </summary>
    /// <param name="startingNode">The starting node to determine its driver type.</param>
    /// <returns>The nodeId of the driver or an empty NodeId if no valid driver is found.</returns>
    private static NodeId GetDriverType(IUANode startingNode)
    {
        if (startingNode is FTOptix.CommunicationDriver.CommunicationDriver)
            return startingNode.NodeId;
        else if (startingNode.NodeId == Project.Current.NodeId)
            return NodeId.Empty;
        else
            return GetDriverType(startingNode.Owner);
    }

    /// <summary>
    /// Validates the station and communication driver for a given node.
    /// If the starting node is the current project's root node, it sets the communication driver node to empty and returns NothingFound.
    /// Otherwise, it calls ValidateStationAndCommunicationDriver on the owner of the starting node or validates the Communication Station type, returning Success or FoundCommStationType.
    /// In all other cases, it recursively calls itself with the owner until a valid communication driver node is found.
    /// </summary>
    /// <param name="startingNode">The starting node to validate.</param>
    /// <param name="communicationDriverNode">The resulting communication driver node.</param>
    /// <returns>A ValidationResultCode indicating whether a valid communication driver was found or not.</returns>
    private static ValidationResultCode ValidateStationAndCommunicationDriver(IUANode startingNode, out NodeId communicationDriverNode)
    {
        if (startingNode.NodeId == Project.Current.NodeId)
        {
            communicationDriverNode = NodeId.Empty;
            return ValidationResultCode.NothingFound;
        }
        else
        {
            switch (startingNode)
            {
                case FTOptix.CommunicationDriver.CommunicationStation:
                    return ValidateStationAndCommunicationDriver(startingNode.Owner, out communicationDriverNode);
                case FTOptix.CommunicationDriver.CommunicationDriver:
                    communicationDriverNode = startingNode.NodeId;
                    return ValidationResultCode.Success;
                case FTOptix.CommunicationDriver.CommunicationStationType:
                    communicationDriverNode = NodeId.Empty;
                    return ValidationResultCode.FoundCommStationType;
                case FTOptix.CommunicationDriver.CommunicationDriverType:
                    communicationDriverNode = NodeId.Empty;
                    return ValidationResultCode.FoundCommDriverType;
                default:
                    return ValidateStationAndCommunicationDriver(startingNode.Owner, out communicationDriverNode);
            }
        }
    }

    /// <summary>
    /// Creates or updates a tag from a CSV line.
    /// Parses the line into values and headers, and creates or updates the tag based on the tag type.
    /// Handles exceptions and logs errors during the process.
    /// </summary>
    /// <param name="values">Array of values representing the tag data.</param>
    /// <param name="header">Array of strings containing header information.</param>
    /// <remarks>
    /// This method checks the tag type and creates a new tag or folder accordingly.
    /// If the tag type is a structure, it generates the structure and sets its properties.
    /// If the tag type is a folder and sub-folders are managed, it creates a new folder.
    /// If the tag type is a regular tag, it generates the tag and sets its properties.
    /// Handles exceptions and logs errors during the process.
    /// </remarks>
    private void CreateOrUpdateTagFromCsvLine(string[] values, string[] header)
    {
        try
        {
            var tagTypeString = values[GetElementIndex(header, customTagsPropertiesNames[0])];
            if (tagTypeString == typeof(FTOptix.CommunicationDriver.TagStructure).FullName)
            {
                var rawArrayDimensions = GetArrayLengthString(values, header);
                var arrayDimensions = new List<uint>();
                if (rawArrayDimensions != string.Empty)
                {
                    if (rawArrayDimensions.Contains('|'))
                    {
                        foreach (var rawArrayDimension in rawArrayDimensions.Split('|'))
                        {
                            arrayDimensions.Add(uint.Parse(rawArrayDimension));
                        }
                    }
                    else
                    {
                        arrayDimensions.Add(uint.Parse(rawArrayDimensions));
                    }
                }
                var tagStructure = InformationModel.MakeVariable<TagStructure>(GetBrowseName(values, header), UAManagedCore.OpcUa.DataTypes.Structure, arrayDimensions.ToArray());
                GenerateTagStructure(values, header, tagStructure);
            }
            else if (tagTypeString == typeof(FTOptix.Core.Folder).FullName && manageSubFolders)
            {
                Folder newFolder = InformationModel.MakeObject<Folder>(GetBrowseName(values, header));
                GenerateFolder(values, header, newFolder);
            }
            else
            {
                GenerateTag(values, header, tagTypeString);
            }
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, ex.Message);
        }
    }

    /// <summary>
    /// Generates the structure for tags based on provided values and headers.
    /// Checks if an existing node exists before adding it; increments the count of created nodes.
    /// </summary>
    /// <param name="values">Array of values representing tag data.</param>
    /// <param name="header">Array of strings containing header information.</param>
    /// <param name="tagStructure">UAVariable object representing the structure to be added.</param>
    private void GenerateTagStructure(string[] values, string[] header, UAVariable tagStructure)
    {
        var tagBrowsePath = GetBrowsePath(values, header);
        var owner = GetOwnerNode(startingNode, tagBrowsePath, true);
        var alreadyExistingNode = GetAlreadyExistingNode(owner, tagStructure) != null;

        if (!alreadyExistingNode)
        {
            owner.Add(tagStructure);
            tagStructuresCreated++;
        }
    }

    /// <summary>
    /// Generates a tag based on provided values and headers.
    /// Checks if the imported tag is compatible with the current driver.
    /// If compatible, creates the tag and sets its properties.
    /// Handles exceptions and logs errors during the process.
    /// </summary>
    /// <param name="values">Array of values representing tag data.</param>
    /// <param name="header">Array of strings containing header information.</param>
    /// <param name="tagTypeString">String representing the type of tag to be created.</param>
    /// <remarks>
    /// This method checks if the imported tag is compatible with the current driver.
    /// If compatible, it creates the tag and sets its properties.
    /// Handles exceptions and logs errors during the process.
    /// </remarks>
    private void GenerateTag(string[] values, string[] header, string tagTypeString)
    {
        // Check if the imported tag is compatible with the current driver
        if (driverTypeName != tagTypeString.Replace(".Tag", ""))
        {
            if (tagTypeString != typeof(FTOptix.Core.Folder).FullName)
            {
                Log.Warning(MethodBase.GetCurrentMethod().Name, $"Tag type \"{tagTypeString}\" is incompatible with \"{driverTypeName}\", make sure to select the proper StartingNode");
            }
            return;
        }
        // Proceed with creation
        try
        {
            FTOptix.CommunicationDriver.Tag tag;
            var tagBrowseName = GetBrowseName(values, header);
            var tagBrowsePath = GetBrowsePath(values, header);
            var tagDataTypeString = GetDataTypeString(values, header);
            var tagArrayLengthString = GetArrayLengthString(values, header);

            if (tagsTypeMapping.ContainsKey(tagTypeString))
            {
                Type targetType = tagsTypeMapping.GetValueOrDefault(tagTypeString);
                QualifiedName newTagQualifiedName = new QualifiedName(tagBrowseName);
                MethodInfo makeMethod = typeof(InformationModel).GetMethod("Make").MakeGenericMethod(targetType);
                tag = (FTOptix.CommunicationDriver.Tag) makeMethod.Invoke(null, new object[] { newTagQualifiedName });
            }
            else
            {
                Log.Warning(MethodBase.GetCurrentMethod().Name, $"Tag type \"{tagTypeString}\" is not supported by this script, element will be skipped");
                return;
            }

            tag.DataType = GetOpcUaDataType(tagDataTypeString);
            if (tagArrayLengthString != string.Empty)
                SetTagArrayDimensions(tag, tagArrayLengthString);

            foreach (var property in GetTypePropertyInfos(tag.GetType()))
            {
                if (!property.CanWrite)
                    continue;

                var propertyCsvIndex = GetElementIndex(header, property.Name);
                if (propertyCsvIndex == -1)
                    continue;

                var value = values[propertyCsvIndex];
                if (string.IsNullOrEmpty(value))
                    continue;

                if (property.PropertyType.IsEnum)
                {
                    if (property.PropertyType.Name == "ValueRank")
                        continue;

                    var enumValue = Enum.Parse(property.PropertyType, value);
                    SetPropertyValue(tag, property, enumValue);
                }
                else
                {
                    switch (Type.GetTypeCode(property.PropertyType))
                    {
                        case TypeCode.Int16:
                            SetPropertyValue(tag, property.Name, short.Parse(value));
                            break;

                        case TypeCode.Int32:
                            SetPropertyValue(tag, property.Name, int.Parse(value));
                            break;

                        case TypeCode.UInt16:
                            SetPropertyValue(tag, property.Name, ushort.Parse(value));
                            break;

                        case TypeCode.UInt32:
                            SetPropertyValue(tag, property.Name, uint.Parse(value));
                            break;

                        case TypeCode.Double:
                            SetPropertyValue(tag, property.Name, double.Parse(value));
                            break;

                        case TypeCode.Byte:
                            SetPropertyValue(tag, property.Name, byte.Parse(value));
                            break;

                        case TypeCode.Boolean:
                            SetPropertyValue(tag, property.Name, bool.Parse(value));
                            break;

                        case TypeCode.String:
                            SetPropertyValue(tag, property.Name, value);
                            break;

                        default:
                            Log.Warning(MethodBase.GetCurrentMethod().Name, $"Unsupported type ({property.PropertyType.FullName}) for property {property.Name}");
                            break;
                    }
                }
            }

            var owner = GetOwnerNode(startingNode, tagBrowsePath, true);
            var alreadyExistingTag = GetAlreadyExistingNode(owner, tag);

            if (alreadyExistingTag != null)
            {
                TagsUpdate(alreadyExistingTag, tag);
                tagsUpdated++;
            }
            else
            {
                owner.Add(tag);
                tagsCreated++;
            }
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, ex.Message);
        }
    }

    /// <summary>
    /// This method creates a folder based on provided values and headers.
    /// If the folder with the given path does not exist, it adds the new folder to the existing ones.
    /// The count of successfully created folders is incremented accordingly.
    /// </summary>
    /// <param name="values">Array containing folder names or paths.</param>
    /// <param name="header">Array containing folder headers.</param>
    /// <param name="newFolder">The new folder object to be added.</param>
    /// <remarks>
    /// - Retrieves the browse path from the provided values and headers.
    /// - Determines whether an existing node with the specified path exists.
    /// - Adds the new folder to the existing nodes if no such node exists.
    /// - Increments the count of successfully created folders.
    /// </remarks>
    private void GenerateFolder(string[] values, string[] header, UAObject newFolder)
    {
        string tagBrowsePath = GetBrowsePath(values, header);
        IUANode owner = GetOwnerNode(startingNode, tagBrowsePath, true);
        bool alreadyExistingNode = GetAlreadyExistingNode(owner, newFolder) != null;

        if (!alreadyExistingNode)
        {
            owner.Add(newFolder);
            foldersCreated++;
        }
    }

    /// <summary>
    /// Sets the dimensions of the tag array based on the provided length string.
    /// If the length contains an 'array' separator, it splits the string into individual indices which are then used to set the dimensions as a tuple.
    /// Otherwise, it directly parses the single string into a single dimension and sets that as the array's size.
    /// </summary>
    /// <param name="tag">The tag object whose dimensions need to be set.</param>
    /// <param name="tagArrayLengthString">A string representing the length or lengths of the tag array.</param>
    private static void SetTagArrayDimensions(FTOptix.CommunicationDriver.Tag tag, string tagArrayLengthString)
    {
        var isDataMatrix = tagArrayLengthString.Contains(ArrayLengthSeparator);
        if (isDataMatrix)
        {
            var indexes = tagArrayLengthString.Split(ArrayLengthSeparator);
            var index0 = uint.Parse(indexes[0]);
            var index1 = uint.Parse(indexes[1]);
            tag.ArrayDimensions = new uint[] { index0, index1 };
        }
        else
        {
            var index = uint.Parse(tagArrayLengthString);
            tag.ArrayDimensions = new uint[] { index };
        }
    }

    /// <summary>
    /// Updates the properties of a destination tag based on the values from a source tag.
    /// Checks if the types of the destination and source tags match before proceeding with the update.
    /// </summary>
    /// <param name="destinationTag"> The destination tag to be updated.</param>
    /// <param name="sourceTag"> The source tag containing the new values.</param>
    private static void TagsUpdate(IUANode destinationTag, FTOptix.CommunicationDriver.Tag sourceTag)
    {
        try
        {
            var destinationValueType = ((UAManagedCore.UAVariable) destinationTag).Value.Value.GetType();
            var sourceValueType = sourceTag.Value.Value.GetType();
            if (destinationValueType != sourceValueType)
            {
                Log.Error(MethodBase.GetCurrentMethod().Name, $"Tag {destinationTag.BrowseName} cannot be updated because its type is \"{destinationValueType}\" while the imported data is declared as \"{sourceValueType}\"");
                return;
            }

            var tagProperties = GetPropertiesNamesFromTagType(sourceTag.GetType());
            foreach (var property in tagProperties)
            {
                var value = GetPropertyValue(sourceTag, property);
                if (value == null)
                    continue;

                SetPropertyValue(destinationTag, property, value);
            }
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, $"Error while updating tag \"{destinationTag.BrowseName}\", error: {ex.StackTrace} {ex.Message}");
        }
    }

    private static IUANode GetAlreadyExistingNode(IUANode tagOwner, IUANode tag) => tagOwner?.Children.FirstOrDefault(t => t.BrowseName == tag.BrowseName);

    /// <summary>
    /// This method recursively searches through an owner node tree to find the correct owner based on the provided relative path.
    /// If the owner cannot be found or generation is requested, it creates a new variable with the specified structure.
    /// </summary>
    /// <param name="startingNode">The starting node from which to search.</param>
    /// <param name="relativePath">The relative path to the desired owner node.</param>
    /// <param name="generateOwner">Indicates whether to attempt to create a new owner if not found.</param>
    /// <returns>The found owner node or the newly created one.</returns>
    private IUANode GetOwnerNode(IUANode startingNode, string relativePath, bool generateOwner)
    {
        // set the owner with starting node
        var tagOwner = startingNode;

        // if starting node is null, return null
        if (tagOwner == null)
            return null;

        // split the path string to retrieve an array with all owners of the node
        var pathElements = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Jump the first owner (the ancestral is linked to NetLogic) and check if all owners exists
        for (var i = 1; i < pathElements.Length - 1; i++)
        {
            // If the owner not exist and the flag generate is true, create a new TagStructure and add to current tagOwner
            if (tagOwner.Get(pathElements[i]) == null && generateOwner)
            {
                tagOwner.Add(InformationModel.MakeVariable<TagStructure>(pathElements[i], UAManagedCore.OpcUa.DataTypes.Structure));
                tagStructuresCreated++;
            }

            // Retrieve the sub owner by get function of actual owner
            tagOwner = tagOwner?.Get(pathElements[i]);
        }
        // return the near owner of the node
        return tagOwner;
    }

    /// <summary>
    /// This method retrieves the data type string from the provided values and headers.
    /// It checks the index of the data type in the header and returns the corresponding value from the values array.
    /// If the index is not found, it returns an empty string.
    /// </summary>
    /// <param name="values">Array of values representing the tag data.</param>
    /// <param name="header">Array of strings containing header information.</param>
    /// <returns>The data type string corresponding to the tag.</returns>
    private static int GetElementIndex(string[] array, string key) => Array.IndexOf(array, key);

    /// <summary>
    /// This method retrieves all the nodes and structures from the starting node and stores them in a CSV file.
    /// It creates a new CSV file, writes the header, and iterates through the tags and structures to write their properties to the file.
    /// </summary>
    /// <param name="startingNode">The starting node from which to retrieve tags and structures.</param> 
    private void WriteTagsToCsv(IUANode startingNode)
    {
        try
        {
            File.Create(csvFilePath).Close();
            var firstTag = GetOneOfTheTags(startingNode);
            var csvHeader = GenerateCsvHeader(firstTag);
            var tagPropertiesNames = GetTagPropertiesNames(firstTag);
            var tagsAndStructures = new ElementsToExport();
            GetTagsAndStructures(startingNode, ref tagsAndStructures);
            var tags = tagsAndStructures.TagsList;
            var tagsStructures = tagsAndStructures.StructuresList.Where(t => t.ArrayDimensions.Length == 0);
            var tagsStructureArrays = tagsAndStructures.StructuresList.Where(t => t.ArrayDimensions.Length != 0);
            var folders = tagsAndStructures.FoldersList;

            var encoding = System.Text.Encoding.Unicode;

            using (var streamWriter = new StreamWriter(csvFilePath, false, encoding))
            {
                streamWriter.WriteLine(csvHeader);
                if (manageSubFolders)
                {
                    foreach (var folder in folders)
                        WriteTagOnCsv<FTOptix.Core.Folder>(folder, tagPropertiesNames, streamWriter);
                }
                foreach (var tagStructure in tagsStructures)
                    WriteTagOnCsv<FTOptix.CommunicationDriver.TagStructure>(tagStructure, tagPropertiesNames, streamWriter);
                foreach (var tagStructureArray in tagsStructureArrays)
                    WriteTagOnCsv<FTOptix.CommunicationDriver.TagStructure>(tagStructureArray, tagPropertiesNames, streamWriter);
                foreach (var tag in tags)
                    WriteTagOnCsv<FTOptix.CommunicationDriver.Tag>(tag, tagPropertiesNames, streamWriter);
            }

            Log.Info(MethodBase.GetCurrentMethod().Name, $"Tags exported: {tags.Count}");
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Tag structures exported: {tagsStructures.Count()}");
            Log.Info(MethodBase.GetCurrentMethod().Name, $"Tag structure arrays exported: {tagsStructureArrays.Count()}");
            if (manageSubFolders)
            {
                Log.Info(MethodBase.GetCurrentMethod().Name, $"Folder exported: {folders.Count}");
            }
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, $"Error while exporting tags to CSV: {ex.Message}");
        }
    }

    /// <summary>
    /// This method writes the properties of a given tag type to a CSV file.
    /// It retrieves the property values based on the provided tag properties names and writes them to the CSV file.
    /// </summary>
    /// <typeparam name="T">The type of the tag to be written.</typeparam>
    /// <param name="type">The tag instance to be written.</param>
    /// <param name="tagPropertiesNames">The list of property names to be written.</param>
    /// <param name="sWriter">The StreamWriter instance used to write to the CSV file.</param>
    private void WriteTagOnCsv<T>(T type, List<string> tagPropertiesNames, StreamWriter sWriter)
    {
        var tRow = GetPropertyInfoFromTag<T>(type, tagPropertiesNames);
        sWriter.WriteLine(string.Join(CsvSeparator, tRow));
    }

    /// <summary>
    /// This method recursively searches for an instance of Tag within a given node or its children and returns it.
    /// If no Tag is found at the current level, it continues searching through the next child nodes until a Tag is found or all children are exhausted.
    /// </summary>
    /// <param name="startingNode">The initial node to start the search from.</param>
    /// <returns>The first Tag encountered along with its type name, or null if none is found.</returns>
    private IUANode GetOneOfTheTags(IUANode startingNode)
    {
        if (startingNode is FTOptix.CommunicationDriver.Tag)
            return startingNode;

        if (startingNode.Children.Count > 0)
        {
            return startingNode.Children.First().GetType().Name == nameof(FTOptix.CommunicationDriver.Tag) ? startingNode.Children.First() : GetOneOfTheTags(startingNode.Children.First());
        }

        return null;
    }

    /// <summary>
    /// This method retrieves the names of all non-IUAVariable property types from a given tag type.
    /// <example>
    /// For example:
    /// <code>
    /// var properties = GetPropertiesNamesFromTagType(typeof(MyClass));
    /// </code>
    /// results in <c>properties</c> containing the names of all properties that are not IUAVariable.
    /// </example>
    /// </summary>
    /// <param name="type">The tag type whose properties' names will be retrieved.</param>
    /// <returns>A HashSet containing the names of all non-IUAVariable properties from the specified type.</returns>
    /// <remarks>
    /// The method iterates through each property info for the provided type and adds the property name to the HashSet if it does not match the IUAVariable type.
    /// </remarks>
    private static HashSet<string> GetPropertiesNamesFromTagType(Type type)
    {
        var propertiesNames = new HashSet<string>();
        foreach (var p in GetTypePropertyInfos(type))
        {
            if (p.PropertyType.Name != typeof(IUAVariable).Name)
                _ = propertiesNames.Add(p.Name);
        }

        return propertiesNames;
    }

    private static PropertyInfo[] GetTypePropertyInfos(Type type) => type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    /// <summary>
    /// This method retrieves the names of properties from both custom and native tag types associated with an IUANode object.
    /// <example>
    /// For example:
    /// <code>
    /// List<string> properties = GetTagPropertiesNames(myNode);
    /// </code>
    /// results in <c>properties</c> containing the names of all properties found on either the custom or native tag type of the given node.
    /// </example>
    /// </summary>
    /// <param name="node">An IUANode object representing the node for which property names are needed.</param>
    /// <returns>
    /// A list of strings, each representing the name of a property that can be accessed via either the custom or native tag type of the provided node.
    /// </returns>
    private static List<string> GetTagPropertiesNames(IUANode node)
    {
        var tagProperties = GetPropertiesNamesFromTagType(node.GetType());
        return ComposeCustomAndNativeTagPropertiesNames(tagProperties);
    }

    /// <summary>
    /// Combines custom and native tag properties into a list of names.
    /// <example>
    /// For example:
    /// <code>
    /// var tagsPropertiesNames = ComposeCustomAndNativeTagPropertiesNames(new HashSet<string>(new[] {"customProp", "nativeProp"}));
    /// </code>
    /// results in <c>tagsPropertiesNames</c> containing the strings "customProp" and "nativeProp".
    /// </example>
    /// </summary>
    /// <param name="tagProperties">A set of tag properties.</param>
    /// <returns>A list of string names representing the combined properties.</returns>
    private static List<string> ComposeCustomAndNativeTagPropertiesNames(HashSet<string> tagProperties)
    {
        List<string> tagsPropertiesNames = new();
        tagsPropertiesNames.AddRange(customTagsPropertiesNames);
        tagsPropertiesNames.AddRange(tagProperties);
        return tagsPropertiesNames;
    }

    /// <summary>
    /// This method generates a CSV header string based on the properties of a given IUANode.
    /// It retrieves the tag properties names and joins them with a specified separator to create the header.
    /// </summary>
    /// <param name="node">The IUANode object for which the CSV header is to be generated.</param>
    private static string GenerateCsvHeader(IUANode node) => string.Join(CsvSeparator, GetTagPropertiesNames(node));

    /// <summary>
    /// This method retrieves the property information from a given tag type and its properties.
    /// It creates a dictionary to store the property names and their corresponding values.
    /// It then returns a list of strings representing the property values.
    /// </summary>
    /// <typeparam name="T">The type of the tag to retrieve properties from.</typeparam>
    /// <param name="tagType">The tag instance to retrieve properties from.</param>
    /// <param name="tagProperties">The list of property names to retrieve values for.</param>
    private List<string> GetPropertyInfoFromTag<T>(T tagType, List<string> tagProperties)
    {
        try
        {
            Dictionary<string, string> tagPropertiesDict = new();
            tagProperties = tagProperties.Distinct().ToList();

            switch (tagType)
            {
                case FTOptix.CommunicationDriver.Tag:
                    var castTagType = tagType as FTOptix.CommunicationDriver.Tag;
                    tagPropertiesDict.Add(tagProperties[0], castTagType.GetType().FullName);
                    tagPropertiesDict.Add(tagProperties[1], castTagType.BrowseName);
                    tagPropertiesDict.Add(tagProperties[2], GetBrowsePath(startingNode, castTagType, "/"));
                    tagPropertiesDict.Add(tagProperties[3], InformationModel.Get(castTagType.DataType).BrowseName);
                    string tagArrayDim;

                    if (castTagType.ArrayDimensions.Length != 0)
                    {
                        tagArrayDim = castTagType.ArrayDimensions.Length == 1
                            ? castTagType.ArrayDimensions[0].ToString()
                            : castTagType.ArrayDimensions[0].ToString() + ArrayLengthSeparator + castTagType.ArrayDimensions[1].ToString();
                    }
                    else
                    {
                        tagArrayDim = string.Empty;
                    }
                    tagPropertiesDict.Add(tagProperties[4], tagArrayDim);
                    for (var i = 5; i < tagProperties.Count; i++)
                    {
                        var property = tagProperties[i];
                        var propertyValue = GetPropertyValue(castTagType, property);
                        tagPropertiesDict.Add(property, propertyValue == null ? string.Empty : propertyValue.ToString());
                    }
                    break;

                case FTOptix.CommunicationDriver.TagStructure:
                    var tagStructure = tagType as FTOptix.CommunicationDriver.TagStructure;
                    tagPropertiesDict.Add(tagProperties[0], tagStructure.GetType().FullName);
                    tagPropertiesDict.Add(tagProperties[1], tagStructure.BrowseName);
                    tagPropertiesDict.Add(tagProperties[2], GetBrowsePath(startingNode, tagStructure, "/"));
                    tagPropertiesDict.Add(tagProperties[3], string.Empty);

                    if (tagStructure.ArrayDimensions.Length == 0)
                    {
                        tagPropertiesDict.Add(tagProperties[4], string.Empty);
                    }
                    else
                    {
                        var tagStructureArrayDim = new StringBuilder();
                        for (int i = 0; i < tagStructure.ArrayDimensions.Length; i++)
                        {
                            _ = tagStructureArrayDim.Append(tagStructure.ArrayDimensions[0]);
                            if (i != tagStructure.ArrayDimensions.Length - 1)
                            {
                                _ = tagStructureArrayDim.Append('|');
                            }
                        }
                        tagPropertiesDict.Add(tagProperties[4], tagStructureArrayDim.ToString());
                    }
                    break;

                case FTOptix.Core.Folder folderToWrite:
                    tagPropertiesDict.Add(tagProperties[0], folderToWrite.GetType().FullName);
                    tagPropertiesDict.Add(tagProperties[1], folderToWrite.BrowseName);
                    tagPropertiesDict.Add(tagProperties[2], GetBrowsePath(startingNode, folderToWrite, "/"));
                    break;
            }

            return tagPropertiesDict.Select(kv => kv.Value).ToList();
        }
        catch (Exception ex)
        {
            Log.Error(MethodBase.GetCurrentMethod().Name, ex.Message);
            return new List<string>();
        }
    }

    /// <summary>
    /// This method retrieves all tags and structures from the starting node and stores them in a list.
    /// It iterates through the children of the starting node and adds them to the list based on their type.
    /// </summary>
    /// <param name="startingNode">The starting node from which to retrieve tags and structures.</param>
    /// <param name="elementsToExport">The list to store the retrieved tags and structures.</param>
    private static void GetTagsAndStructures(IUANode startingNode, ref ElementsToExport elementsToExport)
    {
        foreach (var tag in startingNode.Children)
        {
            switch (tag)
            {
                case FTOptix.CommunicationDriver.Tag tagToAdd:
                    elementsToExport.TagsList.Add(tagToAdd);
                    break;

                case FTOptix.CommunicationDriver.TagStructure tagStructureToAdd:
                    elementsToExport.StructuresList.Add(tagStructureToAdd);
                    GetTagsAndStructures(tag, ref elementsToExport);
                    break;

                case FTOptix.Core.Folder folderToAdd:
                    if (manageSubFolders)
                    {
                        elementsToExport.FoldersList.Add(folderToAdd);
                    }
                    GetTagsAndStructures(tag, ref elementsToExport);
                    break;

                default:
                    GetTagsAndStructures(tag, ref elementsToExport);
                    break;
            }
        }
    }

    /// <summary>
    /// This method retrieves the browse name from the provided values and headers.
    /// It checks the index of the browse name in the header and returns the corresponding value from the values array.
    /// </summary>
    /// <param name="values">Array of values representing tag data.</param>
    /// <param name="header">Array of strings containing header information.</param>
    private static string GetBrowseName(string[] values, string[] header) => values[GetElementIndex(header, customTagsPropertiesNames[1])];

    /// <summary>
    /// This method constructs a browse path from a given node and its owner.
    /// If the starting node matches the specified starting node, it appends the browse name directly.
    /// Otherwise, it recursively calls itself on the owner node and concatenates the current node's browse name with the separator followed by the owner's browse name.
    /// </summary>
    /// <param name="startingNode">The starting node for the browse path.</param>
    /// <param name="uaNode">The target node whose browse path needs to be constructed.</param>
    /// <param name="separator">The separator used to concatenate nodes' browse names.</param>
    /// <returns>
    /// A string representing the complete browse path from the starting node to the target node.
    /// </returns>
    private static string GetBrowsePath(IUANode startingNode, IUANode uaNode, string separator)
    {
        var browsePath = string.Empty;
        var isStartingNode = uaNode.NodeId == startingNode.NodeId;

        return isStartingNode
            ? startingNode.BrowseName + browsePath
            : GetBrowsePath(startingNode, uaNode.Owner, separator) + separator + uaNode.BrowseName;
    }

    /// <summary>
    /// This method retrieves the browse path from the provided values and headers.
    /// It checks the index of the browse path in the header and returns the corresponding value from the values array.
    /// </summary>
    private static string GetBrowsePath(string[] values, string[] header) => values[GetElementIndex(header, customTagsPropertiesNames[2])];

    /// <summary>
    /// This method retrieves the data type (as a string) from the provided values and headers.
    /// It checks the index of the data type in the header and returns the corresponding value from the values array.
    /// </summary>
    private static string GetDataTypeString(string[] values, string[] header) => values[GetElementIndex(header, customTagsPropertiesNames[3])];

    /// <summary>
    /// This method retrieves the array length (as a string) from the provided values and headers.
    /// It checks the index of the array length in the header and returns the corresponding value from the values array.
    /// </summary>
    private static string GetArrayLengthString(string[] values, string[] header) => values[GetElementIndex(header, customTagsPropertiesNames[4])];

    /// <summary>
    /// This method sets the value of a property on a given tag.
    /// It uses reflection to find the property by name and sets its value.
    /// </summary>
    private static void SetPropertyValue(FTOptix.CommunicationDriver.Tag tag, PropertyInfo propertyInfo, object val) => SetPropertyValue(tag, propertyInfo.Name, val);

    /// <summary>
    /// This method sets the value of a property on a given tag.
    /// It uses reflection to find the property by name and sets its value.
    /// </summary>
    private static void SetPropertyValue(FTOptix.CommunicationDriver.Tag tag, string propertyName, object val) => tag.GetType().GetProperty(propertyName).SetValue(tag, val);

    /// <summary>
    /// This method sets the value of a property on a given tag.
    /// It uses reflection to find the property by name and sets its value.
    /// </summary>
    private static void SetPropertyValue(IUANode tag, string propertyName, object val) => tag.GetType().GetProperty(propertyName).SetValue(tag, val);

    /// <summary>
    /// This method retrieves a property from a given tag using reflection.
    /// It uses the property name to find the corresponding PropertyInfo object.
    /// </summary>
    private static PropertyInfo GetProperty<T>(T tag, string propertyName) => tag.GetType().GetProperty(propertyName);

    /// <summary>
    /// This method retrieves the value of a property from a given tag using reflection.
    /// It uses the property name to find the corresponding PropertyInfo object and then gets its value.
    /// </summary>
    private static object GetPropertyValue<T>(T tag, string propertyName) => GetProperty(tag, propertyName).GetValue(tag);

    /// <summary>
    /// This method retrieves an OpcUa.NodeId based on the provided tag data type string.
    /// </summary>
    /// <param name="tagDataTypeString">The string representing the tag data type.</param>
    /// <returns>An OpcUa.NodeId value or null if the specified data type does not exist in the OPC UA namespace.</returns>
    /// <remarks>
    /// The method searches for the first field with a matching name pattern within the UAManagedCore.OpcUa.DataTypes class.
    /// If found, it returns the corresponding NodeId instance; otherwise, it throws a TypeAccessException.
    /// </remarks>
    /// <example>
    /// Example usage:
    /// <code>
    /// NodeId nodeId = GetOpcUaDataType("Integer");
    /// </code>
    /// </example>
    /// <see cref="DataTypesHelper.GetDataTypeIdByName"/>
    /// <seealso cref="UAManagedCore.OpcUa.DataTypes"/>
    /// <seealso cref="NodeId"/>
    /// <seealso cref="TypeAccessException"/>
    /// <seealso cref="TagDataType"/>
    /// <seealso cref="TagNetType"/>
    private static NodeId GetOpcUaDataType(string tagDataTypeString)
    {
        // Create the regex for finding type ignoring cases
        Regex regexPath = new($@"(?i)\b{tagDataTypeString}\b");
        // With the regex check inside the Fields or OpcUA.DataType for get the NodeID of UA Type
        var nodeIdType = (NodeId) typeof(UAManagedCore.OpcUa.DataTypes).GetFields().First(x => regexPath.Match(x.Name).Success && x.FieldType == typeof(NodeId)).GetValue(null);
        // in case of success, return the NodeId
        if (nodeIdType != null)
            return nodeIdType;

        // If no native DataType could be found, try with DataTypesHelper
        var tagNetType = DataTypesHelper.GetDataTypeIdByName(tagDataTypeString) ?? throw new TypeAccessException($"Type corresponding to {tagDataTypeString} was not found in OPCUA namespace");
        return tagNetType;
    }

    #endregion private methods

    private readonly string csvFilePath;
    private readonly IUANode startingNode;
    private const string CsvSeparator = ";";
    private const string ArrayLengthSeparator = ",";
    private int tagsCreated = 0;
    private int tagsUpdated = 0;
    private int tagStructuresCreated = 0;
    private int foldersCreated = 0;
    private static bool manageSubFolders;
    private static readonly List<string> customTagsPropertiesNames = new() { "Type", "BrowseName", "BrowsePath", "NodeDataType", "ArrayLength" };
    private readonly string driverTypeName;
    private readonly Dictionary<string, Type> tagsTypeMapping = new()
    {
        { typeof(FTOptix.S7TCP.Tag).FullName, typeof(FTOptix.S7TCP.Tag) },
        { typeof(FTOptix.S7TiaProfinet.Tag).FullName, typeof(FTOptix.S7TiaProfinet.Tag) },
        { typeof(FTOptix.CODESYS.Tag).FullName, typeof(FTOptix.CODESYS.Tag) },
        { typeof(FTOptix.Modbus.Tag).FullName, typeof(FTOptix.Modbus.Tag) },
        { typeof(FTOptix.RAEtherNetIP.Tag).FullName, typeof(FTOptix.RAEtherNetIP.Tag) },
        { typeof(FTOptix.MelsecFX3U.Tag).FullName, typeof(FTOptix.MelsecFX3U.Tag) },
        { typeof(FTOptix.OmronEthernetIP.Tag).FullName, typeof(FTOptix.OmronEthernetIP.Tag) },
        { typeof(FTOptix.OmronFins.Tag).FullName, typeof(FTOptix.OmronFins.Tag) },
        { typeof(FTOptix.MelsecQ.Tag).FullName, typeof(FTOptix.MelsecQ.Tag) },
        { typeof(FTOptix.TwinCAT.Tag).FullName, typeof(FTOptix.TwinCAT.Tag) },
        { typeof(FTOptix.MicroController.Tag).FullName, typeof(FTOptix.MicroController.Tag) }
    };
    private enum ValidationResultCode
    {
        Success,
        FoundCommDriverType,
        FoundCommStationType,
        NothingFound
    }

    private struct ElementsToExport
    {
        public ElementsToExport()
        {
            TagsList = new List<Tag>();
            StructuresList = new List<TagStructure>();
            FoldersList = new List<Folder>();
        }

        public List<FTOptix.CommunicationDriver.Tag> TagsList { get; set; }
        public List<FTOptix.CommunicationDriver.TagStructure> StructuresList { get; set; }
        public List<Folder> FoldersList { get; set; }
    }
}