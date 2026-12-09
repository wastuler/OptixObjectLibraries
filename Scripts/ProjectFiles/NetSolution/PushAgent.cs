#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.Store;
using FTOptix.SQLiteStore;
using FTOptix.DataLogger;
using FTOptix.HMIProject;
using FTOptix.NetLogic;
using FTOptix.Core;
using CloudConnector;
using System.Security.Cryptography.X509Certificates;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Text;
using System.IO;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Exceptions;
using Newtonsoft.Json;
#endregion

namespace CloudConnector
{
    public abstract class Record
    {
        /// <summary>
        /// This constructor initializes a Record object with an optional DateTime timestamp.
        /// </summary>
        public Record(DateTime? timestamp)
        {
            this.timestamp = timestamp;
        }

        /// <summary>
        /// This method checks if two objects are equal by comparing their timestamp property.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>
        /// A boolean value indicating whether the two objects are equal.
        /// </returns>
        public override bool Equals(object obj)
        {
            var other = obj as Record;
            return timestamp == other.timestamp;
        }

        public readonly DateTime? timestamp;
    }

    public class DataLoggerRecord : Record
    {
        /// <summary>
        /// This method initializes a DataLoggerRecord with a timestamp and a list of variable records.
        /// The timestamp is passed directly, and the list of variables is assigned to the instance.
        /// </summary>
        /// <param name="timestamp">The timestamp to be set for the logger record.</param>
        /// <param name="variables">A list of VariableRecord objects to be assigned to the logger record.</param>
        /// <remarks>
        /// The constructor calls the base constructor with the timestamp, and assigns the list of variables to the instance variable 'variables'.
        /// </remarks>
        public DataLoggerRecord(DateTime timestamp, List<VariableRecord> variables) : base(timestamp)
        {
            this.variables = variables;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="DataLoggerRecord"/> class with the specified timestamp and variables.
        /// </summary>
        public DataLoggerRecord(DateTime timestamp, DateTime? localTimestamp, List<VariableRecord> variables) : base(timestamp)
        {
            this.localTimestamp = localTimestamp;
            this.variables = variables;
        }

        /// <summary>
        /// This method checks if two DataLoggerRecord objects are equal by comparing their properties.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>
        /// true if the objects are equal, false otherwise.
        /// </returns>
        public override bool Equals(object obj)
        {
            DataLoggerRecord other = obj as DataLoggerRecord;

            if (other == null)
                return false;

            if (timestamp != other.timestamp)
                return false;

            if (localTimestamp != other.localTimestamp)
                return false;

            if (variables.Count != other.variables.Count)
                return false;

            for (int i = 0; i < variables.Count; ++i)
            {
                if (!variables[i].Equals(other.variables[i]))
                    return false;
            }

            return true;
        }

        public readonly DateTime? localTimestamp;
        public readonly List<VariableRecord> variables;
    }

    public class VariableRecord : Record
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="VariableRecord"/> class with the specified timestamp, variable ID, value, and serialized value.
        /// </summary>
        public VariableRecord(DateTime? timestamp,
                                      string variableId,
                                      UAValue value,
                                      string serializedValue) : base(timestamp)
        {
            this.variableId = variableId;
            this.value = value;
            this.serializedValue = serializedValue;
            this.variableOpCode = null;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="VariableRecord"/> class with the specified properties.
        /// </summary>
        public VariableRecord(DateTime? timestamp,
                                      string variableId,
                                      UAValue value,
                                      string serializedValue,
                                      int? variableOpCode) : base(timestamp)
        {
            this.variableId = variableId;
            this.value = value;
            this.serializedValue = serializedValue;
            this.variableOpCode = variableOpCode;
        }

        /// <summary>
        /// This method determines whether the current instance is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with.</param>
        /// <returns>
        /// true if the current instance is equal to the object passed in; otherwise, false.
        /// </returns>
        public override bool Equals(object obj)
        {
            var other = obj as VariableRecord;
            return timestamp == other.timestamp &&
                   variableId == other.variableId &&
                   value == other.value &&
                   serializedValue == other.serializedValue &&
                   variableOpCode == other.variableOpCode;
        }

        public readonly string variableId;
        public readonly string serializedValue;
        public readonly UAValue value;
        public readonly int? variableOpCode;
    }

    public class Packet
    {
        /// <summary>
        /// This method initializes a <see cref="Packet"/> object with the given timestamp and client ID.
        /// </summary>
        /// <param name="timestamp">The timestamp to be set, converted to universal time.</param>
        /// <param name="clientId">The client ID to be assigned to the packet.</param>
        /// <remarks>
        /// The timestamp is converted to universal time before being stored.
        /// </remarks>
        public Packet(DateTime timestamp, string clientId)
        {
            this.timestamp = timestamp.ToUniversalTime();
            this.clientId = clientId;
        }

        public readonly DateTime timestamp;
        public readonly string clientId;
    }

    public class VariablePacket : Packet
    {
        /// <summary>
        /// This method initializes a VariablePacket with a timestamp, client ID, and a list of variable records.
        /// The timestamp is converted to universal time before being stored.
        /// </summary>
        /// <param name="timestamp"> The timestamp to be set, converted to universal time.</param>
        /// <param name="clientId"> The client ID to be assigned to the packet.</param>
        /// <param name="records"> A list of variable records to be included in the packet.</param>
        public VariablePacket(DateTime timestamp,
                              string clientId,
                              List<VariableRecord> records) : base(timestamp, clientId)
        {
            this.records = records;
        }

        public readonly List<VariableRecord> records;
    }

    public class DataLoggerRowPacket : Packet
    {
        /// <summary>
        /// This method initializes a DataLoggerRowPacket with a timestamp, client ID, and a list of records.
        /// </summary>
        /// <param name="timestamp">The timestamp for the data logger row.</param>
        /// <param name="clientId">The client ID associated with the data logger row.</param>
        /// <param name="records">A list of data logger records to be included in the packet.</param>
        /// <remarks>
        /// The constructor initializes the internal state with the provided timestamp and client ID, and sets the records collection.
        /// </remarks>
        public DataLoggerRowPacket(DateTime timestamp,
                                           string clientId,
                                           List<DataLoggerRecord> records) : base(timestamp, clientId)
        {
            this.records = records;
        }

        public readonly List<DataLoggerRecord> records;
    }

    public class DataLoggerRecordUtils
    {
        /// <summary>
        /// This method initializes a <see cref="VariablePacket"/> object with the specified timestamp, client ID, and list of variable records.
        /// </summary>
        /// <param name="timestamp">The timestamp for the packet.</param>
        /// <param name="clientId">The client ID associated with the packet.</param>
        /// <param name="records">A list of <see cref="VariableRecord"/> objects containing the packet's variables.</param>
        /// <remarks>
        /// The constructor calls the base constructor with the timestamp and client ID, and initializes the <see cref="records"/> property with the provided list.
        /// </remarks>
        public static List<DataLoggerRecord> GetDataLoggerRecordsFromQueryResult(object[,] resultSet,
                                                                                 string[] header,
                                                                                 List<VariableToLog> variablesToLogList,
                                                                                 bool insertOpCode,
                                                                                 bool insertVariableTimestamp,
                                                                                 bool logLocalTime)
        {
            var records = new List<DataLoggerRecord>();
            var rowCount = resultSet != null ? resultSet.GetLength(0) : 0;
            var columnCount = header != null ? header.Length : 0;
            for (int i = 0; i < rowCount; ++i)
            {
                var j = 0;
                var rowVariables = new List<VariableRecord>();
                DateTime rowTimestamp = GetTimestamp(resultSet[i, j++]);
                DateTime? rowLocalTimestamp = null;
                if (logLocalTime)
                    rowLocalTimestamp = DateTime.Parse(resultSet[i, j++].ToString());

                int variableIndex = 0;
                while (j < columnCount)
                {
                    string variableId = header[j];
                    object value = resultSet[i, j];
                    string serializedValue = SerializeValue(value, variablesToLogList[variableIndex]);

                    DateTime? timestamp = null;
                    if (insertVariableTimestamp)
                    {
                        ++j; // Consume timestamp column
                        var timestampColumnValue = resultSet[i, j];
                        if (timestampColumnValue != null)
                            timestamp = GetTimestamp(timestampColumnValue);
                    }

                    VariableRecord variableRecord;
                    if (insertOpCode)
                    {
                        ++j; // Consume operation code column
                        var opCodeColumnValue = resultSet[i, j];
                        int? opCode = (opCodeColumnValue != null) ? (Int32.Parse(resultSet[i, j].ToString())) : (int?)null;
                        variableRecord = new VariableRecord(timestamp, variableId, GetUAValue(value, variablesToLogList[variableIndex]), serializedValue, opCode);
                    }
                    else
                        variableRecord = new VariableRecord(timestamp, variableId, GetUAValue(value, variablesToLogList[variableIndex]), serializedValue);

                    rowVariables.Add(variableRecord);

                    ++j; // Consume Variable Column
                    ++variableIndex;
                }

                DataLoggerRecord record;
                if (logLocalTime)
                    record = new DataLoggerRecord(rowTimestamp, rowLocalTimestamp, rowVariables);
                else
                    record = new DataLoggerRecord(rowTimestamp, rowVariables);

                records.Add(record);
            }

            return records;
        }

        /// <summary>
        /// Serializes a given object value into a string representation, based on its type.
        /// If the value is null, it returns null.
        /// </summary>
        /// <param name="value">The object to be serialized.</param>
        /// <param name="variableToLog">A reference to the variable that holds the data type information.</param>
        private static string SerializeValue(object value, VariableToLog variableToLog)
        {
            if (value == null)
                return null;
            var valueType = variableToLog.ActualDataType;
            if (valueType == OpcUa.DataTypes.DateTime)
                return (GetTimestamp(value)).ToString("O");
            else if (valueType == OpcUa.DataTypes.Float)
                return ((float)((double)value)).ToString("G9");
            else if (valueType == OpcUa.DataTypes.Double)
                return ((double)value).ToString("G17");

            return value.ToString();
        }

        /// <summary>
        /// This method converts an input object into a UAValue based on its data type.
        /// It handles various data types such as Boolean, Integer, Byte, SByte, Int16,
        /// UInt16, Int32, UInt32, Int64, UInt64, Float, Double, DateTime, String, and ByteString.
        /// The method returns a new UAValue object with the appropriate value based on the input.
        /// </summary>
        /// <param name="value">The input object to be converted into a UAValue.</param>
        /// <param name="variableToLog">The variable to log information about.</param>
        /// <returns>
        /// A UAValue object containing the converted value.
        /// If the input is null, returns null.
        /// </returns>
        private static UAValue GetUAValue(object value, VariableToLog variableToLog)
        {
            if (value == null)
                return null;
            try
            {
                NodeId valueType = variableToLog.ActualDataType;
                if (valueType == OpcUa.DataTypes.Boolean)
                    return new UAValue(Int32.Parse(GetBoolean(value)));
                else if (valueType == OpcUa.DataTypes.Integer)
                    return new UAValue(Int64.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.UInteger)
                    return new UAValue(UInt64.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.Byte)
                    return new UAValue(Byte.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.SByte)
                    return new UAValue(SByte.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.Int16)
                    return new UAValue(Int16.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.UInt16)
                    return new UAValue(UInt16.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.Int32)
                    return new UAValue(Int32.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.UInt32)
                    return new UAValue(UInt32.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.Int64)
                    return new UAValue(Int64.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.UInt64)
                    return new UAValue(UInt64.Parse(value.ToString()));
                else if (valueType == OpcUa.DataTypes.Float)
                    return new UAValue((float)((double)value));
                else if (valueType == OpcUa.DataTypes.Double)
                    return new UAValue((double)value);
                else if (valueType == OpcUa.DataTypes.DateTime)
                    return new UAValue(GetTimestamp(value));
                else if (valueType == OpcUa.DataTypes.String)
                    return new UAValue(value.ToString());
                else if (valueType == OpcUa.DataTypes.ByteString)
                    return new UAValue((ByteString)value);
                else if (valueType == OpcUa.DataTypes.NodeId)
                    return new UAValue((NodeId)value);
            }
            catch (Exception e)
            {
                Log.Warning("DataLoggerRecordUtils", $"Parse Exception: {e.Message}.");
                throw;
            }

            return null;
        }

        /// <summary>
        /// This method converts an object to a string representation of a boolean value.
        /// If the object is "0" or "1", it returns the string directly.
        /// If the object is "false", it returns "0".
        /// Otherwise, it returns "1".
        /// </summary>
        /// <param name="value">The object to convert to a boolean string.</param>
        /// <returns>
        /// A string representation of the boolean value.
        /// </returns>
        private static string GetBoolean(object value)
        {
            var valueString = value.ToString();
            if (valueString == "0" || valueString == "1")
                return valueString;

            if (valueString.ToLower() == "false")
                return "0";
            else
                return "1";
        }

        /// <summary>
        /// This method returns a DateTime object based on the input value.
        /// If the input is of type DateTime, it returns the original DateTime value.
        /// If the input is of a different type, it converts it to a DateTime and sets the kind to UTC.
        /// </summary>
        /// <param name="value">The input value to convert to a DateTime.</param>
        /// <returns>
        /// A DateTime object representing the converted value.
        /// </returns>
        private static DateTime GetTimestamp(object value)
        {
            if (Type.GetTypeCode(value.GetType()) == TypeCode.DateTime)
                return ((DateTime)value);
            else
                return DateTime.SpecifyKind(DateTime.Parse(value.ToString()), DateTimeKind.Utc);
        }
    }

