#region Using directives
using System;
using System.Linq;
using FTOptix.DataLogger;
using FTOptix.HMIProject;
using FTOptix.NetLogic;
using FTOptix.SQLiteStore;
using FTOptix.Store;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
#endregion

// The disk space calculator uses the SQLite specification to check the disk usage according to: https://www.sqlite.org/datatype3.html
// Each value stored in an SQLite database (or manipulated by the database engine) has one of the following storage classes:
// NULL. The value is a NULL value.
// INTEGER. The value is a signed integer, stored in 0, 1, 2, 3, 4, 6, or 8 bytes depending on the magnitude of the value.
// REAL. The value is a floating point value, stored as an 8-byte IEEE floating point number.
// TEXT. The value is a text string, stored using the database encoding (UTF-8, UTF-16BE or UTF-16LE).
// BLOB. The value is a blob of data, stored exactly as it was input.
// A storage class is more general than a datatype. The INTEGER storage class, for example, includes 7 different integer datatypes of different lengths.
// This makes a difference on disk. But as soon as INTEGER values are read off of disk and into memory for processing, they are converted to the most general datatype (8-byte signed integer).
// And so for the most part, "storage class" is indistinguishable from "datatype" and the two terms can be used interchangeably.
// Any column in an SQLite version 3 database, except an INTEGER PRIMARY KEY column, may be used to store a value of any storage class.
// All values in SQL statements, whether they are literals embedded in SQL statement text or parameters bound to precompiled SQL statements have an implicit storage class.
// Under circumstances described below, the database engine may convert values between numeric storage classes (INTEGER and REAL) and TEXT during query execution.

public class EmbeddedDatabaseSpaceCalculator : BaseNetLogic
{
    /// <summary>
    /// Initiates the calculation of disk occupation for the DataLogger.
    /// A LongRunningTask is used to run the calculation in a separate thread.
    /// This is needed to avoid blocking the UI thread.
    /// The DataLoggerObject property of the NetLogic object must be set before calling this method.
    /// </summary>
    [ExportMethod]
    public void CalculateDataLoggerDiskOccupation()
    {
        sizeCalculatorTask?.Dispose();
        sizeCalculatorTask = new LongRunningTask(CalculateDataLoggerDiskOccupationMethod, LogicObject);
        sizeCalculatorTask.Start();
    }

    /// <summary>
    /// Initiates the calculation of disk occupation for the embedded database.
    /// A LongRunningTask is used to run the calculation in a separate thread.
    /// This is needed to avoid blocking the UI thread.
    /// The EmbeddedDatabaseObject property of the NetLogic object must be set before calling this method.
    /// </summary>
    [ExportMethod]
    public void CalculateEmbeddedDatabaseDiskOccupation()
    {
        sizeCalculatorTask?.Dispose();
        sizeCalculatorTask = new LongRunningTask(CalculateEmbeddedDatabaseDiskOccupationMethod, LogicObject);
        sizeCalculatorTask.Start();
    }

