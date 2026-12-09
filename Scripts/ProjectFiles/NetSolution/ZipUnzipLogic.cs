#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.OPCUAServer;
using FTOptix.HMIProject;
using FTOptix.UI;
using FTOptix.NativeUI;
using FTOptix.CoreBase;
using FTOptix.Core;
using FTOptix.NetLogic;
#endregion

using System.IO;
using ICSharpCode.SharpZipLib.Zip;
using ICSharpCode.SharpZipLib.Core;

public class ZipUnzipLogic : BaseNetLogic
{
    /// <summary>
    /// This method creates a ZIP archive from a specified source directory or file.
    /// It uses the SharpZipLib library to handle the compression process.
    /// The method retrieves the source and target paths from NetLogic variables,
    /// as well as an optional password for encryption.
    /// If the source is a directory, it compresses all files and subdirectories within it.
    /// If the source is a file, it compresses that single file.
    /// The method handles exceptions during the compression process and logs relevant messages.
    /// </summary>
    [ExportMethod]
    public void CreateZipArchive()
    {
        var sourceValue = GetNetLogicVariableValue("Source");
        if (sourceValue == null)
            return;

        var source = new ResourceUri(sourceValue).Uri;
        var targetValue = GetNetLogicVariableValue("Target");

        if (targetValue == null)
            return;

        var target = new ResourceUri(targetValue).Uri;
        var targetFileName = SanitizeFileName(target);

        var password = GetNetLogicVariableValue("Password");
        if (password == null)
            return;

        Log.Info("ZipUnzipLogic", $"Creating Zip {targetFileName}");
        try
        {
            using (FileStream fsout = File.Create(targetFileName))
            {
                using (var zipStream = new ZipOutputStream(fsout))
                {
                    zipStream.SetLevel(9);
                    zipStream.Password = password;
                    if (File.Exists(source))
                    {
                        string zipEntryName = Path.GetFileName(source);
                        CompressFile(source, zipEntryName, zipStream);
                    }
                    else
                    {
                        CompressFolder(source, source, zipStream);
                    }
                }
            }

            Log.Info("ZipUnzipLogic", $"Zip created successfully");
        }
        catch (Exception e)
        {
            Log.Error("ZipUnzipLogic", $"Could not create zip: {e.Message}");
        }
    }

    /// <summary>
    /// This method extracts a ZIP archive to a specified target directory.
    /// It uses the SharpZipLib library to handle the decompression process.
    /// The method retrieves the source and target paths from NetLogic variables,
    /// as well as an optional password for decryption.
    /// If the source file does not exist, it logs an error message.
    /// The method handles exceptions during the extraction process and logs relevant messages.
    /// </summary>
    [ExportMethod]
    public void UnzipArchive()
    {
        var sourceValue = GetNetLogicVariableValue("Source");
        if (sourceValue == null)
            return;

        var source = new ResourceUri(sourceValue).Uri;
        var targetValue = GetNetLogicVariableValue("Target");
        if (targetValue == null)
            return;

        var target = new ResourceUri(targetValue).Uri;
        var password = GetNetLogicVariableValue("Password");

        if (!File.Exists(source))
        {
            Log.Error("ZipUnzipLogic", $"Could not Unzip: File {source} does not exist");
            return;
        }

        try
        {
            using (Stream fileInputStream = File.OpenRead(source))
            {
                using (var zipFile = new ZipFile(fileInputStream))
                {
                    ExtractZipEntriesFrom(zipFile, password, target);
                }
            }

            Log.Info("ZipUnzipLogic", $"Zip successfully extracted to {target}");
        }
        catch (Exception e)
        {
            Log.Error("ZipUnzipLogic", $"Could not extract zip {e.Message}");
        }
    }

    /// <summary>
    /// Extracts entries from a ZIP file based on a provided password.
    /// If a password is given, it sets the password for the ZIP file.
    /// It then iterates over all ZIP entries and copies each entry's content to the specified target folder.
    /// </summary>
    /// <param name="zipFile">The ZIP file to extract entries from.</param>
    /// <param name="password">Optional password for the ZIP file; if null or empty, no password will be set.</param>
    /// <param name="targetFile">The directory where extracted files should be placed.</param>
    private void ExtractZipEntriesFrom(ZipFile zipFile, string password, string targetFile)
    {
        if (!string.IsNullOrEmpty(password))
            zipFile.Password = password;

        foreach (ZipEntry zipEntry in zipFile)
            CopyZipEntryToTargetFolder(zipFile, zipEntry, targetFile);
    }

    /// <summary>
    /// This method compresses a folder recursively using a ZIP stream.
    /// It iterates through all files and subdirectories within the specified directory path,
    /// creating corresponding ZIP entries and adding them to the provided ZIP stream.
    /// </summary>
    /// <param name="directoryRootPath">The root directory path where the compressed folder will be stored.</param>
    /// <param name="directoryPath">The path of the directory to be compressed.</param>
    /// <param name="zipStream">The ZIP stream used for compression.</param>
    /// </summary>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// CompressFolder(@"C:\Users\", @"C:\Users\Documents\", new System.IO.Pipelines.ZipOutputStream());
    /// </code>
    /// </remarks>
    private void CompressFolder(string directoryRootPath, string directoryPath, ZipOutputStream zipStream)
    {
        var files = Directory.GetFiles(directoryPath);
        foreach (var file in files)
        {
            string zipEntryName = GetFileRelativePath(directoryRootPath, file);
            CompressFile(file, zipEntryName, zipStream);
        }

        //Recursively compress sub directories
        var directories = Directory.GetDirectories(directoryPath);
        foreach (var directoryName in directories)
            CompressFolder(directoryRootPath, directoryName, zipStream);
    }