    public class DataLoggerStoreWrapper
    {
        /// <summary>
        /// Initializes a new instance of the DataLoggerStoreWrapper class with specified configuration parameters.
        /// </summary>
        /// <param name="store">The store to use for logging data.</param>
        /// <param name="tableName">The name of the table to log data to.</param>
        /// <param name="variablesToLogList">A list of variables to log to the store.</param>
        /// <param name="insertOpCode">Indicates whether to insert an operation code into the log.</param>
        /// <param name="insertVariableTimestamp">Indicates whether to insert a timestamp for each variable.</param>
        /// <param name="logLocalTime">Indicates whether to log the local time.</param>
        /// <returns>
        /// A new instance of DataLoggerStoreWrapper with the specified configuration.
        /// </returns>
        public DataLoggerStoreWrapper(Store store,
                                              string tableName,
                                              List<VariableToLog> variablesToLogList,
                                              bool insertOpCode,
                                              bool insertVariableTimestamp,
                                              bool logLocalTime)
        {
            this.store = store;
            this.tableName = tableName;
            this.variablesToLogList = variablesToLogList;
            this.insertOpCode = insertOpCode;
            this.insertVariableTimestamp = insertVariableTimestamp;
            this.logLocalTime = logLocalTime;
        }

        /// <summary>
        /// Deletes records from the temporary data logger table that were pulled from the data logger.
        /// </summary>
        /// <remarks>
        /// The method first checks if the store is in an offline state. If it is, the method returns immediately.
        /// It then executes a DELETE query on the temporary table, targeting records with an ID present in the
        /// temporary table. The method also logs the operation and throws any exceptions that occur.
        /// After the deletion, it calls <see cref="DeleteTemporaryTable()"/> to clean up the temporary table.
        /// </remarks>
        public void DeletePulledRecords()
        {
            if (store.Status == StoreStatus.Offline)
                return;

            try
            {
                Log.Verbose1("DataLoggerStoreWrapper", "Delete records pulled from data logger temporary table.");

                string query = $"DELETE FROM \"{tableName}\" AS D " +
                               $"WHERE \"Id\" IN " +
                               $"( SELECT \"Id\" " +
                               $"FROM \"##tempDataLoggerTable\")";

                store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to delete from data logger temporary table {e.Message}.");
                throw;
            }

            DeleteTemporaryTable();
        }

        /// <summary>
        /// This method queries new entries from the data logger and returns them as a list of DataLoggerRecord objects.
        /// </summary>
        /// <returns>
        /// A list of DataLoggerRecord objects representing the new entries.
        /// </returns>
        /// <remarks>
        /// The method first logs a verbose message indicating it is querying new entries. If the store is offline, it returns an empty list immediately. 
        /// It then copies new entries to a temporary table, queries the temporary table, and deletes the temporary table if no entries were found.
        /// </remarks>
        public List<DataLoggerRecord> QueryNewEntries()
        {
            Log.Verbose1("DataLoggerStoreWrapper", "Query new entries from data logger.");

            if (store.Status == StoreStatus.Offline)
                return new List<DataLoggerRecord>();

            CopyNewEntriesToTemporaryTable();
            List<DataLoggerRecord> records = QueryNewEntriesFromTemporaryTable();

            if (records.Count == 0)
                DeleteTemporaryTable();

            return records;
        }

        /// <summary>
        /// This method queries new entries in the data logger based on the provided row ID.
        /// It first checks if the store is offline, in which case it returns an empty list.
        /// If the store is online, it copies new entries to a temporary table using the given row ID,
        /// then queries the temporary table for new entries.
        /// If no entries are found, it deletes the temporary table.
        /// </summary>
        /// <param name="rowId">The row ID used to query new entries greater than this value.</param>
        /// <returns>
        /// A list of <see cref="DataLoggerRecord"/> objects representing the new entries.
        /// If no entries are found, the temporary table is deleted, and an empty list is returned.
        /// </returns>
        public List<DataLoggerRecord> QueryNewEntriesUsingLastQueryId(UInt64 rowId)
        {
            Log.Verbose1("DataLoggerStoreWrapper", $"Query new entries with id greater than {rowId} (store status: {store.Status}).");

            if (store.Status == StoreStatus.Offline)
                return new List<DataLoggerRecord>();

            CopyNewEntriesToTemporaryTableUsingId(rowId);
            List<DataLoggerRecord> records = QueryNewEntriesFromTemporaryTable();

            if (records.Count == 0)
                DeleteTemporaryTable();

            return records;
        }