    #region Private methods
    /// <summary>
    /// Calculates the disk occupation for the DataLogger.
    /// </summary>
    private void CalculateDataLoggerDiskOccupationMethod()
    {
        // Get the DataLoggerObject from the DynamicLink that was configured by the user
        NodeId loggerNodeId = LogicObject.GetVariable("DataLoggerObject").Value;
        if (loggerNodeId == null)
        {
            Log.Error("CalculateDataLoggerDiskOccupation", "DataLoggerObject does not contain a valid NodeId");
            return;
        }

        // Get the DataLoggerObject by searching with the NodeId of the DataLoggerObject
        var loggerObject = InformationModel.Get<DataLogger>(loggerNodeId);
        if (loggerObject == null)
        {
            Log.Error("CalculateDataLoggerDiskOccupation", "DataLoggerObject does not exist in the current project");
            return;
        }

        // Check if the store of the DataLogger is an instance of SQLiteStore
        var loggerStore = InformationModel.Get(loggerObject.Store);
        if (loggerStore is not SQLiteStore)
        {
            Log.Warning("CalculateDataLoggerDiskOccupation", $"The store of DataLogger '{loggerObject}' is not an instance of SQLiteStore.");
            return;
        }

        // Get the VariablesToLog from the DataLoggerObject and iterate to get their size
        var variablesToLog = loggerObject.VariablesToLog.OfType<VariableToLog>();
        Log.Debug("CalculateDataLoggerDiskOccupation", $"Found '{variablesToLog.Count()}' Variables to log");
        uint sizePerLog = 0;
        foreach (var loggedVar in variablesToLog)
        {
            sizePerLog += GetSizeOfDataType(loggedVar);
        }

        // Add the Timestamp and LocalTimestamp
        sizePerLog += 27;
        if (loggerObject.GetVariable("LogLocalTime").Value)
        {
            sizePerLog += 27;
        }
        // Adding the ID column
        sizePerLog += 8;

        // Calculate sampling time and number of samples per hour
        double samplingPeriod = loggerObject.SamplingPeriod;
        double samplesPerMin = 600000 / samplingPeriod;
        double samplesPerHour = samplesPerMin * 60;

        // Print output
        Log.Info("CalculateDataLoggerDiskOccupation.SpacePerLog", $"Logger is consuming {sizePerLog} Bytes ({ConvertBytesToLargestUnit(sizePerLog)}) every {samplingPeriod} ms");
        Log.Info("CalculateDataLoggerDiskOccupation.SpacePer5min", $"Logger will consume {sizePerLog * samplesPerMin} Bytes ({ConvertBytesToLargestUnit((uint)(sizePerLog * samplesPerMin))}) per minute");
        Log.Info("CalculateDataLoggerDiskOccupation.SpacePer1hour", $"Logger will consume {sizePerLog * samplesPerMin * 60} Bytes ({ConvertBytesToLargestUnit((uint)(sizePerLog * samplesPerHour))}) per hour");

        // Check if record limit was set and calculate the space at the limit
        uint recordLimit = loggerStore.Get<Table>($"Tables/{loggerObject.BrowseName}").RecordLimit;
        if (recordLimit > 0)
        {
            uint sizePerLogAtLimit = sizePerLog * recordLimit;
            Log.Info("CalculateDataLoggerDiskOccupation.SpacePerLogAtLimit", $"Logger will consume {sizePerLogAtLimit} Bytes ({ConvertBytesToLargestUnit(sizePerLogAtLimit)}) at the record limit ({recordLimit} rows)");
        }
        else
        {
            Log.Warning("CalculateDataLoggerDiskOccupation.SpacePerLogAtLimit", $"No record limit is set in the database table for {loggerObject.BrowseName}, this could potentially fill up the whole disk!");
        }
    }

    /// <summary>
    /// Calculates the disk occupation for the embedded database.
    /// </summary>
    private void CalculateEmbeddedDatabaseDiskOccupationMethod()
    {
        // Get the EmbeddedDatabase object from the DynamicLink that was configured by the user
        NodeId sqliteDatabaseNodeId = LogicObject.GetVariable("EmbeddedDatabaseObject").Value;
        if (sqliteDatabaseNodeId == null)
        {
            Log.Error("CalculateEmbeddedDatabaseDiskOccupation", "EmbeddedDatabaseObject does not contain a valid NodeId");
            return;
        }

        // Get the EmbeddedDatabase object by searching with the NodeId of the EmbeddedDatabase
        var sqliteDatabase = InformationModel.Get<Store>(sqliteDatabaseNodeId);
        if (sqliteDatabase == null)
        {
            Log.Error("CalculateEmbeddedDatabaseDiskOccupation", "EmbeddedDatabaseObject does not exist in the current project or is not a valid store");
            return;
        }

        // Check if the store is an instance of SQLiteStore
        if (sqliteDatabase is not SQLiteStore)
        {
            Log.Warning("CalculateEmbeddedDatabaseDiskOccupation", $"The store of DataLogger '{sqliteDatabase}' is not an instance of SQLiteStore.");
            return;
        }

        // Get the Tables from the EmbeddedDatabase and iterate to get their size
        var tables = sqliteDatabase.Tables.OfType<Table>();
        Log.Debug("CalculateEmbeddedDatabaseDiskOccupation", $"Found '{tables.Count()}' Tables");
        uint totalSizePerRow = 0;
        uint totalSizeAtLimit = 0;
        foreach (var table in tables)
        {
            uint sizePerRow = 0;
            foreach (var column in table.Columns)
            {
                sizePerRow += GetSizeOfDataType(column);
            }
            // Adding the ID column
            sizePerRow += 8;

            // Add the size of the row to the total size
            totalSizePerRow += sizePerRow;

            // Print table usage
            string infoMessage = $"Table '{table.BrowseName}' will consume {sizePerRow} Bytes ({ConvertBytesToLargestUnit(sizePerRow)}) per row";
            if (table.RecordLimit == 0)
            {
                Log.Warning("CalculateEmbeddedDatabaseDiskOccupation.TableSize", $"{infoMessage}. No record limit is set in the database table for \'{table.BrowseName}\', this could potentially fill up the whole disk!");
            }
            else
            {
                Log.Info("CalculateEmbeddedDatabaseDiskOccupation.TableSize", $"{infoMessage} and {sizePerRow * table.RecordLimit} Bytes ({ConvertBytesToLargestUnit(sizePerRow * table.RecordLimit)}) at the record limit ({table.RecordLimit} rows)");
                totalSizeAtLimit += sizePerRow * table.RecordLimit;
            }
        }

        // Print total usage
        Log.Info("CalculateEmbeddedDatabaseDiskOccupation.TotalSize", $"The total size of the database is {totalSizePerRow} Bytes ({ConvertBytesToLargestUnit(totalSizePerRow)} per row and  {totalSizeAtLimit} Bytes ({ConvertBytesToLargestUnit(totalSizeAtLimit)}) at the record limit");
    }