    /// <summary>
    /// This method compresses a file by adding it as an entry to a ZIP archive stream.
    /// It opens the specified file for reading and writes its contents to the ZIP archive.
    /// If an exception occurs during this process, it logs the error message and rethrows the exception.
    /// </summary>
    /// <param name="fileName">The path to the file to be compressed.</param>
    /// <param name="zipEntryName">The name of the entry within the ZIP archive.</param>
    /// <param name="zipStream">The output stream for writing the compressed data.</param>
    private void CompressFile(string fileName, string zipEntryName, ZipOutputStream zipStream)
    {
        try
        {
            zipStream.PutNextEntry(new ZipEntry(ZipEntry.CleanName(zipEntryName)));
            using (var fsInput = File.OpenRead(fileName))
                StreamUtils.Copy(fsInput, zipStream, bufferSize);
        }
        catch (Exception e)
        {
            Log.Error("ZipUnzipLogic", $"Could not copy file entry to zip: {e.Message}");
            throw;
        }
    }

    /// <summary>
    /// This method calculates the relative path from the root directory to the specified source file.
    /// <example>
    /// For example:
    /// <code>
    /// string relativePath = GetFileRelativePath(@"C:\Projects\", @"file.txt");
    /// </code>
    /// results in <c>relativePath</c>'s having the value "file.txt".
    /// </example>
    /// </summary>
    /// <param name="rootDir">The root directory path.</param>
    /// <param name="sourceFileName">The source file name to calculate the relative path for.</param>
    /// <returns>
    /// A string representing the relative path from the root directory to the source file.
    /// </returns>
    private string GetFileRelativePath(string rootDir, string sourceFileName)
    {
        int folderOffset = rootDir.Length;
        return sourceFileName.Substring(folderOffset).Trim('\\');
    }

    /// <summary>
    /// This method copies a ZIP entry to the target folder.
    /// It creates the output directory if it doesn't exist,
    /// and then copies the content of the ZIP entry to the specified target path.
    /// If an exception occurs during this process, it logs the error message and rethrows the exception.
    /// </summary>
    private void CopyZipEntryToTargetFolder(ZipFile zipFile, ZipEntry zipEntry, string target)
    {
        var fullFileOutputPath = Path.Combine(target, zipEntry.Name);
        CreateOutputDirectory(fullFileOutputPath);

        try
        {
            using (var zipStream = zipFile.GetInputStream(zipEntry))
            {
                using (Stream fsOutput = File.Create(fullFileOutputPath))
                {
                    StreamUtils.Copy(zipStream, fsOutput, bufferSize);
                }
            }
        }
        catch (Exception e)
        {
            Log.Error("ZipUnzipLogic", $"Could not copy zip entry to output folder: {e.Message}");
            throw;
        }
    }

    /// <summary>
    /// This method creates an output directory given its path.
    /// If the directory already exists, it will be created.
    /// </summary>
    /// <param name="targetDirectoryPath">The path of the target directory to create.</param>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// string outputPath = @"C:\output\folder";
    /// CreateOutputDirectory(outputPath);
    /// </code>
    /// </remarks>
    private void CreateOutputDirectory(string targetDirectoryPath)
    {
        var directoryName = Path.GetDirectoryName(targetDirectoryPath);
        if (directoryName.Length > 0)
            Directory.CreateDirectory(directoryName);
    }

    /// <summary>
    /// This method sanitizes the file name by appending ".zip" if it already ends with that extension.
    /// </summary>
    /// <param name="fileName">The original file name to be sanitized.</param>
    /// <returns>A sanitized version of the file name with ".zip" appended if necessary.</returns>
    private string SanitizeFileName(string fileName)
    {
        if (fileName.EndsWith(".zip"))
            return fileName;
        else
            return $"{fileName}.zip";
    }

    /// <summary>
    /// This method retrieves the value of a NetLogic variable by its name.
    /// If the variable or its value cannot be found, it logs an error and returns null.
    /// </summary>
    /// <param name="variableName">The name of the variable to retrieve.</param>
    /// <returns>The value of the variable as a UAValue, or null if the variable or its value cannot be found.</returns>
    private UAValue GetNetLogicVariableValue(string variableName)
    {
        var netlogicVariable = LogicObject.GetVariable(variableName);
        if (netlogicVariable == null)
        {
            Log.Error("ZipUnzipLogic", $"Could not find variable {variableName}");
            return null;
        }

        var netlogicVariableValue = netlogicVariable.Value;
        if (netlogicVariableValue == null)
        {
            Log.Error("ZipUnzipLogic", $"Could not find variable {variableName} value");
            return null;
        }
        return netlogicVariableValue;
    }

    private readonly byte[] bufferSize = new byte[4096];
}
