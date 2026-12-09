#region Using directives
using System;
using System.IO;
using System.Text;
using FTOptix.HMIProject;
using UAManagedCore;
using FTOptix.NetLogic;
using FTOptix.Store;
using FTOptix.Core;
#endregion

public class AlarmsHistoryExporter : BaseNetLogic
{
    /// <summary>
    /// Exports alarm history data to a CSV file using the configured query and output settings.
    /// </summary>
    [ExportMethod]
    public void Export()
    {
        IUAVariable toVariable = null;
        DateTime originalToValue = default;
        bool restoreToValue = false;

        try
        {
            ValidateTimeSlice(out toVariable, out bool shouldExportWholeDatabase);

            if (shouldExportWholeDatabase)
            {
                originalToValue = toVariable.Value;
                toVariable.Value = DateTime.MaxValue;
                restoreToValue = true;
            }

            var csvPath = GetCSVFilePath();
            if (string.IsNullOrEmpty(csvPath))
            {
                Log.Error("AlarmsHistoryExporter", "No CSV file chosen, please fill the CSVPath variable");
                return;
            }

            char? fieldDelimiter = GetFieldDelimiter();
            bool wrapFields = GetWrapFields();
            var tableObject = GetTable();
            var storeObject = GetStoreObject(tableObject);
            var selectQuery = GetQuery();

            if (storeObject == null)
            {
                Log.Error("AlarmsHistoryExporter", "Unable to retrieve the store object from the table node");
                return;
            }

            storeObject.Query(selectQuery, out string[] header, out object[,] resultSet);

            if (header == null || resultSet == null)
            {
                Log.Error("AlarmsHistoryExporter", "Unable to query the database, malformed result");
                return;
            }

            var rowCount = resultSet.GetLength(0);
            var columnCount = resultSet.GetLength(1);

            if (rowCount == 0)
            {
                Log.Warning("AlarmsHistoryExporter", "The database was queried successfully but no records were returned, please check the Table pointer, the \"To\", \"From\" fields and whether you should enable or disable the \"UseLocalTime\" option.");
            }

            using (var csvWriter = new CSVFileWriter(csvPath) { FieldDelimiter = fieldDelimiter.Value, WrapFields = wrapFields })
            {
                csvWriter.WriteLine(header);
                WriteTableContent(resultSet, rowCount, columnCount, csvWriter);
            }

            Log.Info("AlarmsHistoryExporter", $"The alarms history has been successfully exported {rowCount} rows to {csvPath}");
        }
        catch (Exception ex)
        {
            Log.Error("AlarmsHistoryExporter", $"Unable to export data alarms history: {ex.Message}");
        }
        finally
        {
            if (restoreToValue)
                toVariable.Value = originalToValue;
        }
    }

    /// <summary>
    /// Writes query result rows to the CSV writer.
    /// </summary>
    /// <param name="resultSet">Two-dimensional query result set.</param>
    /// <param name="rowCount">Number of rows to write.</param>
    /// <param name="columnCount">Number of columns per row.</param>
    /// <param name="csvWriter">Destination CSV writer.</param>
    private static void WriteTableContent(object[,] resultSet, int rowCount, int columnCount, CSVFileWriter csvWriter)
    {
        for (var r = 0; r < rowCount; ++r)
        {
            var currentRow = new string[columnCount];

            for (var c = 0; c < columnCount; ++c)
                currentRow[c] = resultSet[r, c]?.ToString() ?? "NULL";

            csvWriter.WriteLine(currentRow);
        }
    }

    /// <summary>
    /// Resolves the table configured in the <c>Table</c> variable.
    /// </summary>
    /// <returns>The configured table node.</returns>
    /// <exception cref="Exception">Thrown when the table variable is missing, empty, or not a table node.</exception>
    private Table GetTable()
    {
        var alarmEventLoggerVariable = LogicObject.GetVariable("Table");
        if (alarmEventLoggerVariable == null)
            throw new Exception("Table variable not found");

        NodeId tableNodeId = alarmEventLoggerVariable.Value;
        if (tableNodeId == null || tableNodeId == NodeId.Empty)
            throw new Exception("Table variable is empty");

        if (InformationModel.Get(tableNodeId) is not Table tableNode)
            throw new Exception("The specified table node is not an instance of Store Table type");

        return tableNode;
    }

    /// <summary>
    /// Gets the store that owns the provided table.
    /// </summary>
    /// <param name="tableNode">Table node whose owning store is returned.</param>
    /// <returns>The owning store, or <see langword="null"/> if ownership does not resolve to a store.</returns>
    private static Store GetStoreObject(Table tableNode)
    {
        return tableNode?.Owner?.Owner as Store;
    }

    /// <summary>
    /// Gets the configured CSV output path.
    /// </summary>
    /// <returns>Resolved file system path from the <c>CSVPath</c> resource URI.</returns>
    /// <exception cref="Exception">Thrown when <c>CSVPath</c> is not configured.</exception>
    private string GetCSVFilePath()
    {
        var csvPathVariable = LogicObject.GetVariable("CSVPath");
        if (csvPathVariable == null)
            throw new Exception("CSVPath variable not found");

        return new ResourceUri(csvPathVariable.Value).Uri;
    }