    /// <summary>
    /// Calculate the size of the data type of the input variable in bytes
    /// </summary>
    /// <param name="inputVariable">The variable to calculate the size of</param>
    /// <returns>The size of the data type in bytes</returns>
    private uint GetSizeOfDataType(IUAVariable inputVariable)
    {
        var dataType = GetDataTypeIfBaseDataType(inputVariable);

        if (dataType == OpcUa.DataTypes.Int16 ||
            dataType == OpcUa.DataTypes.Int32 ||
            dataType == OpcUa.DataTypes.Int64 ||
            dataType == OpcUa.DataTypes.Float ||
            dataType == OpcUa.DataTypes.Double ||
            dataType == OpcUa.DataTypes.Boolean ||
            dataType == OpcUa.DataTypes.Byte ||
            dataType == OpcUa.DataTypes.SByte ||
            dataType == OpcUa.DataTypes.UInt16 ||
            dataType == OpcUa.DataTypes.UInt32)
        {
            return 8;
        }
        else if (dataType == OpcUa.DataTypes.DateTime ||
                 dataType == OpcUa.DataTypes.UtcTime)
        {
            return 27;
        }
        else
        {
            Log.Warning("CalculateSQLiteSpace.Unknown", $"Cannot calculate space for '{inputVariable.BrowseName}', unsupported data type");
            return 0;
        }
    }

    /// <summary>
    /// If the datatype of the input variable is BaseDataType, this method will try to resolve the actual data type
    /// which is returned as NodeId to map it into FT Optix variables
    /// </summary>
    /// <param name="inputVariable">The variable to get the data type of</param>
    /// <returns>The data type of the variable</returns>
    private NodeId GetDataTypeIfBaseDataType(IUAVariable inputVariable)
    {
        // In some cases, the data type of the variable to log is BaseDataType
        // and the actual data type has to be retrieved from the dynamic link
        if (inputVariable.DataType == OpcUa.DataTypes.BaseDataType)
        {
            var dynamicLink = inputVariable.Refs.GetVariable(FTOptix.CoreBase.ReferenceTypes.HasDynamicLink);

            if (dynamicLink == null)
            {
                Log.Warning("CalculateSQLiteSpace.GetDataTypeIfBaseDataType", $"Cannot find any dynamic link for '{Log.Node(inputVariable)}', cannot retrieve original data type");
                return NodeId.Empty;
            }

            string dynamicLinkPath = (string)dynamicLink.Value;
            var targetVariable = LogicObject.Context.ResolvePath(inputVariable, dynamicLinkPath).ResolvedNode;

            if (targetVariable == null)
            {
                Log.Warning("CalculateSQLiteSpace.GetDataTypeIfBaseDataType", $"Cannot resolve source variable for '{Log.Node(inputVariable)}'");
                return NodeId.Empty;
            }

            Log.Debug("CalculateSQLiteSpace.GetDataTypeIfBaseDataType", $"Resolved path '{dynamicLinkPath}' to '{targetVariable.BrowseName}' ({targetVariable.NodeId})");
            try
            {
                return ((IUAVariable)targetVariable).DataType;
            }
            catch (Exception ex)
            {
                Log.Error("CalculateSQLiteSpace.GetDataTypeIfBaseDataType", $"Error while getting data type of {Log.Node(targetVariable)}: {ex.Message}");
                return NodeId.Empty;
            }
        }
        else
        {
            return inputVariable.DataType;
        }
    }

    /// <summary>
    /// Returns the closest unit to the input bytes
    /// </summary>
    /// <param name="fileSizeInBytes">The number of bytes</param>
    /// <returns>The closest unit to the input bytes</returns>
    public static string ConvertBytesToLargestUnit(long fileSizeInBytes)
    {
        string[] byteUnits = { "Bytes", "KB", "MB", "GB", "TB" };
        double bytesLength = fileSizeInBytes;
        int order = 0;

        while (bytesLength >= 1024 && order < byteUnits.Length - 1)
        {
            order++;
            bytesLength /= 1024;
        }

        return $"{bytesLength:0.##} {byteUnits[order]}";
    }
    #endregion

    private LongRunningTask sizeCalculatorTask;
}