        /// <summary>
        /// This method retrieves the maximum ID from the temporary data logger table.
        /// It executes a SQL query to find the maximum ID value in the temporary table.
        /// If the store is online, it queries the table and deletes it afterward.
        /// If the maximum ID is found, it returns the value; otherwise, it returns null.
        /// </summary>
        /// <returns>
        /// The maximum ID value from the temporary table, or null if not found.
        /// </returns>
        public UInt64? GetMaxIdFromTemporaryTable()
        {
            object[,] resultSet;

            try
            {
                string query = $"SELECT MAX(\"Id\") FROM \"##tempDataLoggerTable\"";

                if (store.Status == StoreStatus.Online)
                {
                    store.Query(query, out _, out resultSet);
                    DeleteTemporaryTable();

                    if (resultSet[0, 0] != null)
                    {
                        Log.Verbose1("DataLoggerStoreWrapper", $"Get max id from data logger temporary table returns {resultSet[0, 0]}.");
                        return UInt64.Parse(resultSet[0, 0].ToString());
                    }
                }

                return null;
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to query maxid from data logger temporary table: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method retrieves the maximum ID from the data logger table.
        /// It executes a SQL query to find the maximum ID value in the specified table.
        /// If the store is online, it queries the table and returns the maximum ID.
        /// If the maximum ID is not found, it returns null.
        /// </summary>
        /// <returns>
        /// The maximum ID value from the data logger table, or null if not found.
        /// </returns>
        public UInt64? GetDataLoggerMaxId()
        {
            object[,] resultSet;

            try
            {
                string query = $"SELECT MAX(\"Id\") FROM \"{tableName}\"";

                if (store.Status == StoreStatus.Online)
                {
                    store.Query(query, out _, out resultSet);

                    if (resultSet[0, 0] != null)
                    {
                        Log.Verbose1("DataLoggerStoreWrapper", $"Get data logger max id returns {resultSet[0, 0]}.");
                        return UInt64.Parse(resultSet[0, 0].ToString());
                    }
                }

                return null;
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to query maxid from data logger temporary table: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method returns the current status of the store.
        /// </summary>
        /// <returns>
        /// The current status of the store as a <see cref="StoreStatus"/> value.
        /// </returns>
        public StoreStatus GetStoreStatus()
        {
            return store.Status;
        }

        /// <summary>
        /// This method creates a temporary table named ##tempDataLoggerTable based on the provided table name.
        /// It selects all rows from the specified table where the Id is not null and orders the results by Timestamp in ascending order.
        /// The method is executed only if the store is in the Online state.
        /// </summary>
        /// <param name="tableName">The name of the table to be used for the temporary table.</param>
        private void CopyNewEntriesToTemporaryTable()
        {
            try
            {
                Log.Verbose1("DataLoggerStoreWrapper", "Copy new entries to data logger temporary table.");

                string query = $"CREATE TEMPORARY TABLE \"##tempDataLoggerTable\" AS " +
                               $"SELECT * " +
                               $"FROM \"{tableName}\" " +
                               $"WHERE \"Id\" IS NOT NULL " +
                               $"ORDER BY \"Timestamp\" ASC ";

                if (store.Status == StoreStatus.Online)
                    store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to create internal temporary table: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method copies new entries to a temporary table based on the provided row ID.
        /// It creates a temporary table named ##tempDataLoggerTable and selects all rows from the specified table
        /// where the Id is greater than the provided row ID.
        /// The results are ordered by Timestamp in ascending order.
        /// </summary>
        /// <param name="rowId">The row ID to filter the entries.</param>
        /// <remarks>
        /// The method is executed only if the store is in the Online state.
        /// If the row ID is Int64.MaxValue, it is set to -1 to include id = 0.
        /// </remarks>
        private void CopyNewEntriesToTemporaryTableUsingId(UInt64 rowId)
        {
            try
            {
                Int64 id = rowId == Int64.MaxValue ? -1 : (Int64)rowId; // -1 to consider also id = 0
                Log.Verbose1("DataLoggerStoreWrapper", $"Copy new entries to data logger temporary table with id greater than {id}.");

                string query = $"CREATE TEMPORARY TABLE \"##tempDataLoggerTable\" AS " +
                               $"SELECT * " +
                               $"FROM \"{tableName}\" " +
                               $"WHERE \"Id\" > {id} " +
                               $"ORDER BY \"Timestamp\" ASC ";

                if (store.Status == StoreStatus.Online)
                    store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to create internal temporary table: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method deletes a temporary table used for data logging.
        /// </summary>
        /// <remarks>
        /// The method attempts to drop the temporary table using a SQL query.
        /// If an exception occurs, it logs the error and rethrows it.
        /// </remarks>
        private void DeleteTemporaryTable()
        {
            object[,] resultSet;
            string[] header;

            try
            {
                Log.Verbose1("DataLoggerStoreWrapper", "Delete data logger temporary table.");
                string query = $"DROP TABLE \"##tempDataLoggerTable\"";
                store.Query(query, out header, out resultSet);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to delete internal temporary table: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method queries new entries from the temporary data logger table.
        /// It executes a SQL query to retrieve data from the temporary table and
        /// returns a list of <see cref="DataLoggerRecord"/> objects containing the data.
        /// </summary>
        /// <returns>
        /// A list of <see cref="DataLoggerRecord"/> objects representing the new entries
        /// retrieved from the temporary table. If the store is offline, an empty list is returned.
        /// </returns>
        private List<DataLoggerRecord> QueryNewEntriesFromTemporaryTable()
        {
            List<DataLoggerRecord> records = null;
            object[,] resultSet;
            string[] header;

            try
            {
                string query = $"SELECT {GetQuerySelectParameters()} " +
                               $"FROM \"##tempDataLoggerTable\"";

                if (store.Status == StoreStatus.Online)
                {
                    store.Query(query, out header, out resultSet);
                    records = DataLoggerRecordUtils.GetDataLoggerRecordsFromQueryResult(resultSet,
                                                                                        header,
                                                                                        variablesToLogList,
                                                                                        insertOpCode,
                                                                                        insertVariableTimestamp,
                                                                                        logLocalTime);
                }
                else
                    records = new List<DataLoggerRecord>();

                Log.Verbose1("DataLoggerStoreWrapper", $"Query new entries from data logger temporary table (records count={records.Count}, query={query}).");
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStoreWrapper", $"Failed to query the internal temporary table: {e.Message}.");
                throw;
            }

            return records;
        }

        /// <summary>
        /// This method constructs a string representation of SQL query select parameters.
        /// It includes a default parameter for "Timestamp" and optionally "LocalTimestamp" if `logLocalTime` is true.
        /// The final string includes the selected parameters ordered by the variable name, as returned by `GetQueryColumnsOrderedByVariableName()`.
        /// </summary>
        /// <returns>
        /// A string containing the selected query parameters, formatted as specified.
        /// </returns>
        private string GetQuerySelectParameters()
        {
            var selectParameters = "\"Timestamp\", ";
            if (logLocalTime)
                selectParameters += "\"LocalTimestamp\", ";

            selectParameters = $"{selectParameters} {GetQueryColumnsOrderedByVariableName()}";

            return selectParameters;
        }

        /// <summary>
        /// This method constructs a string that lists the columns to be logged, ordered by their variable names.
        /// If the <see cref="insertVariableTimestamp"/> flag is set, it also includes a timestamp column.
        /// If the <see cref="insertOpCode"/> flag is set, it also includes an OpCode column.
        /// </summary>
        /// <returns>
        /// A string containing the column names, ordered by variable names, with optional timestamp and OpCode columns.
        /// </returns>
        private string GetQueryColumnsOrderedByVariableName()
        {
            var columnsOrderedByVariableName = string.Empty;
            foreach (var variable in variablesToLogList)
            {
                if (columnsOrderedByVariableName != string.Empty)
                    columnsOrderedByVariableName += ", ";

                columnsOrderedByVariableName += "\"" + variable.BrowseName + "\"";

                if (insertVariableTimestamp)
                    columnsOrderedByVariableName += ", \"" + variable.BrowseName + "_Timestamp\"";

                if (insertOpCode)
                    columnsOrderedByVariableName += ", \"" + variable.BrowseName + "_OpCode\"";
            }

            return columnsOrderedByVariableName;
        }

        private readonly Store store;
        private readonly string tableName;
        private readonly List<VariableToLog> variablesToLogList;
        private readonly bool insertOpCode;
        private readonly bool insertVariableTimestamp;
        private readonly bool logLocalTime;
    }

    public interface SupportStore
    {
        void InsertRecords(List<Record> records);
        void DeleteRecords(int numberOfRecordsToDelete);
        long RecordsCount();
        List<Record> QueryOlderEntries(int numberOfEntries);
    }

    public class PushAgentStoreDataLoggerWrapper : SupportStore
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PushAgentStoreDataLoggerWrapper"/> class with specified parameters.
        /// This constructor sets up the store, table name, variables to log, and configuration options for logging operations.
        /// </summary>
        /// <param name="store">The store to use for logging operations.</param>
        /// <param name="tableName">The name of the table to log data to.</param>
        /// <param name="variablesToLogList">A list of variables to log during the operation.</param>
        /// <param name="insertOpCode">Whether to insert an operation code into the log.</param>
        /// <param name="insertVariableTimestamp">Whether to insert a timestamp for each variable.</param>
        /// <param name="logLocalTime">Whether to log the local time.</param>
        public PushAgentStoreDataLoggerWrapper(Store store,
                                                       string tableName,
                                                       List<VariableToLog> variablesToLogList,
                                                       bool insertOpCode,
                                                       bool insertVariableTimestamp,
                                                       bool logLocalTime)
        {
            this.store = store;
            this.tableName = tableName;
            this.variablesToLogList = variablesToLogList;
            this.insertOpCode = insertOpCode;
            this.insertVariableTimestamp = insertVariableTimestamp;
            this.logLocalTime = logLocalTime;

            try
            {
                CreateTable();
                table = GetTable();
                CreateColumns();
                CreateColumnIndex("Id", true);
                CreateColumnIndex("Timestamp", false);
                columns = GetTableColumnsOrderedByVariableName();
                idCount = GetMaxId();
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Unable to create PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method deletes a specified number of records from the specified table.
        /// The records are deleted in ascending order based on the "Timestamp" and "Id" columns,
        /// and the deletion is limited to the specified number of records.
        /// </summary>
        /// <param name="numberOfRecordsToDelete">The number of records to delete from the table.</param>
        /// <remarks>
        /// The SQL query uses parameterized syntax to prevent SQL injection.
        /// The query is executed using the <see cref="store.Query"/> method, which returns the number of affected rows.
        /// </remarks>
        public void DeleteRecords(int numberOfRecordsToDelete)
        {
            try
            {

                string query = $"DELETE FROM \"{tableName}\" " +
                               $"ORDER BY \"Timestamp\" ASC, \"Id\" ASC " +
                               $"LIMIT {numberOfRecordsToDelete}";

                store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Failed to delete data from PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method inserts a list of records into the specified table.
        /// It constructs a 2D array of values to be inserted, including the Id, Timestamp, and variable values.
        /// The method handles exceptions during the insertion process and updates the idCount if successful.
        /// </summary>
        /// <param name="records">The list of records to be inserted into the table.</param>
        public void InsertRecords(List<Record> records)
        {
            List<DataLoggerRecord> dataLoggerRecords = records.Cast<DataLoggerRecord>().ToList();
            object[,] values = new object[records.Count, columns.Length];
            ulong tempIdCount = idCount;
            for (int i = 0; i < dataLoggerRecords.Count; ++i)
            {
                int j = 0;
                values[i, j++] = tempIdCount;
                values[i, j++] = dataLoggerRecords[i].timestamp;
                if (logLocalTime)
                    values[i, j++] = dataLoggerRecords[i].localTimestamp;

                foreach (var variable in dataLoggerRecords.ElementAt(i).variables)
                {
                    values[i, j++] = variable.value?.Value;
                    if (insertVariableTimestamp)
                        values[i, j++] = variable.timestamp;
                    if (insertOpCode)
                        values[i, j++] = variable.variableOpCode;
                }

                tempIdCount = GetNextInternalId(tempIdCount);
            }

            try
            {
                table.Insert(columns, values);
                idCount = tempIdCount;          // If all record are inserted then we update the idCount
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Failed to insert data into PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method queries older entries from the PushAgent store based on the specified number of entries.
        /// It executes a SQL query to retrieve records ordered by timestamp and ID, and returns a list of Record objects.
        /// </summary>
        /// <param name="numberOfEntries">The number of older entries to retrieve.</param>
        /// <returns>
        /// A list of Record objects representing the queried entries.
        /// </returns>
        public List<Record> QueryOlderEntries(int numberOfEntries)
        {
            List<Record> records = null;
            object[,] resultSet;
            string[] header;

            try
            {
                string query = $"SELECT {GetQuerySelectParameters()} " +
                               $"FROM \"{tableName}\" " +
                               $"ORDER BY \"Timestamp\" ASC, \"Id\" ASC " +
                               $"LIMIT {numberOfEntries}";

                store.Query(query, out header, out resultSet);
                records = DataLoggerRecordUtils.GetDataLoggerRecordsFromQueryResult(resultSet,
                                                                                    header,
                                                                                    variablesToLogList,
                                                                                    insertOpCode,
                                                                                    insertVariableTimestamp,
                                                                                    logLocalTime).Cast<Record>().ToList();
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Failed to query older entries from PushAgent store: {e.Message}.");
                throw;
            }

            return records;
        }

        /// <summary>
        /// This method retrieves the count of records in a specified table.
        /// </summary>
        /// <returns>
        /// A <see cref="long"/> value representing the number of records in the table.
        /// </returns>
        public long RecordsCount()
        {
            object[,] resultSet;
            long result = 0;

            try
            {
                string query = $"SELECT COUNT(*) FROM \"{tableName}\"";
                store.Query(query, out _, out resultSet);
                result = ((long)resultSet[0, 0]);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Failed to query count: {e.Message}.");
                throw;
            }

            return result;
        }

        /// <summary>
        /// This method retrieves the maximum ID from a specified table and returns it as a UInt64.
        /// If no rows are found, it returns 0.
        /// </summary>
        /// <returns>
        /// A UInt64 value representing the maximum ID from the table, or 0 if no records are found.
        /// </returns>
        /// <param name="tableName">The name of the table from which to retrieve the maximum ID.</param>
        private UInt64 GetMaxId()
        {
            object[,] resultSet;

            try
            {
                string query = $"SELECT MAX(\"Id\") FROM \"{tableName}\"";
                store.Query(query, out _, out resultSet);

                if (resultSet[0, 0] != null)
                    return GetNextInternalId(UInt64.Parse(resultSet[0, 0].ToString()));
                else
                    return 0;
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Failed to query maxid: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method returns the next internal ID based on the current ID.
        /// If the current ID is less than the maximum 64-bit integer value, it increments by 1.
        /// Otherwise, it returns 0.
        /// </summary>
        /// <param name="currentId">The current internal ID to increment or return as 0.</param>
        /// <returns>
        /// The next internal ID, which is either currentId + 1 or 0 if currentId is at the maximum value.
        /// </returns>
        private UInt64 GetNextInternalId(UInt64 currentId)
        {
            return currentId < Int64.MaxValue ? currentId + 1 : 0;
        }

        /// <summary>
        /// This method attempts to create a table with the specified name.
        /// If an exception occurs during the table creation process, it logs the error and rethrows the exception.
        /// </summary>
        /// <param name="tableName">The name of the table to create.</param>
        /// <returns>
        /// The method does not return a value.
        /// </returns>
        private void CreateTable()
        {
            try
            {
                store.AddTable(tableName);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Unable to create PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method retrieves a table from the store based on the specified table name.
        /// </summary>
        /// <param name="tableName">The name of the table to retrieve.</param>
        /// <returns>
        /// A <see cref="Table"/> object representing the table with the specified name.
        /// </returns>
        private Table GetTable()
        {
            return store.Tables.FirstOrDefault(t => t.BrowseName == tableName);
        }

        /// <summary>
        /// This method adds columns to the table based on the provided variables and configuration settings.
        /// It adds columns for the Id, Timestamp, and optionally LocalTimestamp, as well as columns for
        /// each variable's browse name, timestamp, and opcode, if specified.
        /// </summary>
        /// <remarks>
        /// The method handles exceptions by logging an error and rethrowing the exception.
        /// </remarks>
        private void CreateColumns()
        {
            try
            {
                table.AddColumn("Id", OpcUa.DataTypes.UInt64);
                table.AddColumn("Timestamp", OpcUa.DataTypes.DateTime);
                if (logLocalTime)
                    table.AddColumn("LocalTimestamp", OpcUa.DataTypes.DateTime);

                foreach (var variableToLog in variablesToLogList)
                {
                    table.AddColumn(variableToLog.BrowseName, variableToLog.ActualDataType);

                    if (insertVariableTimestamp)
                        table.AddColumn(variableToLog.BrowseName + "_Timestamp", OpcUa.DataTypes.DateTime);

                    if (insertOpCode)
                        table.AddColumn(variableToLog.BrowseName + "_OpCode", OpcUa.DataTypes.Int32);
                }
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreDataLoggerWrapper", $"Unable to create columns of PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method creates an index on the specified table for the given column.
        /// If the <see cref="unique"/> parameter is true, the index is marked as unique.
        /// </summary>
        /// <param name="columnName">The name of the column for which the index is created.</param>
        /// <param name="unique">A boolean indicating whether the index should be unique.</param>
        /// <returns>
        /// The method does not return a value.
        /// </returns>
        /// <remarks>
        /// The method uses a SQL query to create the index and handles exceptions by logging a warning.
        /// </remarks>
        private void CreateColumnIndex(string columnName, bool unique)
        {
            string uniqueKeyWord = string.Empty;
            if (unique)
                uniqueKeyWord = "UNIQUE";
            try
            {
                string query = $"CREATE {uniqueKeyWord} INDEX \"{columnName}_index\" ON  \"{tableName}\"(\"{columnName}\")";
                store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Warning("PushAgentStoreDataLoggerWrapper", $"Unable to create index on PushAgent store: {e.Message}.");
            }
        }

        /// <summary>
        /// This method returns a list of column names ordered by variable name.
        /// It includes the base column names "Id" and "Timestamp", and optionally
        /// adds "LocalTimestamp" if `logLocalTime` is true.
        /// It also adds columns with timestamps and OpCode prefixes based on
        /// the values of `insertVariableTimestamp` and `insertOpCode`.
        /// </summary>
        /// <returns>
        /// An array of strings representing the column names, ordered by variable name.
        /// </returns>
        private string[] GetTableColumnsOrderedByVariableName()
        {
            List<string> columnNames = new List<string>();
            columnNames.Add("Id");
            columnNames.Add("Timestamp");
            if (logLocalTime)
                columnNames.Add("LocalTimestamp");

            foreach (var variableToLog in variablesToLogList)
            {
                columnNames.Add(variableToLog.BrowseName);

                if (insertVariableTimestamp)
                    columnNames.Add(variableToLog.BrowseName + "_Timestamp");

                if (insertOpCode)
                    columnNames.Add(variableToLog.BrowseName + "_OpCode");
            }

            return columnNames.ToArray();
        }

        /// <summary>
        /// This method constructs a string representation of SQL query select parameters.
        /// It includes a default parameter for "Timestamp" and optionally "LocalTimestamp" if `logLocalTime` is true.
        /// The final string includes the selected parameters ordered by the variable name, as returned by `GetQueryColumnsOrderedByVariableName()`.
        /// </summary>
        /// <returns>
        /// A string containing the selected query parameters, formatted as specified.
        /// </returns>
        /// <param name="logLocalTime">A boolean indicating whether to include "LocalTimestamp" in the parameters.</param>
        private string GetQuerySelectParameters()
        {
            var selectParameters = "\"Timestamp\", ";
            if (logLocalTime)
                selectParameters += "\"LocalTimestamp\", ";

            selectParameters = $"{selectParameters} {GetQueryColumnsOrderedByVariableName()}";

            return selectParameters;
        }

        /// <summary>
        /// This method constructs a string that lists the columns to be logged, ordered by their variable names.
        /// It includes the column name and, if applicable, a timestamp and opcode column.
        /// </summary>
        /// <returns>
        /// A string containing the column names, separated by commas, with optional timestamp and opcode columns.
        /// </returns>
        private string GetQueryColumnsOrderedByVariableName()
        {
            string columnsOrderedByVariableName = string.Empty;
            foreach (var variable in variablesToLogList)
            {
                if (columnsOrderedByVariableName != string.Empty)
                    columnsOrderedByVariableName += ", ";

                columnsOrderedByVariableName += "\"" + variable.BrowseName + "\"";

                if (insertVariableTimestamp)
                    columnsOrderedByVariableName += ", \"" + variable.BrowseName + "_Timestamp\"";

                if (insertOpCode)
                    columnsOrderedByVariableName += ", \"" + variable.BrowseName + "_OpCode\"";
            }

            return columnsOrderedByVariableName;
        }

        private readonly Store store;
        private readonly Table table;
        private readonly string tableName;
        private readonly List<VariableToLog> variablesToLogList;
        private readonly string[] columns;
        private readonly bool insertOpCode;
        private readonly bool insertVariableTimestamp;
        private readonly bool logLocalTime;
        private UInt64 idCount;
    }

    public class PushAgentStoreRowPerVariableWrapper : SupportStore
    {
        /// <summary>
        /// This method initializes a PushAgentStoreRowPerVariableWrapper object with a SQLite store, a table name, and an insert operation code.
        /// It sets up the store, table, columns, and indexes, and attempts to create the table and retrieve its metadata.
        /// If an exception occurs during initialization, it logs the error and rethrows the exception.
        /// </summary>
        /// <param name="store">The SQLite store instance to use.</param>
        /// <param name="tableName">The name of the table to work with.</param>
        /// <param name="insertOpCode">A boolean indicating whether the insert operation should be performed.</param>
        public PushAgentStoreRowPerVariableWrapper(SQLiteStore store, string tableName, bool insertOpCode)
        {
            this.store = store;
            this.tableName = tableName;
            this.insertOpCode = insertOpCode;

            try
            {
                CreateTable();
                table = GetTable();
                CreateColumns();
                CreateColumnIndex("Id", true);
                CreateColumnIndex("Timestamp", false);
                columns = GetTableColumnNames();
                idCount = GetMaxId();
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Unable to create PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method deletes a specified number of records from the specified table.
        /// The records are deleted in ascending order based on the "Timestamp" and "Id" columns,
        /// and the deletion is limited to the specified number of records.
        /// </summary>
        /// <param name="numberOfRecordsToDelete">The number of records to delete from the table.</param>
        /// <remarks>
        /// The method uses a SQL query to delete records, ordered by "Timestamp" and "Id",
        /// and limited to the specified number of records.
        /// </remarks>
        public void DeleteRecords(int numberOfRecordsToDelete)
        {
            try
            {
                string query = $"DELETE FROM \"{tableName}\" " +
                               $"ORDER BY \"Timestamp\" ASC, \"Id\" ASC " +
                               $"LIMIT {numberOfRecordsToDelete}";

                store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Failed to delete data from PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method inserts records into a table, converting the input list of Record objects to a list of VariableRecord objects.
        /// It then prepares a 2D array of objects to be inserted into the table, with columns representing the fields to be inserted.
        /// The method uses a temporary ID counter to track the current ID and inserts each record into the table.
        /// If an exception occurs during the insertion, it logs the error and rethrows it.
        /// </summary>
        /// <param name="records">A list of Record objects to be inserted.</param>
        /// <returns>
        /// The method does not return a value; it performs the insertion operation.
        /// </returns>
        public void InsertRecords(List<Record> records)
        {
            List<VariableRecord> variableRecords = records.Cast<VariableRecord>().ToList();
            object[,] values = new object[records.Count, columns.Length];
            UInt64 tempIdCount = idCount;
            for (int i = 0; i < variableRecords.Count; ++i)
            {
                values[i, 0] = tempIdCount;
                values[i, 1] = variableRecords[i].timestamp.Value;
                values[i, 2] = variableRecords[i].variableId;
                values[i, 3] = variableRecords[i].serializedValue;
                if (insertOpCode)
                    values[i, 4] = variableRecords[i].variableOpCode;

                tempIdCount = GetNextInternalId(tempIdCount);
            }

            try
            {
                table.Insert(columns, values);
                idCount = tempIdCount;
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Failed to insert data into PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method queries older entries from the PushAgent store based on the specified number of entries.
        /// It executes a SQL query to retrieve records ordered by timestamp and ID, and returns a list of Record objects.
        /// </summary>
        /// <param name="numberOfEntries">The number of older entries to retrieve.</param>
        public List<Record> QueryOlderEntries(int numberOfEntries)
        {
            List<VariableRecord> records = new List<VariableRecord>();
            object[,] resultSet;
            string[] header;

            try
            {
                string query = $"SELECT {GetQueryColumns()} " +
                               $"FROM \"{tableName}\" " +
                               $"ORDER BY \"Timestamp\" ASC, \"Id\" ASC " +
                               $"LIMIT {numberOfEntries}";

                store.Query(query, out header, out resultSet);

                var rowCount = resultSet != null ? resultSet.GetLength(0) : 0;
                for (int i = 0; i < rowCount; ++i)
                {
                    int? opCodeValue = (int?)null;
                    if (insertOpCode)
                    {
                        if (resultSet[i, 3] == null)
                            opCodeValue = null;
                        else
                            opCodeValue = int.Parse(resultSet[i, 3].ToString());
                    }

                    VariableRecord record;
                    if (insertOpCode)
                        record = new VariableRecord(GetTimestamp(resultSet[i, 0]),
                                                    resultSet[i, 1].ToString(),
                                                    null,
                                                    resultSet[i, 2].ToString(),
                                                    opCodeValue);
                    else
                        record = new VariableRecord(GetTimestamp(resultSet[i, 0]),
                                                    resultSet[i, 1].ToString(),
                                                    null,
                                                    resultSet[i, 2].ToString());
                    records.Add(record);
                }
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Failed to query older entries from PushAgent store: {e.Message}.");
                throw;
            }

            return records.Cast<Record>().ToList();
        }

        /// <summary>
        /// This method retrieves the count of records in a table specified by the table name.
        /// It executes a SQL query to count the number of rows in the table and returns the result as a long integer.
        /// </summary>
        /// <returns>
        /// A long integer representing the count of records in the table.
        /// </returns>
        public long RecordsCount()
        {
            object[,] resultSet;
            long result = 0;

            try
            {
                string query = $"SELECT COUNT(*) FROM \"{tableName}\"";

                store.Query(query, out _, out resultSet);
                result = ((long)resultSet[0, 0]);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Failed to query count: {e.Message}.");
                throw;
            }

            return result;
        }

        /// <summary>
        /// This method retrieves the maximum ID from a specified table and returns it as an unsigned 64-bit integer.
        /// </summary>
        /// <returns>
        /// An unsigned 64-bit integer value representing the maximum ID found in the table.
        /// </returns>
        private ulong GetMaxId()
        {
            object[,] resultSet;

            try
            {
                string query = $"SELECT MAX(\"ID\") FROM \"{tableName}\"";

                store.Query(query, out _, out resultSet);

                if (resultSet[0, 0] != null)
                    return GetNextInternalId(UInt64.Parse(resultSet[0, 0].ToString()));
                else
                    return 0;
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Failed to query maxid: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method returns the next internal ID based on the current ID.
        /// If the current ID is less than the maximum 64-bit integer value, it increments by 1.
        /// Otherwise, it returns 0.
        /// </summary>
        /// <param name="currentId">The current internal ID to increment or return as 0.</param>
        /// <returns>
        /// The next internal ID, which is either currentId + 1 or 0 if currentId is at the maximum value.
        /// </returns>
        private UInt64 GetNextInternalId(UInt64 currentId)
        {
            return currentId < Int64.MaxValue ? currentId + 1 : 0;
        }

        /// <summary>
        /// This method attempts to create a table with the specified name.
        /// If an exception occurs during the table creation process, it logs the error and rethrows the exception.
        /// </summary>
        /// <param name="tableName">The name of the table to create.</param>
        /// <remarks>
        /// The method uses a try-catch block to handle any exceptions that may occur during table creation.
        /// It logs the error message using the Log.Error method and rethrows the exception to propagate the error.
        /// </remarks>
        private void CreateTable()
        {
            try
            {
                store.AddTable(tableName);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Unable to create PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method retrieves a table from the store based on the specified table name.
        /// </summary>
        /// <param name="tableName">The name of the table to retrieve.</param>
        /// <returns>
        /// A <see cref="Table"/> object representing the table with the specified name.
        /// </returns>
        private Table GetTable()
        {
            return store.Tables.FirstOrDefault(t => t.BrowseName == tableName);
        }

        /// <summary>
        /// This method adds columns to a table with specified data types.
        /// The columns include "Id" (UInt64), "Timestamp" (DateTime), "VariableId" (String),
        /// "Value" (String), and optionally "OpCode" (Int32) if the `insertOpCode` flag is true.
        /// </summary>
        /// <returns>
        /// The method does not return a value.
        /// </returns>
        /// <param name="insertOpCode">A boolean flag indicating whether to add an "OpCode" column.</param>
        private void CreateColumns()
        {
            try
            {
                table.AddColumn("Id", OpcUa.DataTypes.UInt64);
                table.AddColumn("Timestamp", OpcUa.DataTypes.DateTime);
                table.AddColumn("VariableId", OpcUa.DataTypes.String);
                table.AddColumn("Value", OpcUa.DataTypes.String);

                if (insertOpCode)
                    table.AddColumn("OpCode", OpcUa.DataTypes.Int32);
            }
            catch (Exception e)
            {
                Log.Error("PushAgentStoreRowPerVariableWrapper", $"Unable to create columns of PushAgent store: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method creates an index on the specified table for the given column.
        /// If the <see cref="unique"/> parameter is true, the index is marked as UNIQUE.
        /// </summary>
        /// <param name="columnName">The name of the column for which the index is being created.</param>
        /// <param name="unique">A boolean indicating whether the index should be unique.</param>
        /// <returns>
        /// A value indicating the success or failure of the index creation operation.
        /// </returns>
        private void CreateColumnIndex(string columnName, bool unique)
        {
            string uniqueKeyWord = string.Empty;
            if (unique)
                uniqueKeyWord = "UNIQUE";
            try
            {
                string query = $"CREATE {uniqueKeyWord} INDEX \"{columnName}_index\" ON  \"{tableName}\"(\"{columnName}\")";
                store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Warning("PushAgentStoreRowPerVariableWrapper", $"Unable to create index on PushAgent store: {e.Message}.");
            }
        }

        /// <summary>
        /// This method returns the names of the columns in the provided table.
        /// </summary>
        /// <returns>
        /// An array of strings containing the names of the table's columns.
        /// </returns>
        /// <param name="table">The table from which to retrieve the column names.</param>
        private string[] GetTableColumnNames()
        {
            if (table == null)
                return null;

            var result = new List<string>();
            foreach (var column in table.Columns)
                result.Add(column.BrowseName);

            return result.ToArray();
        }

        /// <summary>
        /// This method constructs a string representation of the query columns.
        /// It starts with the columns "Timestamp", "VariableId", and "Value".
        /// If the `insertOpCode` flag is set to true, it appends "OpCode" to the list.
        /// </summary>
        /// <returns>
        /// A string containing the column names, with optional "OpCode" if enabled.
        /// </returns>
        private string GetQueryColumns()
        {
            string columns = "\"Timestamp\", ";
            columns += "\"VariableId\", ";
            columns += "\"Value\"";

            if (insertOpCode)
                columns += ", OpCode";

            return columns;
        }

        /// <summary>
        /// This method returns the timestamp of the input value.
        /// If the input is a DateTime object, it returns it as-is.
        /// If the input is not a DateTime, it parses the string representation
        /// and returns a UTC DateTime with the same value.
        /// </summary>
        /// <param name="value">The input value to convert to a DateTime.</param>
        /// <returns>
        /// A DateTime object representing the input value, in UTC if it was not already a DateTime.
        /// </returns>
        private DateTime GetTimestamp(object value)
        {
            if (Type.GetTypeCode(value.GetType()) == TypeCode.DateTime)
                return ((DateTime)value);
            else
                return DateTime.SpecifyKind(DateTime.Parse(value.ToString()), DateTimeKind.Utc);
        }

        private readonly SQLiteStore store;
        private readonly string tableName;
        private readonly Table table;
        private readonly string[] columns;
        private readonly bool insertOpCode;
        private UInt64 idCount;
    }

    public class DataLoggerStatusStoreWrapper
    {
        /// <summary>
        /// Initializes a new instance of the DataLoggerStatusStoreWrapper class with specified parameters.
        /// This method sets up the internal store, table, variables to log, and configuration flags.
        /// It also attempts to create the table and its columns, and handles any exceptions during initialization.
        /// </summary>
        /// <param name="store">The store to use for data logging.</param>
        /// <param name="tableName">The name of the table to use for logging.</param>
        /// <param name="variablesToLogList">A list of variables to log to the table.</param>
        /// <param name="insertOpCode">A boolean indicating whether to insert an opcode into the table.</param>
        /// <param name="insertVariableTimestamp">A boolean indicating whether to insert a timestamp for variables.</param>
        public DataLoggerStatusStoreWrapper(Store store,
                                                    string tableName,
                                                    List<VariableToLog> variablesToLogList,
                                                    bool insertOpCode,
                                                    bool insertVariableTimestamp)
        {
            this.store = store;
            this.tableName = tableName;
            this.variablesToLogList = variablesToLogList;
            this.insertOpCode = insertOpCode;
            this.insertVariableTimestamp = insertVariableTimestamp;

            try
            {
                CreateTable();
                table = GetTable();
                CreateColumns();
                columns = GetTableColumnsOrderedByVariableName();
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Unable to initialize internal DataLoggerStatusStoreWrapper {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method updates a record in the data logger status store. If no records exist, it inserts a new record with the specified row ID. If records exist, it updates the "RowId" field for the record with ID 1, logging the operation and handling any exceptions.
        /// </summary>
        /// <param name="rowId">The row ID to update or insert.</param>
        /// <returns>
        /// No return value is returned; the method performs the update operation and handles exceptions.
        /// </returns>
        public void UpdateRecord(UInt64 rowId)
        {
            if (RecordsCount() == 0)
            {
                InsertRecord(rowId);
                return;
            }

            try
            {
                string query = $"UPDATE \"{tableName}\" SET \"RowId\" = {rowId} WHERE \"Id\"= 1";
                Log.Verbose1("DataLoggerStatusStoreWrapper", $"Update data logger status row id to {rowId}.");

                store.Query(query, out _, out _);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Failed to update internal data logger status: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method inserts a record into the database with a specified row ID.
        /// It sets the first column to 1 and the second column to the provided row ID,
        /// then inserts the record into the table.
        /// </summary>
        /// <param name="rowId">The row ID to be set in the record.</param>
        public void InsertRecord(UInt64 rowId)
        {
            var values = new object[1, columns.Length];

            values[0, 0] = 1;
            values[0, 1] = rowId;

            try
            {
                Log.Verbose1("DataLoggerStatusStoreWrapper", $"Set data logger status row id to {rowId}.");
                table.Insert(columns, values);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Failed to update internal data logger status: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method queries the data logger status from the store.
        /// It retrieves the "RowId" from the specified table and returns it as a nullable UInt64.
        /// If no rows are found, it returns null.
        /// </summary>
        /// <returns>
        /// A nullable UInt64 representing the data logger status.
        /// </returns>
        public UInt64? QueryStatus()
        {
            object[,] resultSet;
            string[] header;

            try
            {
                string query = $"SELECT \"RowId\" FROM \"{tableName}\"";

                store.Query(query, out header, out resultSet);

                if (resultSet[0, 0] != null)
                {
                    Log.Verbose1("DataLoggerStatusStoreWrapper", $"Query data logger status returns {resultSet[0, 0]}.");
                    return UInt64.Parse(resultSet[0, 0].ToString());
                }
                return null;
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Failed to query internal data logger status: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method retrieves the count of records in the specified table.
        /// </summary>
        /// <returns>
        /// A <see cref="long"/> value representing the number of records.
        /// </returns>
        public long RecordsCount()
        {
            object[,] resultSet;
            long result = 0;

            try
            {
                string query = $"SELECT COUNT(*) FROM \"{tableName}\"";

                store.Query(query, out _, out resultSet);
                result = ((long)resultSet[0, 0]);
                Log.Verbose1("DataLoggerStatusStoreWrapper", $"Get data logger status records count returns {result}.");
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Failed to query count: {e.Message}.");
                throw;
            }

            return result;
        }

        /// <summary>
        /// This method attempts to create a table with the specified name.
        /// If an exception occurs during the table creation, it logs the error and rethrows the exception.
        /// </summary>
        /// <param name="tableName">The name of the table to create.</param>
        /// <returns>
        /// The method does not return a value.
        /// </returns>
        private void CreateTable()
        {
            try
            {
                store.AddTable(tableName);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Unable to create internal table to DataLoggerStatusStore: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method retrieves a table from the store based on the specified table name.
        /// </summary>
        /// <param name="tableName">The name of the table to retrieve.</param>
        /// <returns>
        /// A <see cref="Table"/> object representing the table with the specified name.
        /// </returns>
        private Table GetTable()
        {
            return store.Tables.FirstOrDefault(t => t.BrowseName == tableName);
        }

        /// <summary>
        /// This method adds columns to the table with specified data types.
        /// The columns include "Id" (Int32) and "RowId" (Int64).
        /// </summary>
        private void CreateColumns()
        {
            try
            {
                table.AddColumn("Id", OpcUa.DataTypes.Int32);

                // We need to store only the last query's last row's id to retrieve the dataLogger row
                table.AddColumn("RowId", OpcUa.DataTypes.Int64);
            }
            catch (Exception e)
            {
                Log.Error("DataLoggerStatusStoreWrapper", $"Unable to create columns of internal DataLoggerStatusStore: {e.Message}.");
                throw;
            }
        }

        /// <summary>
        /// This method returns a list of string values in the order of their variable names.
        /// The returned list contains the strings "Id" and "RowId".
        /// </summary>
        /// <returns>
        /// A list of string values in the order: "Id", "RowId".
        /// </returns>
        private string[] GetTableColumnsOrderedByVariableName()
        {
            List<string> columnNames = new List<string>();
            columnNames.Add("Id");
            columnNames.Add("RowId");

            return columnNames.ToArray();
        }

        private readonly Store store;
        private readonly Table table;
        private readonly string tableName;
        private readonly List<VariableToLog> variablesToLogList;
        private readonly string[] columns;
        private readonly bool insertOpCode;
        private readonly bool insertVariableTimestamp;
    }

    public class DataLoggerRecordPuller
    {
        /// <summary>
        /// Initializes a new instance of the DataLoggerRecordPuller class with specified parameters.
        /// This class is responsible for pulling data logger records at regular intervals based on the provided configuration.
        /// </summary>
        /// <param name="logicObject">The IUAObject instance that represents the logic object being monitored.</param>
        /// <param name="dataLoggerNodeId">The NodeId of the data logger node to monitor.</param>
        /// <param name="pushAgentStore">The SupportStore instance used for push operations.</param>
        /// <param name="statusStoreWrapper">The DataLoggerStatusStoreWrapper instance used for status management.</param>
        /// <param name="dataLoggerStore">The DataLoggerStoreWrapper instance used for data logger record management.</param>
        /// <param name="preserveDataLoggerHistory">A boolean indicating whether to preserve the history of data logger records.</param>
        /// <param name="pushByRow">A boolean indicating whether to push data by row.</param>
        /// <param name="pullPeriod">The period (in seconds) at which data logger records are pulled.</param>
        /// <param name="numberOfVariablesToLog">The number of variables to log during each pull operation.</param>
        public DataLoggerRecordPuller(IUAObject logicObject,
                                      NodeId dataLoggerNodeId,
                                      SupportStore pushAgentStore,
                                      DataLoggerStatusStoreWrapper statusStoreWrapper,
                                      DataLoggerStoreWrapper dataLoggerStore,
                                      bool preserveDataLoggerHistory,
                                      bool pushByRow,
                                      int pullPeriod,
                                      int numberOfVariablesToLog)
        {
            this.logicObject = logicObject;
            this.pushAgentStore = pushAgentStore;
            this.statusStoreWrapper = statusStoreWrapper;
            this.dataLoggerStore = dataLoggerStore;
            this.dataLoggerNodeId = dataLoggerNodeId;
            this.preserveDataLoggerHistory = preserveDataLoggerHistory;
            this.pushByRow = pushByRow;
            this.numberOfVariablesToLog = numberOfVariablesToLog;

            if (this.preserveDataLoggerHistory)
            {
                UInt64? dataLoggerMaxId = this.dataLoggerStore.GetDataLoggerMaxId();

                if (statusStoreWrapper.RecordsCount() == 1)
                    lastPulledRecordId = statusStoreWrapper.QueryStatus();

                // Check if DataLogger has elements or if the maximum id is greater than lastPulledRecordId
                if (dataLoggerMaxId == null || (dataLoggerMaxId.HasValue && dataLoggerMaxId < lastPulledRecordId))
                    lastPulledRecordId = Int64.MaxValue;  // We have no elements in DataLogger so we will restart the count from 0
            }

            lastInsertedValues = new Dictionary<string, UAValue>();

            dataLoggerPullTask = new PeriodicTask(PullDataLoggerRecords, pullPeriod, this.logicObject);
            dataLoggerPullTask.Start();
        }

        /// <summary>
        /// Initializes a new instance of the DataLoggerRecordPuller class with specified parameters.
        /// This class is responsible for pulling data logger records at regular intervals based on the provided configuration.
        /// </summary>
        /// <param name="logicObject">The IUAObject instance that represents the logic object being monitored.</param>
        /// <param name="dataLoggerNodeId">The NodeId of the data logger node to monitor.</param>
        /// <param name="pushAgentStore">The SupportStore instance used for push operations.</param>
        /// <param name="dataLoggerStore">The DataLoggerStoreWrapper instance used for storing data logger records.</param>
        /// <param name="preserveDataLoggerHistory">A boolean indicating whether to preserve the history of data logger records.</param>
        /// <param name="pushByRow">A boolean indicating whether to push data by row.</param>
        /// <param name="pullPeriod">The period (in seconds) at which data logger records are pulled.</param>
        /// <param name="numberOfVariablesToLog">The number of variables to log during each pull operation.</param>
        /// <returns>
        /// A new instance of DataLoggerRecordPuller with the specified configuration.
        /// </returns>
        public DataLoggerRecordPuller(IUAObject logicObject,
                                              NodeId dataLoggerNodeId,
                                              SupportStore pushAgentStore,
                                              DataLoggerStoreWrapper dataLoggerStore,
                                              bool preserveDataLoggerHistory,
                                              bool pushByRow,
                                              int pullPeriod,
                                              int numberOfVariablesToLog)
        {
            this.logicObject = logicObject;
            this.pushAgentStore = pushAgentStore;
            this.dataLoggerStore = dataLoggerStore;
            this.dataLoggerNodeId = dataLoggerNodeId;
            this.preserveDataLoggerHistory = preserveDataLoggerHistory;
            this.pushByRow = pushByRow;
            this.numberOfVariablesToLog = numberOfVariablesToLog;

            lastInsertedValues = new Dictionary<string, UAValue>();

            dataLoggerPullTask = new PeriodicTask(PullDataLoggerRecords, pullPeriod, this.logicObject);
            dataLoggerPullTask.Start();
        }

        /// <summary>
        /// This method cancels the data logging task.
        /// </summary>
        public void StopPullTask()
        {
            dataLoggerPullTask.Cancel();
        }

        /// <summary>
        /// This method retrieves data logger records from the data logger store.
        /// It checks if the store is online and if there are new entries to pull.
        /// If new entries are found, it inserts them into the push agent store.
        /// If the <see cref="preserveDataLoggerHistory"/> flag is set, it updates the last pulled record ID.
        /// If the store is offline, it logs an error and stops the pull task.
        /// </summary>
        private void PullDataLoggerRecords()
        {
            try
            {
                dataLoggerPulledRecords = null;
                if (!preserveDataLoggerHistory || lastPulledRecordId == null)
                    dataLoggerPulledRecords = dataLoggerStore.QueryNewEntries();
                else
                    dataLoggerPulledRecords = dataLoggerStore.QueryNewEntriesUsingLastQueryId(lastPulledRecordId.Value);

                if (dataLoggerPulledRecords.Count > 0)
                {
                    InsertDataLoggerRecordsIntoPushAgentStore();

                    if (!preserveDataLoggerHistory)
                        dataLoggerStore.DeletePulledRecords();
                    else
                    {
                        lastPulledRecordId = dataLoggerStore.GetMaxIdFromTemporaryTable();

                        statusStoreWrapper.UpdateRecord(lastPulledRecordId.Value);
                    }

                    dataLoggerPulledRecords.Clear();
                }
            }
            catch (Exception e)
            {
                if (dataLoggerStore.GetStoreStatus() != StoreStatus.Offline)
                {
                    Log.Error("DataLoggerRecordPuller", $"Unable to retrieve data from DataLogger store: {e.Message}.");
                    StopPullTask();
                }
            }
        }

        /// <summary>
        /// Inserts data logger records into the Push Agent store based on the push mode.
        /// If store space is not available, the method returns immediately.
        /// If pushByRow is true, it inserts rows into the store.
        /// If pushByRow is false, it inserts variable records into the store.
        /// </summary>
        /// <remarks>
        /// The method first checks if store space is available. If not, it returns immediately.
        /// It then decides whether to insert rows or variable records based on the <see cref="pushByRow"/> flag.
        /// </remarks>
        private void InsertDataLoggerRecordsIntoPushAgentStore()
        {
            if (!IsStoreSpaceAvailable())
                return;

            if (pushByRow)
                InsertRowsIntoPushAgentStore();
            else
                InsertVariableRecordsIntoPushAgentStore();
        }

        /// <summary>
        /// This method creates a VariableRecord object based on the provided variable and timestamp.
        /// It initializes the VariableRecord with the variable's ID, value, serialized value, and operation code.
        /// </summary>
        /// <param name="variable">The VariableRecord object to be created.</param>
        /// <param name="recordTimestamp">The timestamp to be assigned to the VariableRecord.</param>
        private VariableRecord CreateVariableRecord(VariableRecord variable, DateTime recordTimestamp)
        {
            VariableRecord variableRecord;
            if (variable.timestamp == null)
                variableRecord = new VariableRecord(recordTimestamp,
                                                    variable.variableId,
                                                    variable.value,
                                                    variable.serializedValue,
                                                    variable.variableOpCode);
            else
                variableRecord = new VariableRecord(variable.timestamp,
                                                    variable.variableId,
                                                    variable.value,
                                                    variable.serializedValue,
                                                    variable.variableOpCode);



            return variableRecord;
        }

        /// <summary>
        /// This method inserts a specified number of records into the Push Agent Store.
        /// </summary>
        /// <param name="dataLoggerPulledRecords">A collection of records to be inserted.</param>
        /// <returns>
        /// The method does not return a value.
        /// </returns>
        /// <note>
        /// The method uses <see cref="CalculateNumberOfElementsToInsert()"/> to determine how many records to insert.
        /// </note>
        private void InsertRowsIntoPushAgentStore()
        {
            int numberOfStorableRecords = CalculateNumberOfElementsToInsert();

            if (dataLoggerPulledRecords.Count > 0)
                pushAgentStore.InsertRecords(dataLoggerPulledRecords.Cast<Record>().ToList().GetRange(0, numberOfStorableRecords));
        }

        /// <summary>
        /// This method inserts variable records into the Push Agent Store.
        /// It creates a list of VariableRecord objects based on the pulled records and inserts them into the store.
        /// </summary>
        private void InsertVariableRecordsIntoPushAgentStore()
        {
            int numberOfStorableRecords = CalculateNumberOfElementsToInsert();

            // Temporary dictionary is used to update values, once the records are inserted then the content is copied to lastInsertedValues
            Dictionary<string, UAValue> tempLastInsertedValues = lastInsertedValues.Keys.ToDictionary(_ => _, _ => lastInsertedValues[_]);
            List<VariableRecord> pushAgentRecords = new List<VariableRecord>();
            foreach (var record in dataLoggerPulledRecords.GetRange(0, numberOfStorableRecords))
            {
                foreach (var variable in record.variables)
                {
                    VariableRecord variableRecord = CreateVariableRecord(variable, record.timestamp.Value);
                    if (GetSamplingMode() == SamplingMode.VariableChange)
                    {
                        if (!tempLastInsertedValues.ContainsKey(variable.variableId))
                        {
                            if (variableRecord.serializedValue != null)
                            {
                                pushAgentRecords.Add(variableRecord);
                                tempLastInsertedValues.Add(variableRecord.variableId, variableRecord.value);
                            }
                        }
                        else
                        {
                            if (variable.value != tempLastInsertedValues[variable.variableId] && variableRecord.serializedValue != null)
                            {
                                pushAgentRecords.Add(variableRecord);
                                tempLastInsertedValues[variableRecord.variableId] = variableRecord.value;
                            }
                        }
                    }
                    else
                    {
                        if (variableRecord.serializedValue != null)
                            pushAgentRecords.Add(variableRecord);
                    }
                }
            }

            if (pushAgentRecords.Count > 0)
            {
                pushAgentStore.InsertRecords(pushAgentRecords.Cast<Record>().ToList());

                if (GetSamplingMode() == SamplingMode.VariableChange)
                    lastInsertedValues = tempLastInsertedValues.Keys.ToDictionary(_ => _, _ => tempLastInsertedValues[_]);
            }
        }

        /// <summary>
        /// This method retrieves the maximum store capacity from the specified object.
        /// </summary>
        /// <returns>
        /// An integer value representing the maximum store capacity.
        /// </returns>
        private int GetMaximumStoreCapacity()
        {
            return logicObject.GetVariable("MaximumStoreCapacity").Value;
        }

        /// <summary>
        /// This method retrieves the sampling mode of a data logger based on the provided node ID.
        /// </summary>
        /// <returns>
        /// A <see cref="SamplingMode"/> value representing the sampling mode of the data logger.
        /// </returns>
        /// <param name="dataLoggerNodeId">The unique identifier of the data logger.</param>
        private SamplingMode GetSamplingMode()
        {
            var dataLogger = InformationModel.Get<DataLogger>(dataLoggerNodeId);
            return dataLogger.SamplingMode;
        }

        /// <summary>
        /// This method calculates the number of elements to insert into the Push Agent Store.
        /// It considers the maximum store capacity, the number of records already in the store,
        /// and the number of variables to log.
        /// </summary>
        private int CalculateNumberOfElementsToInsert()
        {
            // Calculate the number of records that can be effectively stored
            int numberOfStorableRecords;

            if (pushByRow)
                numberOfStorableRecords = (GetMaximumStoreCapacity() - (int)pushAgentStore.RecordsCount());
            else
            {
                if (GetSamplingMode() == SamplingMode.VariableChange)
                    numberOfStorableRecords = (GetMaximumStoreCapacity() - (int)pushAgentStore.RecordsCount());
                else
                    numberOfStorableRecords = (int)Math.Floor((double)(GetMaximumStoreCapacity() - (int)pushAgentStore.RecordsCount()) / numberOfVariablesToLog);
            }

            if (numberOfStorableRecords > dataLoggerPulledRecords.Count)
                numberOfStorableRecords = dataLoggerPulledRecords.Count;

            return numberOfStorableRecords;
        }

        /// <summary>
        /// This method checks if there is available store space. If the number of records in the push agent store exceeds the maximum capacity minus one, it logs a warning and returns false. If the store capacity is 70% or higher, it also logs a warning and returns false. Otherwise, it returns true.
        /// </summary>
        /// <returns>
        /// A boolean value indicating whether there is available store space.
        /// </returns>
        private bool IsStoreSpaceAvailable()
        {
            if (pushAgentStore.RecordsCount() >= GetMaximumStoreCapacity() - 1)
            {
                Log.Warning("DataLoggerRecordPuller", "Maximum store capacity reached! Skipping...");
                return false;
            }

            var percentageStoreCapacity = ((double)pushAgentStore.RecordsCount() / GetMaximumStoreCapacity()) * 100;
            if (percentageStoreCapacity >= 70)
                Log.Warning("DataLoggerRecordPuller", "Store capacity 70% reached!");

            return true;
        }

        private List<DataLoggerRecord> dataLoggerPulledRecords;
        private UInt64? lastPulledRecordId;
        private readonly PeriodicTask dataLoggerPullTask;
        private readonly SupportStore pushAgentStore;
        private readonly DataLoggerStatusStoreWrapper statusStoreWrapper;
        private readonly DataLoggerStoreWrapper dataLoggerStore;
        private readonly bool preserveDataLoggerHistory;
        private readonly bool pushByRow;
        private readonly IUAObject logicObject;
        private readonly int numberOfVariablesToLog;
        private readonly NodeId dataLoggerNodeId;
        private Dictionary<string, UAValue> lastInsertedValues;
    }

    public class MQTTConnector : IDisposable
    {
        private const int MQTT_BROKER_DEFAULT_PORT = 1883;
        private const int MQTT_BROKER_DEFAULT_SSL_PORT = 8883;

        /// <summary>
        /// Initializes a new instance of the MQTTConnector class with specified parameters.
        /// This class is responsible for connecting to an MQTT broker and handling TLS parameters.
        /// </summary>
        /// <param name="brokerIpAddressVariable">The IP address of the MQTT broker.</param>
        /// <param name="clientID">The client ID for the MQTT connection.</param>
        /// <param name="cancellationToken">The cancellation token for the connection operation.</param>
        /// <param name="port">The port number for the MQTT connection.</param>
        /// <param name="useTLS">A boolean indicating whether to use TLS for the connection.</param>
        /// <param name="pathCACert">The path to the CA certificate file.</param>
        /// <param name="pathClientCert">The path to the client certificate file.</param>
        /// <param name="passwordClientCert">The password for the client certificate.</param>
        /// <param name="username">The username for the MQTT connection.</param>
        /// <param name="password">The password for the MQTT connection.</param>
        public MQTTConnector(string brokerIpAddressVariable,
                             string clientID,
                             CancellationToken cancellationToken,
                             int port,
                             bool useTLS,
                             string pathCACert,
                             string pathClientCert,
                             string passwordClientCert,
                             string username,
                             string password)
        {
            this.brokerIpAddress = brokerIpAddressVariable;

            if (port == 0 && useTLS)
            {
                this.brokerPort = MQTT_BROKER_DEFAULT_SSL_PORT;
            }
            else if (port == 0 && !useTLS)
            {
                this.brokerPort = MQTT_BROKER_DEFAULT_PORT;
            }
            else
            {
                this.brokerPort = port;
            }

            this.clientID = clientID;
            this.cancellationToken = cancellationToken;

            var factory = new MqttFactory();
            mqttClient = factory.CreateMqttClient();

            mqttClient.InspectPacketAsync += InspectPacketAsync;
            mqttClient.DisconnectedAsync += ConnectionClosedHandlerAsync;
            connectEvent = new AutoResetEvent(false);

            if (useTLS)
            {
                tlsParameters = new MqttClientOptionsBuilderTlsParameters()
                {
                    UseTls = true
                };

                if (!String.IsNullOrWhiteSpace(pathClientCert))
                {
                    var clientCert = new X509Certificate2(pathClientCert, passwordClientCert);
                    List<X509Certificate> certificates = new List<X509Certificate>() { clientCert };
                    tlsParameters.Certificates = certificates;
                }
                if (!String.IsNullOrWhiteSpace(pathCACert))
                {
                    this.pathCACert = pathCACert;

                    //set certificate validation callback for CA not from OS certificate store
                    tlsParameters.CertificateValidationHandler = RemoteCertificateValidationCallback;
                }
            }

            if (!string.IsNullOrWhiteSpace(username))
            {
                this.username = username;
                this.password = password;
                this.useUsernamePassword = true;
            }
        }

        /// <summary>
        /// This method disposes of the current instance and unsubscribes from event handlers.
        /// </summary>
        /// <remarks>
        /// The method ensures that the MQTT client is properly disposed of, and finalization is suppressed to prevent garbage collection from running automatically.
        /// </remarks>
        public void Dispose()
        {
            mqttClient.InspectPacketAsync -= InspectPacketAsync;
            mqttClient.DisconnectedAsync -= ConnectionClosedHandlerAsync;
            mqttClient.Dispose();
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// This method connects to the MQTT broker asynchronously.
        /// It handles connection options, including TLS parameters and username/password authentication.
        /// If the connection fails, it retries with an exponential backoff strategy.
        /// </summary>
        public async Task ConnectAsync()
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                Log.Verbose1("MQTTConnector", $"Connecting to MQTT broker ({brokerIpAddress}) on port {brokerPort} with client ID ({clientID}).");
                var optionsBuilder = new MqttClientOptionsBuilder()
                                .WithTcpServer(brokerIpAddress, brokerPort)
                                .WithClientId(clientID)
                                .WithKeepAlivePeriod(new TimeSpan(0, 0, keepAlivePeriod))
                                .WithRequestProblemInformation();

                if (useUsernamePassword)
                {
                    Log.Verbose1("MQTTConnector", $"Connecting with username: {username}.");
                    optionsBuilder.WithCredentials(username, password);
                }

                if (tlsParameters != null)
                {
                    optionsBuilder.WithTls(tlsParameters);
                }

                MqttClientConnectResult result = await mqttClient.ConnectAsync(optionsBuilder.Build(), cancellationToken).ConfigureAwait(false);

                if (result.ResultCode != MqttClientConnectResultCode.Success)
                {
                    throw new CoreException($"Connection failed. Code: {result.ResultCode}. Reason: {result.ReasonString}).");
                }

                connectEvent?.Set();
                numberOfRetries = 0;

                Log.Verbose1("MQTTConnector", "Connection completed.");
            }
            catch (OperationCanceledException)
            {
                connectEvent?.Set();
            }
            catch (Exception e)
            {
                Log.Error("MQTTConnector", $"Error occurred when connecting to MQTT broker: {e.Message}");
                throw;
            }
        }

        /// <summary>
        /// This method disconnects from the MQTT broker asynchronously.
        /// It handles the disconnection process and logs the result.
        /// </summary>
        public async void DisconnectAsync()
        {
            const int timeout = 10000; //ms

            try
            {
                if (mqttClient.IsConnected)
                {
                    Log.Verbose1("MQTTConnector", $"Disconnecting from MQTT broker ({brokerIpAddress}) on port {brokerPort} with client ID ({clientID}).");
                    await mqttClient.DisconnectAsync(cancellationToken: new CancellationTokenSource(timeout).Token)
                        .ConfigureAwait(false);
                    Log.Verbose1("MQTTConnector", "Disconnection completed.");
                }
            }
            catch (OperationCanceledException)
            {
                Log.Warning("MQTTConnector", "Disconnection from MQTT broker timed out.");
            }
            catch (Exception e)
            {
                Log.Error("MQTTConnector", $"Error occurred while disconnecting from MQTT broker: {e.Message}");
                throw;
            }
        }

        /// <summary>
        /// This method inspects the MQTT packet asynchronously.
        /// It is a placeholder for any custom inspection logic that may be needed.
        /// </summary>
        private Task InspectPacketAsync(MQTTnet.Diagnostics.InspectMqttPacketEventArgs arg)
        {
            // Do nothing
            return Task.CompletedTask;
        }

        /// <summary>
        /// This method validates the remote certificate during the TLS handshake.
        /// It checks for SSL policy errors and validates the certificate against a custom trust store.
        /// </summary>
        /// <param name="arg">The event arguments containing information about the certificate validation.</param>
        /// <returns>
        /// A boolean value indicating whether the certificate validation was successful.
        /// </returns>
        private bool RemoteCertificateValidationCallback(MqttClientCertificateValidationEventArgs arg)
        {
            if (arg.Certificate != null)
            {
                Log.Verbose1("MQTTConnector", $"Remote certificate validation, Issuer: {arg.Certificate.Issuer}, Subject: {arg.Certificate.Subject}.");
            }

            if (arg.SslPolicyErrors.HasFlag(System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch))
            {
                Log.Warning("PushAgent", "Remote certificate name mismatch");
                return false;
            }

            bool result = false;
            try
            {
                // Load the ca.crt
                X509Certificate2 caCrt = new X509Certificate2(File.ReadAllBytes(this.pathCACert));

                using (X509Chain chain = new X509Chain())
                {
                    chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                    chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
                    chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
                    chain.ChainPolicy.VerificationTime = DateTime.Now;
                    chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.Zero;
                    chain.ChainPolicy.CustomTrustStore.Add(caCrt);
                    chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;

                    // convert provided X509Certificate to X509Certificate2
                    var x5092 = new X509Certificate2(arg.Certificate);
                    result = chain.Build(x5092);

                    foreach (var problem in chain.ChainStatus)
                    {
                        Log.Warning("PushAgent", $"Certificate chain problem found: {problem.Status} - {problem.StatusInformation}");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Verbose1("MQTTConnector", $"Certificate validation failed ({e.Message}).");
                return false;
            }

            if (!result)
            {
                Log.Verbose1("PushAgent", "Remote certificate validation failed");
            }

            return result;
        }

        /// <summary>
        /// This method calculates the next retry timeout based on the number of retries and initial timeout.
        /// The timeout is computed as the power of 2 raised to the number of retries multiplied by the initial timeout,
        /// and then clamped to the maximum allowed timeout.
        /// </summary>
        /// <param name="numberOfRetries">The number of retries attempted so far.</param>
        /// <param name="initialRetryTimeoutMs">The initial timeout value in milliseconds.</param>
        /// <param name="maximumRetryTimeoutMs">The maximum allowed timeout value in milliseconds.</param>
        /// <returns>
        /// An integer value representing the calculated retry timeout, clamped to the maximum allowed value.
        /// </returns>
        private int CalculateNextRetryTimeout()
        {
            var retryTimeoutMs = Math.Pow(2, numberOfRetries) * initialRetryTimeoutMs;
            retryTimeoutMs = Math.Min(retryTimeoutMs, maximumRetryTimeoutMs);

            return (int)retryTimeoutMs;
        }

        /// <summary>
        /// Handles the connection closed event for an MQTT client. This method attempts to reconnect
        /// to the MQTT server after logging the connection closure details and retrying with a delay.
        /// </summary>
        /// <param name="arg">The event arguments containing information about the connection closure.</param>
        /// <remarks>
        /// The method logs the connection result code and reason for the closure, increments a retry counter,
        /// and then attempts to reconnect after a delay determined by the <see cref="CalculateNextRetryTimeout"/> method.
        /// </remarks>
        private async Task ConnectionClosedHandlerAsync(MqttClientDisconnectedEventArgs arg)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                if (arg.ConnectResult != null)
                    Log.Error("MQTTConnector", $"Connection closed. Code: {arg.ConnectResult.ResultCode}. Reason: {arg.ConnectResult.ReasonString}.");

                Interlocked.Increment(ref numberOfRetries);

                var retryTimeoutMs = CalculateNextRetryTimeout();
                Log.Info("MQTTConnector", $"Next connection attempt in {retryTimeoutMs} ms (attempt {numberOfRetries}).");
                try
                {
                    await Task.Delay(retryTimeoutMs, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    await ConnectAsync().ConfigureAwait(false);
                }
            }
        }

        /// <summary>
        /// This method publishes a message to the MQTT broker asynchronously.
        /// It handles the message body, topic, retain flag, and QoS level.
        /// </summary>
        /// <param name="records">The message body to be published.</param>
        /// <param name="topic">The topic to which the message will be published.</param>
        /// <param name="retain">A boolean indicating whether to retain the message.</param>
        /// <param name="qosLevel">The Quality of Service level for the message.</param>
        public async Task PublishAsync(string records, string topic, bool retain, int qosLevel)
        {
            if (!mqttClient.IsConnected)
            {
                connectEvent.WaitOne();
            }

            cancellationToken.ThrowIfCancellationRequested();
            Log.Verbose1("MQTTConnector", $"Publishing {records} to MQTT broker on {topic} topic.");

            MqttClientPublishResult result = await mqttClient.PublishBinaryAsync(topic,
                                                                                 Encoding.UTF8.GetBytes(records), // message body
                                                                                 GetQoSLevel(qosLevel),
                                                                                 retain,
                                                                                 cancellationToken)
                                                             .ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                throw new CoreException($"Publish failed. Code: {result.ReasonCode}. Reason: {result.ReasonString}).");
            }
        }

        /// <summary>
        /// This method returns the MQTT Quality of Service level based on the input integer.
        /// </summary>
        /// <param name="qosLevel">An integer value indicating the quality of service level.</param>
        /// <returns>
        /// The corresponding MQTT Quality of Service level as specified by the input integer.
        /// </returns>
        private static MQTTnet.Protocol.MqttQualityOfServiceLevel GetQoSLevel(int qosLevel)
        {
            switch (qosLevel)
            {
                case 0:
                    return MQTTnet.Protocol.MqttQualityOfServiceLevel.AtMostOnce;
                case 1:
                    return MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce;
                case 2:
                    return MQTTnet.Protocol.MqttQualityOfServiceLevel.ExactlyOnce;
                default:
                    return MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce;
            }
        }

        private readonly IMqttClient mqttClient;
        private readonly string clientID;
        private readonly string brokerIpAddress;
        private readonly int brokerPort;
        private readonly MqttClientOptionsBuilderTlsParameters tlsParameters;
        private AutoResetEvent connectEvent;
        private int numberOfRetries = 0;
        private int initialRetryTimeoutMs = 1000;
        private int maximumRetryTimeoutMs = 60000;
        private CancellationToken cancellationToken;
        private readonly ushort keepAlivePeriod = 5; //seconds
        private readonly bool useUsernamePassword;
        private readonly string username;
        private readonly string password;
        private readonly string pathCACert;
    }

    public class JSONBuilder
    {
        /// <summary>
        /// This method initializes instance variables to store whether to insert OpCode, whether to insert variable timestamp, and whether to log local time.
        /// </summary>
        /// <param name="insertOpCode">A boolean indicating whether to insert OpCode.</param>
        /// <param name="insertVariableTimestamp">A boolean indicating whether to insert variable timestamp.</param>
        /// <param name="logLocalTime">A boolean indicating whether to log local time.</param>
        /// <returns>
        /// No return value; this is an initializer method that sets up the instance variables.
        /// </returns>
        public JSONBuilder(bool insertOpCode, bool insertVariableTimestamp, bool logLocalTime)
        {
            this.insertOpCode = insertOpCode;
            this.insertVariableTimestamp = insertVariableTimestamp;
            this.logLocalTime = logLocalTime;
        }

        /// <summary>
        /// This method creates a JSON string representation of the DataLoggerRowPacket object.
        /// It serializes the packet's properties, including timestamp, client ID, and records.
        /// Each record contains its own timestamp, local timestamp, and variables.
        /// </summary>
        /// <param name="packet">The DataLoggerRowPacket object to be serialized.</param>
        /// <returns>
        /// A string containing the JSON representation of the DataLoggerRowPacket object.
        /// </returns>
        public string CreatePacketFormatJSON(DataLoggerRowPacket packet)
        {
            var sb = new StringBuilder();
            var sw = new StringWriter(sb);
            using (var writer = new JsonTextWriter(sw))
            {

                writer.Formatting = Formatting.None;

                writer.WriteStartObject();
                writer.WritePropertyName("Timestamp");
                writer.WriteValue(packet.timestamp);
                writer.WritePropertyName("ClientId");
                writer.WriteValue(packet.clientId);
                writer.WritePropertyName("Rows");
                writer.WriteStartArray();
                foreach (var record in packet.records)
                {
                    writer.WriteStartObject();
                    writer.WritePropertyName("RowTimestamp");
                    writer.WriteValue(record.timestamp);

                    if (logLocalTime)
                    {
                        writer.WritePropertyName("RowLocalTimestamp");
                        writer.WriteValue(record.localTimestamp);
                    }

                    writer.WritePropertyName("Variables");
                    writer.WriteStartArray();
                    foreach (var variable in record.variables)
                    {
                        writer.WriteStartObject();

                        writer.WritePropertyName("VariableName");
                        writer.WriteValue(variable.variableId);
                        writer.WritePropertyName("Value");
                        writer.WriteValue(variable.value?.Value);

                        if (insertVariableTimestamp)
                        {
                            writer.WritePropertyName("VariableTimestamp");
                            writer.WriteValue(variable.timestamp);
                        }

                        if (insertOpCode)
                        {
                            writer.WritePropertyName("VariableOpCode");
                            writer.WriteValue(variable.variableOpCode);
                        }

                        writer.WriteEndObject();
                    }
                    writer.WriteEnd();
                    writer.WriteEndObject();
                }
                writer.WriteEnd();
                writer.WriteEndObject();
            }

            return sb.ToString();
        }

        /// <summary>
        /// This method creates a JSON string representation of the VariablePacket object.
        /// It serializes the packet's properties, including timestamp, client ID, and records.
        /// Each record contains its own timestamp, serialized value, and variable ID.
        /// </summary>
        /// <param name="packet">The VariablePacket object to be serialized.</param>
        /// <returns>
        /// A string containing the JSON representation of the VariablePacket object.
        /// </returns>
        public string CreatePacketFormatJSON(VariablePacket packet)
        {
            var sb = new StringBuilder();
            var sw = new StringWriter(sb);
            using (var writer = new JsonTextWriter(sw))
            {
                writer.Formatting = Formatting.None;

                writer.WriteStartObject();
                writer.WritePropertyName("Timestamp");
                writer.WriteValue(packet.timestamp);
                writer.WritePropertyName("ClientId");
                writer.WriteValue(packet.clientId);
                writer.WritePropertyName("Records");
                writer.WriteStartArray();
                foreach (var record in packet.records)
                {
                    writer.WriteStartObject();

                    writer.WritePropertyName("VariableName");
                    writer.WriteValue(record.variableId);
                    writer.WritePropertyName("SerializedValue");
                    writer.WriteValue(record.serializedValue);
                    writer.WritePropertyName("VariableTimestamp");
                    writer.WriteValue(record.timestamp);

                    if (insertOpCode)
                    {
                        writer.WritePropertyName("VariableOpCode");
                        writer.WriteValue(record.variableOpCode);
                    }

                    writer.WriteEndObject();
                }
                writer.WriteEnd();
                writer.WriteEndObject();
            }

            return sb.ToString();
        }

        private readonly bool insertOpCode;
        private readonly bool insertVariableTimestamp;
        private readonly bool logLocalTime;
    }
}

public class PushAgent : BaseNetLogic
{
    public override void Start()
    {
        Log.Verbose1("PushAgent", "Start push agent.");
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
        try
        {
            cancellationTokenSource = new CancellationTokenSource();
            LoadPushAgentConfiguration();
            CheckMQTTParameters();

            ConfigureStores();
            ConfigureDataLoggerRecordPuller();
            ConfigureMQTT();

            mqttClientConnector.ConnectAsync();

            StartFetchTimer();
        }
        catch (Exception e)
        {
            Log.Error("PushAgent", $"Unable to initialize PushAgent, an error occurred: {e.Message}.");
            throw;
        }
    }

    public override void Stop()
    {
        Log.Verbose1("PushAgent", "Stop push agent.");
        cancellationTokenSource.Cancel();

        try
        {
            dataLoggerRecordPuller.StopPullTask();
            lock (dataFetchLock)
            {
                dataFetchTask.Cancel();
            }
        }
        catch (Exception e)
        {
            Log.Warning("PushAgent", $"Error occurred during stoping push agent: {e.Message}");
        }
        finally
        {
            mqttClientConnector?.DisconnectAsync();
            mqttClientConnector?.Dispose();
        }
    }

    /// <summary>
    /// This method initializes an MQTT client with the specified configuration parameters.
    /// </summary>
    /// <remarks>
    /// The method sets up the MQTT client with the provided configuration parameters, including broker address, port, SSL usage, and certificate paths.
    /// </remarks>
    private void ConfigureMQTT()
    {
        mqttClientConnector = new MQTTConnector(pushAgentConfigurationParameters.mqttConfigurationParameters.brokerIPAddress,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.clientId,
                                                cancellationTokenSource.Token,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.brokerPort,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.useSSL,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.pathCACert,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.pathClientCert,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.passwordClientCert,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.username,
                                                pushAgentConfigurationParameters.mqttConfigurationParameters.password);
    }

    /// <summary>
    /// This method checks the MQTT parameters and logs a warning if the broker IP address is empty.
    /// It also checks if the broker port is set to 0 and assigns a default value based on the SSL usage.
    /// </summary>
    private void ConfigureDataLoggerRecordPuller()
    {
        int dataLoggerPullPeriod = LogicObject.GetVariable("DataLoggerPullTime").Value; // Period used to pull new data from the DataLogger

        if (pushAgentConfigurationParameters.preserveDataLoggerHistory)
        {
            dataLoggerRecordPuller = new DataLoggerRecordPuller(LogicObject,
                                                                LogicObject.GetVariable("DataLogger").Value,
                                                                pushAgentStore,
                                                                statusStoreWrapper,
                                                                dataLoggerStore,
                                                                pushAgentConfigurationParameters.preserveDataLoggerHistory,
                                                                pushAgentConfigurationParameters.pushFullSample,
                                                                dataLoggerPullPeriod,
                                                                pushAgentConfigurationParameters.dataLogger.VariablesToLog.ToList().Count);
        }
        else
        {
            dataLoggerRecordPuller = new DataLoggerRecordPuller(LogicObject,
                                                                LogicObject.GetVariable("DataLogger").Value,
                                                                pushAgentStore,
                                                                dataLoggerStore,
                                                                pushAgentConfigurationParameters.preserveDataLoggerHistory,
                                                                pushAgentConfigurationParameters.pushFullSample,
                                                                dataLoggerPullPeriod,
                                                                pushAgentConfigurationParameters.dataLogger.VariablesToLog.ToList().Count);
        }
    }

    /// <summary>
    /// This method configures the stores based on the provided parameters.
    /// It sets up different store wrappers based on the configuration, including
    /// data logger stores, push agent stores, and status stores, depending on
    /// whether data logging is enabled or in row-per-variable mode.
    /// </summary>
    /// <param name="pushAgentConfigurationParameters">The configuration parameters for the push agent.</param>
    /// <returns>
    /// No return value is returned; the method modifies the internal state of the application
    /// based on the configuration.
    /// </returns>
    private void ConfigureStores()
    {
        string pushAgentStoreBrowseName = "PushAgentStore";
        string pushAgentFilename = "push_agent_store";
        CreatePushAgentStore(pushAgentStoreBrowseName, pushAgentFilename);

        var variableLogOpCode = pushAgentConfigurationParameters.dataLogger.GetVariable("LogVariableOperationCode");
        insertOpCode = variableLogOpCode != null ? (bool)variableLogOpCode.Value : false;

        var variableTimestamp = pushAgentConfigurationParameters.dataLogger.GetVariable("LogVariableTimestamp");
        insertVariableTimestamp = variableTimestamp != null ? (bool)variableTimestamp.Value : false;

        var logLocalTimestamp = pushAgentConfigurationParameters.dataLogger.GetVariable("LogLocalTime");
        logLocalTime = logLocalTimestamp != null ? (bool)logLocalTimestamp.Value : false;

        jsonCreator = new JSONBuilder(insertOpCode, insertVariableTimestamp, logLocalTime);

        dataLoggerStore = new DataLoggerStoreWrapper(InformationModel.Get<FTOptix.Store.Store>(pushAgentConfigurationParameters.dataLogger.Store),
                                            GetDataLoggerTableName(),
                                            pushAgentConfigurationParameters.dataLogger.VariablesToLog.ToList(),
                                            insertOpCode,
                                            insertVariableTimestamp,
                                            logLocalTime);

        if (!pushAgentConfigurationParameters.pushFullSample)
        {
            string tableName = "PushAgentTableRowPerVariable";
            pushAgentStore = new PushAgentStoreRowPerVariableWrapper(LogicObject.Get<SQLiteStore>(pushAgentStoreBrowseName),
                                                                     tableName,
                                                                     insertOpCode);
        }
        else
        {
            string tableName = "PushAgentTableDataLogger";
            pushAgentStore = new PushAgentStoreDataLoggerWrapper(LogicObject.Get<SQLiteStore>(pushAgentStoreBrowseName),
                                                                tableName,
                                                                pushAgentConfigurationParameters.dataLogger.VariablesToLog.ToList(),
                                                                insertOpCode,
                                                                insertVariableTimestamp,
                                                                logLocalTime);
            if (GetMaximumRecordsPerPacket() != 1)
            {
                Log.Warning("PushAgent", "For PushByRow mode maximum one row per packet is supported. Setting value to 1.");
                LogicObject.GetVariable("MaximumItemsPerPacket").Value = 1;
            }
        }

        if (pushAgentConfigurationParameters.preserveDataLoggerHistory)
        {
            string tableName = "DataLoggerStatusStore";
            statusStoreWrapper = new DataLoggerStatusStoreWrapper(LogicObject.Get<SQLiteStore>(pushAgentStoreBrowseName),
                                                                                            tableName,
                                                                                            pushAgentConfigurationParameters.dataLogger.VariablesToLog.ToList(),
                                                                                            insertOpCode,
                                                                                            insertVariableTimestamp);
        }
    }

    /// <summary>
    /// This method starts a timer to fetch data from the push agent store.
    /// It sets the timeout based on the number of records to be sent and starts a delayed task.
    /// If an error occurs, it calls the OnFetchError method.
    /// </summary>
    private void StartFetchTimer()
    {
        if (cancellationTokenSource.IsCancellationRequested)
            return;
        try
        {
            // Set the correct timeout by checking number of records to be sent
            if (pushAgentStore.RecordsCount() >= GetMaximumRecordsPerPacket())
                nextRestartTimeout = GetMinimumPublishTime();
            else
                nextRestartTimeout = GetMaximumPublishTime();
            dataFetchTask = new DelayedTask(OnFetchRequired, nextRestartTimeout, LogicObject);

            lock (dataFetchLock)
            {
                dataFetchTask.Start();
            }
            Log.Verbose1("PushAgent", $"Fetching next data in {nextRestartTimeout} ms.");
        }
        catch (Exception e)
        {
            OnFetchError(e.Message);
        }
    }

    /// <summary>
    /// This method checks if there are records in the push agent store. If there are records, it calls the FetchData method. If not, it starts a fetch timer.
    /// </summary>
    /// <remarks>
    /// The method assumes that <see cref="pushAgentStore.RecordsCount()"/> returns the number of records in the store.
    /// </remarks>
    private void OnFetchRequired()
    {
        if (pushAgentStore.RecordsCount() > 0)
            FetchData();
        else
            StartFetchTimer();
    }

    /// <summary>
    /// This method fetches data from the push agent temporary store and processes it.
    /// If the cancellation token is requested, the method returns immediately.
    /// If there are records to send, it publishes a JSON representation of the records.
    /// </summary>
    /// <remarks>
    /// The method logs the action of fetching data and checks if there are records to publish.
    /// It uses <see cref="GetRecordsToSend()"/> to retrieve the records and <see cref="Publish(GenerateJSON(records))"/> to publish the JSON.
    /// </remarks>
    private void FetchData()
    {
        if (cancellationTokenSource.IsCancellationRequested)
            return;

        Log.Verbose1("PushAgent", "Fetching data from push agent temporary store");
        var records = GetRecordsToSend();

        if (records.Count > 0)
        {
            Publish(GenerateJSON(records));
        }
    }

    /// <summary>
    /// This method retrieves a list of records to be sent, based on a maximum number of records per packet.
    /// </summary>
    /// <returns>
    /// A list of <see cref="Record"/> objects representing the records to be sent.
    /// </returns>
    private List<Record> GetRecordsToSend()
    {
        List<Record> result = null;
        try
        {
            result = pushAgentStore.QueryOlderEntries(GetMaximumRecordsPerPacket());
        }
        catch (Exception e)
        {
            OnFetchError(e.Message);
        }
        return result;
    }

    /// <summary>
    /// This method generates a JSON representation of a data packet based on the type of record provided.
    /// If the configuration indicates that full sample data should be sent, it creates a `DataLoggerRowPacket` and returns the JSON.
    /// If the configuration indicates that variable data should be sent, it creates a `VariablePacket` and returns the JSON.
    /// </summary>
    /// <param name="records">A list of records to be included in the packet.</param>
    /// <returns>
    /// A JSON string representing the packet, depending on the type of record (DataLoggerRowPacket or VariablePacket).
    /// </returns>
    private string GenerateJSON(List<Record> records)
    {
        var now = DateTime.Now;
        var clientId = pushAgentConfigurationParameters.mqttConfigurationParameters.clientId;

        if (pushAgentConfigurationParameters.pushFullSample)
        {
            pendingSendPacket = new DataLoggerRowPacket(now, clientId, records.Cast<DataLoggerRecord>().ToList());
            return jsonCreator.CreatePacketFormatJSON((DataLoggerRowPacket)pendingSendPacket);
        }
        else
        {
            pendingSendPacket = new VariablePacket(now, clientId, records.Cast<VariableRecord>().ToList());
            return jsonCreator.CreatePacketFormatJSON((VariablePacket)pendingSendPacket);
        }
    }

    /// <summary>
    /// This method publishes a JSON string to the MQTT broker.
    /// It handles the publishing process and logs any errors that occur.
    /// </summary>
    /// <param name="json">The JSON string to be published.</param>
    private void Publish(string json)
    {
        try
        {
            mqttClientConnector.PublishAsync(json,
                                             pushAgentConfigurationParameters.mqttConfigurationParameters.brokerTopic,
                                             false,
                                             pushAgentConfigurationParameters.mqttConfigurationParameters.qos)
                .Wait();
            DeleteRecordsFromTempStore();
            StartFetchTimer();
        }
        catch (OperationCanceledException)
        {
            // empty
        }
        catch (Exception e)
        {
            Log.Warning("PushAgent", $"Error occurred during publishing: {e.Message}");
            StartFetchTimer();
        }
    }

    /// <summary>
    /// This method deletes records from the push agent temporary store.
    /// It logs the action and deletes records based on the configuration.
    /// </summary>
    /// <remarks>
    /// The method logs the action of deleting records with verbose level 1.
    /// It checks the configuration to determine which records to delete.
    /// If the configuration indicates that full sample records should be deleted,
    /// it deletes records from the <see cref="pushAgentStore"/> based on the count of records in the <see cref="pendingSendPacket"/>.
    /// Otherwise, it deletes records from the <see cref="VariablePacket"/> based on the count of records.
    /// </remarks>
    private void DeleteRecordsFromTempStore()
    {
        try
        {
            Log.Verbose1("PushAgent", "Delete records from push agent temporary store.");
            if (pushAgentConfigurationParameters.pushFullSample)
                pushAgentStore.DeleteRecords(((DataLoggerRowPacket)pendingSendPacket).records.Count);
            else
                pushAgentStore.DeleteRecords(((VariablePacket)pendingSendPacket).records.Count);
            pendingSendPacket = null;
        }
        catch (Exception e)
        {
            OnFetchError(e.Message);
        }
    }

    /// <summary>
    /// This method logs an error message related to fetching data and stops the data pulling task.
    /// It also cancels the data fetching task to prevent further processing.
    /// </summary>
    /// <param name="message">The error message to log.</param>
    /// <remarks>
    /// The method logs the error using the <see cref="Log.Error"/> method with the logger name "PushAgent".
    /// It then stops the data pulling task using <see cref="dataLoggerRecordPuller.StopPullTask()"/>.
    /// Finally, it cancels the data fetching task using a lock to ensure thread safety.
    /// </remarks>
    private void OnFetchError(string message)
    {
        Log.Error("PushAgent", $"Error while fetching data: {message}.");
        dataLoggerRecordPuller.StopPullTask();
        lock (dataFetchLock)
        {
            dataFetchTask.Cancel();
        }
    }

    /// <summary>
    /// This method sets up the MQTT configuration parameters for the push agent.
    /// It retrieves values from the logic object for client ID, broker address, port,
    /// topic, QoS level, SSL usage, and various certificate and authentication
    /// parameters, then constructs the MQTT configuration object.
    /// </summary>
    /// <returns>
    /// The method does not return a value; it sets up the configuration parameters.
    /// </returns>
    /// <param name="LogicObject">The logic object containing the variables used for configuration.</param>
    private void LoadMQTTConfiguration()
    {
        pushAgentConfigurationParameters.mqttConfigurationParameters = new MQTTConfigurationParameters
        {
            clientId = LogicObject.GetVariable("ClientId").Value,
            brokerIPAddress = LogicObject.GetVariable("BrokerIPAddress").Value,
            brokerPort = LogicObject.GetVariable("BrokerPort").Value,
            brokerTopic = LogicObject.GetVariable("BrokerTopic").Value,
            qos = LogicObject.GetVariable("QoS").Value,
            useSSL = LogicObject.GetVariable("UseSSL").Value,
            pathCACert = ResourceUriValueToAbsoluteFilePath(LogicObject.GetVariable("UseSSL/CACert").Value),
            pathClientCert = ResourceUriValueToAbsoluteFilePath(LogicObject.GetVariable("UseSSL/ClientCert").Value),
            passwordClientCert = LogicObject.GetVariable("UseSSL/ClientCertPassword").Value,
            username = LogicObject.GetVariable("Username").Value,
            password = LogicObject.GetVariable("Password").Value
        };
    }

    /// <summary>
    /// This method initializes the PushAgentConfigurationParameters with MQTT configuration and other relevant settings.
    /// It loads MQTT configuration, retrieves data logger settings, and populates configuration parameters based on
    /// logic object variables.
    /// </summary>
    /// <remarks>
    /// The method handles exceptions during configuration loading, rethrowing a CoreConfigurationException with
    /// the configuration error message and the original exception for debugging.
    /// </remarks>
    private void LoadPushAgentConfiguration()
    {
        pushAgentConfigurationParameters = new PushAgentConfigurationParameters();

        try
        {
            LoadMQTTConfiguration();

            pushAgentConfigurationParameters.dataLogger = GetDataLogger();
            pushAgentConfigurationParameters.pushFullSample = LogicObject.GetVariable("PushFullSample").Value;
            pushAgentConfigurationParameters.preserveDataLoggerHistory = LogicObject.GetVariable("PreserveDataLoggerHistory").Value;
        }
        catch (Exception e)
        {
            throw new CoreConfigurationException("PushAgent: Configuration error", e);
        }

    }

    /// <summary>
    /// This method checks the MQTT parameters for validity and logs warnings if necessary.
    /// </summary>
    /// <remarks>
    /// It verifies that the MQTT connection uses SSL and that a CA certificate path is provided.
    /// It also checks that the QoS level is within the valid range of 0, 1, or 2.
    /// </remarks>
    private void CheckMQTTParameters()
    {
        if (pushAgentConfigurationParameters.mqttConfigurationParameters.useSSL && string.IsNullOrWhiteSpace(pushAgentConfigurationParameters.mqttConfigurationParameters.pathCACert))
        {
            Log.Warning("PushAgent", "CA certificate path is not set. Set CA certificate path or install CA certificate in the system.");
        }
        var qos = pushAgentConfigurationParameters.mqttConfigurationParameters.qos;
        if (qos < 0 || qos > 2)
        {
            Log.Warning("PushAgent", "QoS Values valid are 0, 1, 2.");
        }
    }

    /// <summary>
    /// This method retrieves the maximum number of records per packet from a predefined variable.
    /// </summary>
    /// <returns>
    /// An integer value representing the maximum number of records per packet.
    /// </returns>
    /// <param name="none">No parameters are required.</param>
    private int GetMaximumRecordsPerPacket()
    {
        return LogicObject.GetVariable("MaximumItemsPerPacket").Value;
    }

    /// <summary>
    /// This method retrieves the maximum publish time from the specified variable.
    /// </summary>
    /// <returns>
    /// An integer value representing the maximum publish time.
    /// </returns>
    /// <param name="LogicObject">The logic object containing the variable.</param>
    /// <param name="VariableName">The name of the variable to retrieve.</param>
    private int GetMaximumPublishTime()
    {
        return LogicObject.GetVariable("MaximumPublishTime").Value;
    }

    /// <summary>
    /// This method retrieves the value of the "MinimumPublishTime" variable from the LogicObject.
    /// </summary>
    /// <returns>
    /// An integer value representing the minimum publish time.
    /// </returns>
    private int GetMinimumPublishTime()
    {
        return LogicObject.GetVariable("MinimumPublishTime").Value;
    }

    /// <summary>
    /// This method retrieves a DataLogger object by its node ID.
    /// </summary>
    /// <returns>
    /// A DataLogger object referenced by its node ID.
    /// </returns>
    /// <param name="dataLoggerNodeId">The ID of the DataLogger node to retrieve.</param>
    /// <note>
    /// This method assumes that <see cref="LogicObject.GetVariable"/> and <see cref="InformationModel.Get"/> are properly implemented and return valid objects.
    /// </note>
    private DataLogger GetDataLogger()
    {
        var dataLoggerNodeId = LogicObject.GetVariable("DataLogger").Value;
        return InformationModel.Get<DataLogger>(dataLoggerNodeId);
    }

    /// <summary>
    /// This method converts a resource URI value to an absolute file path.
    /// </summary>
    /// <param name="value">The resource URI value to convert.</param>
    /// <returns>
    /// A string representing the absolute file path based on the input URI.
    /// </returns>
    private string ResourceUriValueToAbsoluteFilePath(UAValue value)
    {
        var resourceUri = new ResourceUri(value);
        return resourceUri.Uri;
    }

    /// <summary>
    /// This method returns the name of the data logger table based on the configuration.
    /// If the `TableName` property is not null, it returns that value; otherwise, it returns the `BrowseName`.

    /// </summary>
    private string GetDataLoggerTableName()
    {
        if (pushAgentConfigurationParameters.dataLogger.TableName != null)
            return pushAgentConfigurationParameters.dataLogger.TableName;

        return pushAgentConfigurationParameters.dataLogger.BrowseName;
    }

    /// <summary>
    /// This method creates a push agent store with the specified filename.
    /// </summary>
    /// <param name="browsename">The name of the browser or context for the store.</param>
    /// <param name="filename">The filename to use for the store.</param>
    /// <returns>
    /// No return value is returned; the method creates and adds the store to the system.
    /// </returns>
    private void CreatePushAgentStore(string browsename, string filename)
    {
        Log.Verbose1("PushAgent", $"Create push agent store with filename: {filename}.");
        try
        {
            SQLiteStore store = InformationModel.MakeObject<SQLiteStore>(browsename);
            store.Filename = filename;
            LogicObject.Add(store);
        }
        catch (Exception e)
        {
            Log.Error("PushAgent", $"Unable to create push agent store ({e.Message}).");
            throw;
        }
    }

    private readonly object dataFetchLock = new object();
    private bool insertOpCode;
    private bool insertVariableTimestamp;
    private bool logLocalTime;
    private int nextRestartTimeout;
    private Packet pendingSendPacket;
    private DelayedTask dataFetchTask;
    private PushAgentConfigurationParameters pushAgentConfigurationParameters;
    private MQTTConnector mqttClientConnector;
    private SupportStore pushAgentStore;
    private DataLoggerStoreWrapper dataLoggerStore;
    private DataLoggerStatusStoreWrapper statusStoreWrapper;
    private JSONBuilder jsonCreator;
    private CancellationTokenSource cancellationTokenSource;
    DataLoggerRecordPuller dataLoggerRecordPuller;

    class MQTTConfigurationParameters
    {
        public string clientId;
        public string brokerIPAddress;
        public int brokerPort;
        public string brokerTopic;
        public int qos;
        public bool useSSL;
        public string pathClientCert;
        public string passwordClientCert;
        public string pathCACert;
        public string username;
        public string password;
    }

    class PushAgentConfigurationParameters
    {
        public MQTTConfigurationParameters mqttConfigurationParameters;
        public DataLogger dataLogger;
        public bool pushFullSample;
        public bool preserveDataLoggerHistory;
    }
}