    /// <summary>
    /// Gets the configured CSV field delimiter.
    /// </summary>
    /// <returns>Single-character delimiter.</returns>
    /// <exception cref="Exception">Thrown when <c>FieldDelimiter</c> is missing or invalid.</exception>
    private char GetFieldDelimiter()
    {
        var separatorVariable = LogicObject.GetVariable("FieldDelimiter");
        if (separatorVariable == null)
            throw new Exception("FieldDelimiter variable not found");

        string separator = separatorVariable.Value;
        if (separator == string.Empty)
            throw new Exception("FieldDelimiter variable is empty");

        if (separator.Length != 1)
            throw new Exception("Wrong FieldDelimiter configuration. Please insert a single character");

        if (!char.TryParse(separator, out char result))
            throw new Exception("Wrong FieldDelimiter configuration. Please insert a char");

        return result;
    }

    /// <summary>
    /// Gets whether CSV fields should be wrapped with quotes.
    /// </summary>
    /// <returns><see langword="true"/> when fields must be quoted; otherwise <see langword="false"/>.</returns>
    /// <exception cref="Exception">Thrown when <c>WrapFields</c> is not configured.</exception>
    private bool GetWrapFields()
    {
        var wrapFieldsVariable = LogicObject.GetVariable("WrapFields");
        if (wrapFieldsVariable == null)
            throw new Exception("WrapFields variable not found");

        return wrapFieldsVariable.Value;
    }

    /// <summary>
    /// Gets the SQL query used to read alarm history rows.
    /// </summary>
    /// <returns>Configured SQL query text.</returns>
    /// <exception cref="Exception">Thrown when <c>Query</c> is missing or empty.</exception>
    private string GetQuery()
    {
        var queryVariable = LogicObject.GetVariable("Query");
        if (queryVariable == null)
            throw new Exception("Query variable not found");

        string query = queryVariable.Value;
        if (string.IsNullOrEmpty(query))
            throw new Exception("Query variable is empty or not valid");

        return query;
    }

    /// <summary>
    /// Validates the configured time interval and determines whether full database export is required.
    /// </summary>
    /// <param name="toVariable">Resolved <c>To</c> variable.</param>
    /// <param name="shouldExportWholeDatabase">Set to <see langword="true"/> when both dates are unset (minimum Optix value).</param>
    /// <exception cref="Exception">Thrown when date variables are missing or the interval is invalid.</exception>
    private void ValidateTimeSlice(out IUAVariable toVariable, out bool shouldExportWholeDatabase)
    {
        shouldExportWholeDatabase = false;

        var fromVariable = LogicObject.GetVariable("From");
        if (fromVariable == null || fromVariable.Value == null)
            throw new Exception("\"From\" variable is empty or missing");

        toVariable = LogicObject.GetVariable("To");
        if (toVariable == null || toVariable.Value == null)
            throw new Exception("\"To\" variable is empty or missing");

        DateTime fromValue = fromVariable.Value;
        DateTime toValue = toVariable.Value;

        if (toValue < fromValue)
            throw new Exception("Not a valid time slice. The date entered in the \"From\" property is later than the date entered in the \"To\"");

        if (fromValue == optixMinDateTimeValue && toValue == optixMinDateTimeValue)
        {
            Log.Warning("AlarmsHistoryExporter", "Both \"From\" and \"To\" variables are not set, the whole database will be exported");
            shouldExportWholeDatabase = true;
        }
    }

    private static readonly DateTime optixMinDateTimeValue = UAManagedCore.UADateTime.MinValue;

    #region CSVFileWriter
    private class CSVFileWriter : IDisposable
    {
        public char FieldDelimiter { get; set; } = ',';

        public char QuoteChar { get; set; } = '"';

        public bool WrapFields { get; set; } = false;

        /// <summary>
        /// Initializes a writer that outputs CSV data to the specified file using UTF-8 encoding.
        /// </summary>
        /// <param name="filePath">Destination file path.</param>
        public CSVFileWriter(string filePath)
        {
            streamWriter = new StreamWriter(filePath, false, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// Initializes a writer that outputs CSV data to the specified file using the provided encoding.
        /// </summary>
        /// <param name="filePath">Destination file path.</param>
        /// <param name="encoding">Text encoding to use.</param>
        public CSVFileWriter(string filePath, System.Text.Encoding encoding)
        {
            streamWriter = new StreamWriter(filePath, false, encoding);
        }

        /// <summary>
        /// Initializes a writer that uses an existing <see cref="StreamWriter"/>.
        /// </summary>
        /// <param name="streamWriter">Underlying stream writer.</param>
        public CSVFileWriter(StreamWriter streamWriter)
        {
            this.streamWriter = streamWriter;
        }

        /// <summary>
        /// Writes a CSV row.
        /// </summary>
        /// <param name="fields">Field values for the row.</param>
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
        /// Escapes quote characters in a field according to CSV rules.
        /// </summary>
        /// <param name="field">Input field.</param>
        /// <returns>Escaped field.</returns>
        private string EscapeField(string field)
        {
            var quoteCharString = QuoteChar.ToString();
            return field.Replace(quoteCharString, quoteCharString + quoteCharString);
        }

        private readonly StreamWriter streamWriter;

        #region IDisposable Support
        private bool disposed = false;
        /// <summary>
        /// Releases managed resources used by this writer.
        /// </summary>
        /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
                streamWriter.Dispose();

            disposed = true;
        }

        /// <summary>
        /// Releases all resources used by this writer.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
        }

        #endregion
    }
    #endregion
}
