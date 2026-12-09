#region Using directives
using System;
using UAManagedCore;
using FTOptix.Core;
using FTOptix.NetLogic;
using FluentFTP;
using System.Net;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography;
using FTOptix.HMIProject;
#endregion

public class FtpClientLogic : BaseNetLogic
{
    public override void Start()
    {
        ReadNetLogicConfigurationVariables();

        ftpClientWrapper = new FtpClientWrapper(LogicObject);

        ftpClientWrapper.OnConnectionSuccessfullyCompleted += FtpClientWrapper_OnConnectCompleted;
        ftpClientWrapper.OnDisconnectionCompleted += FtpClientWrapper_OnDisconnectionCompleted;
        ftpClientWrapper.OnDownloadCompleted += FtpClientWrapper_OnDownloadCompleted;
        ftpClientWrapper.OnUploadCompleted += FtpClientWrapper_OnUploadCompleted;
    }

    public override void Stop()
    {
        ftpClientWrapper.OnConnectionSuccessfullyCompleted -= FtpClientWrapper_OnConnectCompleted;
        ftpClientWrapper.OnDisconnectionCompleted -= FtpClientWrapper_OnDisconnectionCompleted;
        ftpClientWrapper.OnDownloadCompleted -= FtpClientWrapper_OnDownloadCompleted;
        ftpClientWrapper.OnUploadCompleted -= FtpClientWrapper_OnUploadCompleted;

        DisconnectFtpClient();
    }

    /// <summary>
    /// This method connects an FTP client using specified options.
    /// <example>
    /// For example:
    /// <code>
    /// ConnectFtpClient();
    /// </code>
    /// The method will establish a connection with the server defined by ftpServerIPAddress, port, username, and password.
    /// </example>
    /// </summary>
    /// <remarks>
    /// Connection timeout, certificate files, and TLS version are configured based on provided variables.
    /// </remarks>
    [ExportMethod]
    public void ConnectFtpClient()
    {
        var ftpClientOptions = new FtpClientWrapper.FtpOptions
        {
            ftpServerIPAddress = ftpServerIPAddressVariable.Value,
            ftpServerPort = (ushort)ftpServerPortVariable.Value,
            ftpServerUsername = usernameVariable.Value,
            ftpServerUserPassword = passwordVariable.Value,
            connectionTimeout = connectionTimeout,
            clientCertificateFile = new ResourceUri(AddNamespacePrefixToFTOptixRuntimeFolder(clientCertificateFileVariable.Value)).Uri,
            clientPrivateKeyFile = new ResourceUri(AddNamespacePrefixToFTOptixRuntimeFolder(clientPrivateKeyFileVariable.Value)).Uri,
            useFtps = useFtpsVariable.Value,
            tlsVersion = ReadTlsVersionConfiguration()
        };

        ftpClientWrapper.Connect(ftpClientOptions);
    }

    /// <summary>
    /// This method reads the TlsVersion configuration value as an integer and converts it into the corresponding FtpClientWrapper.TlsVersion enumeration.
    /// <example>
    /// For example:
    /// <code>
    /// FtpClientWrapper.TlsVersion version = ReadTlsVersionConfiguration();
    /// </code>
    /// results in <c>version</c> having the value represented by the integer stored in tlsVersionVariable.Value.
    /// </example>
    /// </summary>
    /// <returns>
    /// The FtpClientWrapper.TlsVersion representation of the tlsVersionVariable.Value.
    /// </returns>
    /// <remarks>
    /// Note that this method assumes that tlsVersionVariable.Value is already set to a valid integer representing one of the enum's values.
    /// </remarks>
    private FtpClientWrapper.TlsVersion ReadTlsVersionConfiguration()
    {
        return (FtpClientWrapper.TlsVersion)(int)tlsVersionVariable.Value;
    }

    /// <summary>
    /// This method disconnects the FTP client from the server.
    /// </summary>
    /// <remarks>
    /// The method calls the Disconnect() method on the underlying wrapper object for the FTP client.
    /// </remarks>
    [ExportMethod]
    public void DisconnectFtpClient()
    {
        ftpClientWrapper.Disconnect();
    }

    /// <summary>
    /// This method downloads an item from a remote path to a specified local folder.
    /// It checks if download execution is possible before proceeding.
    /// If the download can be executed, it uses the provided FTP client wrapper to perform the download operation.
    /// The function also handles cases where the item exists locally and decides whether to overwrite it based on the 'overwriteItemIfExists' flag.
    /// </summary>
    /// <param name="localFolderPath">The local folder path where the item will be downloaded.</param>
    /// <param name="remoteItemPath">The remote file or directory path to be downloaded.</param>
    /// <param name="overwriteItemIfExists">A boolean indicating whether to overwrite the local item if it already exists.</param>
    [ExportMethod]
    public void DownloadItem(string localFolderPath, string remoteItemPath, bool overwriteItemIfExists)
    {
        if (!DownloadCanBeExecuted())
            return;

        ftpClientWrapper.DownloadItem(localFolderPath, remoteItemPath, overwriteItemIfExists);
    }

    /// <summary>
    /// This method uploads an item from the local path to the specified remote folder path with the option to overwrite existing items.
    /// </summary>
    /// <param name="localItemPath">The path of the local file or directory to be uploaded.</param>
    /// <param name="remoteFolderPath">The destination folder on the FTP server where the item will be uploaded.</param>
    /// <param name="overwriteItemIfExists">A boolean flag indicating whether to overwrite an existing item at the remote location.</param>
    [ExportMethod]
    public void UploadItem(string localItemPath, string remoteFolderPath, bool overwriteItemIfExists)
    {
        if (!UploadCanBeExecuted())
            return;

        ftpClientWrapper.UploadItem(localItemPath, remoteFolderPath, overwriteItemIfExists);
    }

    /// <summary>
    /// This method sets the running status variable to true when the FTP client connection completes successfully.
    /// <example>
    /// For example:
    /// <code>
    /// bool isConnected = FtpClientWrapper_OnConnectCompleted(null, null);
    /// </code>
    /// will set <c>isConnected</c> to <c>true</c> if the connection was successful.
    /// </example>
    /// </summary>
    /// <param name="sender">Not used.</param>
    /// <param name="e">Event arguments (not used).</param>
    /// <returns>A boolean indicating whether the connection was successful or not.</returns>
    /// <remarks>This event handler updates the UI's indicator that an FTP connection has been established.</remarks>
    private void FtpClientWrapper_OnConnectCompleted(object sender, EventArgs e)
    {
        ftpClientIsRunningVariable.Value = true;
    }

    /// <summary>
    /// This method sets the running status of the FTP client to false when disconnected.
    /// <example>
    /// For example:
    /// <code>
    /// bool isConnected = FtpClientWrapper_IsConnected();
    /// </code>
    /// would be set to false after calling this method.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The `sender` parameter represents the object that raised the event.
    /// The `e` parameter contains additional information about the event.
    /// </remarks>
    /// <param name="sender">The source of the event.</param>
    /// <param name="e">Additional information about the event.</param>
    private void FtpClientWrapper_OnDisconnectionCompleted(object sender, EventArgs e)
    {
        ftpClientIsRunningVariable.Value = false;
        operationInProgressVariable.Value = false;
    }

    /// <summary>
    /// This method sets the value of the 'operationInProgressVariable' to false when an upload operation completes.
    /// <example>
    /// For example:
    /// <code>
    /// FtpClientWrapper.OnUploadCompleted(this, new FtpClientWrapper.UploadOperationCompletedEventArgs());
    /// </code>
    /// triggers the event handler with the specified arguments, which then calls this method.
    /// </example>
    /// </summary>
    /// <param name="sender">The source of the event (not used).</param>
    /// <param name="e">The event arguments containing details about the upload operation completion.</param>
    private void FtpClientWrapper_OnUploadCompleted(object sender, FtpClientWrapper.UploadOperationCompletedEventArgs e)
    {
        operationInProgressVariable.Value = false;
    }

    /// <summary>
    /// This method sets the 'operationInProgress' variable to false after an FTP download completes.
    /// <example>
    /// For example:
    /// <code>
    /// bool operationStatus = operationInProgressVariable.Value;
    /// </code>
    /// would evaluate to true if the download was completed successfully.
    /// </example>
    /// </summary>
    /// <remarks>
    /// The 'sender' parameter represents the object that raised the event, which in this case is the 'FtpClientWrapper'.
    /// The 'e' parameter contains information about the download operation, including completion status.
    /// </remarks>
    /// <param name="sender">The object that raised the event (FtpClientWrapper).</param>
    /// <param name="e">Information about the download operation.</param>
    private void FtpClientWrapper_OnDownloadCompleted(object sender, FtpClientWrapper.DownloadOperationCompletedEventArgs e)
    {
        operationInProgressVariable.Value = false;
    }

    #region FtpClient classes
    private class FtpClientWrapper
    {
        public enum TlsVersion
        {
            Version_1_2 = 0,
            Version_1_3 = 1
        }

        public class FtpOptions
        {
            public string ftpServerIPAddress;
            public int ftpServerPort;
            public string ftpServerUsername;
            public string ftpServerUserPassword;
            public int connectionTimeout;
            public string clientCertificateFile;
            public string clientPrivateKeyFile;
            public bool useFtps;
            public TlsVersion tlsVersion = TlsVersion.Version_1_2;
        }

        public class DownloadOperationCompletedEventArgs : EventArgs
        {
            public string remoteItemPath;
            public string localFolderPath;
            public bool itemIsDirectory;
            public bool isSuccess = false;
        }

        public class UploadOperationCompletedEventArgs : EventArgs
        {
            public string localItemPath;
            public string remoteFolderPath;
            public bool itemIsDirectory;
            public bool isSuccess = false;
        }

        public event EventHandler<EventArgs> OnConnectionSuccessfullyCompleted = delegate { };
        public event EventHandler<EventArgs> OnDisconnectionCompleted = delegate { };
        public event EventHandler<DownloadOperationCompletedEventArgs> OnDownloadCompleted = delegate { };
        public event EventHandler<UploadOperationCompletedEventArgs> OnUploadCompleted = delegate { };

        public Action<FtpProgress> progressAction = delegate { };

        public FtpClientWrapper(IUAObject logicObject)
        {
            this.logicObject = logicObject;
            certificateUtils = new CertificateUtils(logicObject, Project.Current.ApplicationDirectory);
        }

        /// <summary>
        /// Retrieves all directory items under a specified path on an FTP server.
        /// <example>
        /// For example:
        /// <code>
        /// var folders = ListAllFolders("path/to/folder");
        /// </code>
        /// Results in <c>folders</c> containing directories matching the specified path.
        /// </example>
        /// </summary>
        /// <param name="path">The FTP server path to search for directories.</param>
        /// <returns>An enumerable collection of <see cref="FtpListItem"/> representing directories found at the specified path.</returns>
        /// <remarks>
        /// The method uses the <see cref="ftpClient.GetListing(string)"/> method to fetch listing data from the FTP server.
        /// It filters the entries based on their type, ensuring only directories are included in the returned collection.
        /// </remarks>
        public IEnumerable<FtpListItem> ListAllFolders(string path)
        {
            try
            {
                return ftpClient.GetListing(path)
                    .Where(entry => entry.Type == FtpObjectType.Directory);
            }
            catch (Exception ex)
            {
                throw new Exception($"Unable to read the list of folders from the FTP server: {GetExceptionMessage(ex)}");
            }
        }

        /// <summary>
        /// This method retrieves all file items listed on an FTP server at the specified path.
        /// <example>
        /// For example:
        /// <code>
        /// var fileList = ListAllFiles("ftp://server/path/to/files");
        /// </code>
        /// Results in <c>fileList</c> containing instances of <see cref="FtpListItem"/>.
        /// </example>
        /// </summary>
        /// <param name="path">The FTP server path to retrieve files from.</param>
        /// <returns>An enumerable collection of <see cref="FtpListItem"/> objects representing the files found.</returns>
        /// <remarks>
        /// The method uses <see cref="ftpClient.GetListing"/> to get the listing of the directory,
        /// filters it based on the type using <see cref="entry => entry.Type == FtpObjectType.File"/>,
        /// and throws an exception with an informative message if an error occurs during execution.
        /// </remarks>
        public IEnumerable<FtpListItem> ListAllFiles(string path)
        {
            try
            {
                return ftpClient.GetListing(path)
                    .Where(entry => entry.Type == FtpObjectType.File);
            }
            catch (Exception ex)
            {
                throw new Exception($"Unable to read the list of files from the FTP server: {GetExceptionMessage(ex)}");
            }
        }

        /// <summary>
        /// Checks if the FTP server is running on Windows.
        /// <example>
        /// For example:
        /// <code>
        /// bool isWindowsFtpServer = IsWindowsFtpServer();
        /// </code>
        /// Returns true if the FTP server is running on Windows, otherwise returns false.
        /// </example>
        /// </summary>
        /// <returns>
        /// A boolean indicating whether the FTP server is running on Windows.
        /// </returns>
        public bool IsWindowsFtpServer()
        {
            try
            {
                return ftpClient.ServerOS == FtpOperatingSystem.Windows;
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"Unable to detect the FTP server's operating system: {GetExceptionMessage(ex)}");
                return false;
            }
        }

        /// <summary>
        /// Checks if the specified directory exists on an FTP server.
        /// </summary>
        /// <param name="path">The path of the directory to check.</param>
        /// <returns>
        /// Returns true if the directory exists; otherwise, false.
        /// </returns>
        public bool IsDirectory(string path)
        {
            try
            {
                return ftpClient.DirectoryExists(path);
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"Unable to retrieve folder '{path}' information from the FTP server: {GetExceptionMessage(ex)}");
                return false;
            }
        }

        /// <summary>
        /// Determines whether a file exists on an FTP server.
        /// <example>
        /// For example:
        /// <code>
        /// bool result = IsFile("ftp://server/path/to/file.txt");
        /// </code>
        /// results in <c>result</c> being true if the file exists, or false otherwise.
        /// </example>
        /// </summary>
        /// <param name="path">The path to the file on the FTP server.</param>
        /// <returns>
        /// A boolean indicating whether the file exists on the FTP server.
        /// </returns>
        /// <remarks>
        /// Logs an error message with details about the failed attempt to retrieve file information.
        /// </remarks>
        public bool IsFile(string path)
        {
            try
            {
                return ftpClient.FileExists(path);
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"Unable to retrieve file '{path}' information from the FTP server: {GetExceptionMessage(ex)}");
                return false;
            }
        }

        /// <summary>
        /// Retrieves the file size from an FTP server.
        /// If unable to retrieve the file size, returns 0.
        /// </summary>
        /// <param name="filePath">The path to the file on the FTP server.</param>
        /// <returns>The file size if successful, otherwise 0.</returns>
        public long GetFileSize(string filePath)
        {
            try
            {
                var size = ftpClient.GetFileSize(filePath);
                return size != -1 ? size : 0;
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"Unable to read file size of file '{filePath}': {GetExceptionMessage(ex)}");
                return 0;
            }
        }

        /// <summary>
        /// This method initiates the long-running task for connecting to an FTP server.
        /// <example>
        /// For example:
        /// <code>
        /// Connect(new FtpOptions());
        /// </code>
        /// results in the asynchronous operation starting.
        /// </example>
        /// </summary>
        /// <param name="ftpClientOptions">The options required for establishing the FTP connection.</param>
        /// <remarks>
        /// The method starts the long-running task asynchronously using the provided options.
        /// </remarks>
        public void Connect(FtpOptions ftpClientOptions)
        {
            connectionTask = new LongRunningTask(ConnectLongRunningTask, ftpClientOptions, logicObject);
            connectionTask.Start();
        }

        /// <summary>
        /// This method starts a long-running task that will be responsible for disconnecting from the system.
        /// <example>
        /// For example:
        /// <code>
        /// Disconnect();
        /// </code>
        /// results in the long-running task starting immediately.
        /// </example>
        /// </summary>
        /// <remarks>
        /// The task is defined as `LongRunningTask` with parameters `DisconnectLongRunningTask` and `logicObject`.
        /// </remarks>
        public void Disconnect()
        {
            var disconnectLongRunningTask = new LongRunningTask(DisconnectLongRunningTask, logicObject);
            disconnectLongRunningTask.Start();
        }

        /// <summary>
        /// This method downloads an item from a remote path to a specified local folder.
        /// It checks if download execution is possible before proceeding.
        /// If the download can be executed, it uses the provided FTP client wrapper to perform the download operation.
        /// The function also handles cases where the item exists locally and decides whether to overwrite it based on the 'overwriteItemIfExists' flag.
        /// </summary>
        /// <param name="localFolderPath">The local folder path where the item will be downloaded.</param>
        /// <param name="remoteItemPath">The remote file or directory path to be downloaded.</param>
        /// <param name="overwriteItemIfExists">A boolean indicating whether to overwrite the local item if it already exists.</param>
        public void DownloadItem(string localFolderPath, string remoteItemPath, bool overwriteItemIfExists)
        {
            var localFolderPathResourceUri = new ResourceUri(localFolderPath);

            var downloadLongRunningTaskArguments = new DownloadLongRunningTaskArguments
            {
                localFolderPath = localFolderPathResourceUri.Uri,
                remoteItemPath = remoteItemPath,
                overwriteItemIfExists = overwriteItemIfExists
            };
            var downloadLongRunningTask = new LongRunningTask(DownloadLongRunningTask, downloadLongRunningTaskArguments, logicObject);

            downloadLongRunningTask.Start();
        }

        /// <summary>
        /// This method uploads an item from the local path to the specified remote folder path with the option to overwrite existing items.
        /// </summary>
        /// <param name="localItemPath">The path of the local file or directory to be uploaded.</param>
        /// <param name="remoteFolderPath">The destination folder on the FTP server where the item will be uploaded.</param>
        /// <param name="overwriteItemIfExists">A boolean flag indicating whether to overwrite an existing item at the remote location.</param>
        /// <remarks>
        /// If upload cannot be executed, this method does nothing.
        /// </remarks>
        public void UploadItem(string localItemPath, string remoteFolderPath, bool overwriteItemIfExists)
        {
            var localItemPathResourceUri = new ResourceUri(localItemPath);

            var uploadLongRunningTaskArguments = new UploadLongRunningTaskArguments
            {
                localItemPath = localItemPathResourceUri.Uri,
                remoteFolderPath = remoteFolderPath,
                overwriteItemIfExists = overwriteItemIfExists
            };
            var uploadLongRunningTask = new LongRunningTask(UploadLongRunningTask, uploadLongRunningTaskArguments, logicObject);

            uploadLongRunningTask.Start();
        }

        /// <summary>
        /// This method connects to an FTP server using the provided options.
        /// </summary>
        /// <param name="task">The long-running task that will be executed.</param>
        /// <param name="arguments">The arguments containing the necessary details for the connection.</param>
        private void ConnectLongRunningTask(LongRunningTask task, object arguments)
        {
            try
            {
                var ftpClientOptions = arguments as FtpOptions;

                var ftpConfig = new FtpConfig()
                {
                    ConnectTimeout = ftpClientOptions.connectionTimeout,
                    DataConnectionType = FtpDataConnectionType.AutoPassive
                };

                if (ftpClientOptions.useFtps)
                {
                    ftpConfig.EncryptionMode = FtpEncryptionMode.Explicit;

                    switch(ftpClientOptions.tlsVersion)
                    {
                        case TlsVersion.Version_1_3:
                            ftpConfig.SslProtocols = SslProtocols.Tls13;
                            break;
                        case TlsVersion.Version_1_2:
                        default:
                            ftpConfig.SslProtocols = SslProtocols.Tls12;
                            break;
                    }

                    var cert = GetCertificate(ftpClientOptions.clientCertificateFile, ftpClientOptions.clientPrivateKeyFile);
                    ftpConfig.ClientCertificates.Add(cert);
                }                

                ftpClient = new FtpClient()
                {
                    Host = ftpClientOptions.ftpServerIPAddress,
                    Port = ftpClientOptions.ftpServerPort,
                    Credentials = new NetworkCredential(ftpClientOptions.ftpServerUsername, ftpClientOptions.ftpServerUserPassword),
                    Config = ftpConfig
                };

                ftpClient.Encoding = System.Text.Encoding.UTF8;

                if (ftpClientOptions.useFtps)
                    ftpClient.ValidateCertificate += (control, args) => args.Accept = true;


                ftpClient.Connect();
                if (!ftpClient.IsConnected)
                {
                    Log.Error("FtpClientWrapper", $"FTP client connection to {ftpClient.Host} failed, {ftpClient.LastReply.Message}");
                    DisconnectLongRunningTask();
                    return;
                }

                Log.Info("FtpClientWrapper", $"Successfully connected to the FTP server on endpoint {ftpClient.SocketRemoteEndPoint}");
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"Could not connect to the FTP server {ftpClient.Host}: {GetExceptionMessage(ex)}");
                DisconnectLongRunningTask();
                return;
            }

            OnConnectionSuccessfullyCompleted(this, EventArgs.Empty);
        }

        /// <summary>
        /// This method attempts to disconnect from an FTP client and dispose of it.
        /// If successful, logs that the FTP client was disconnected.
        /// If an exception occurs during the process, it logs the error with details.
        /// Finally, it sets the FTP client reference to null and calls an event handler for disconnection completion.
        /// </summary>
        /// <remarks>
        /// This method handles potential exceptions gracefully by logging errors and ensuring proper cleanup.
        /// It assumes `ftpClient` is nullable, so it's properly disposed before attempting to connect again.
        /// </remarks>
        private void DisconnectLongRunningTask()
        {
            try
            {
                ftpClient?.Disconnect();
                ftpClient?.Dispose();

                Log.Info("FtpClientWrapper", "FTP client successfully disconnected");
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"Unable to disconnect FTP client: {GetExceptionMessage(ex)}");
            }
            finally
            {
                ftpClient = null;
                OnDisconnectionCompleted(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// This method downloads a long-running task from an FTP server based on provided arguments.
        /// <example>
        /// For example:
        /// <code>
        /// LongRunningTask task = ...; // Initialize your task
        /// object arguments = ...; // Provide appropriate arguments for downloading
        /// DownloadLongRunningTask(task, arguments);
        /// </code>
        /// Results in the task's status being updated accordingly.
        /// </example>
        /// </summary>
        /// <param name="task">The long-running task to be downloaded.</param>
        /// <param name="arguments">The arguments containing the necessary details for the download operation.</param>
        /// <returns>
        /// A completion event argument containing information about the download process.
        /// </returns>
        /// <remarks>
        /// The method checks if the specified local folder exists before attempting the download.
        /// If the folder does not exist, it logs an error message and calls the `OnDownloadCompleted` method with the event args set to indicate failure.
        /// After checking the existence of the directory, it determines whether the target path is a directory or a file and performs the corresponding download action.
        /// Upon successful download, it sets the success flag and other relevant properties in the event args and calls the `OnDownloadCompleted` method to notify that the download has been completed successfully.
        /// </remarks>
        private void DownloadLongRunningTask(LongRunningTask task, object arguments)
        {
            var downloadLongRunningTaskArguments = (DownloadLongRunningTaskArguments)arguments;
            string localFolderPath = downloadLongRunningTaskArguments.localFolderPath;
            string remoteItemPath = downloadLongRunningTaskArguments.remoteItemPath;
            bool overwriteItemIfExists = downloadLongRunningTaskArguments.overwriteItemIfExists;

            var downloadCompletedEventArgs = new DownloadOperationCompletedEventArgs();

            if (!Directory.Exists(localFolderPath))
            {
                Log.Error("FtpClientWrapper", $"Cannot download '{remoteItemPath}' to '{localFolderPath}' because the destination is not a valid folder");
                OnDownloadCompleted(this, downloadCompletedEventArgs);
                return;
            }

            bool itemIsDirectory = IsDirectory(remoteItemPath);

            bool isSuccess;
            if (itemIsDirectory)
                isSuccess = DownloadFolderFromFtpServer(localFolderPath, remoteItemPath, overwriteItemIfExists);
            else
                isSuccess = DownloadFileFromFtpServer(localFolderPath, remoteItemPath, overwriteItemIfExists);

            if (isSuccess)
            {
                downloadCompletedEventArgs.isSuccess = true;
                downloadCompletedEventArgs.itemIsDirectory = itemIsDirectory;
                downloadCompletedEventArgs.remoteItemPath = remoteItemPath;
                downloadCompletedEventArgs.localFolderPath = localFolderPath;
            }

            OnDownloadCompleted(this, downloadCompletedEventArgs);
        }

        /// <summary>
        /// This method downloads a file from an FTP server to a specified local folder.
        /// </summary>
        /// <param name="localFolderPath"> The local folder path where the file will be downloaded.</param>
        /// <param name="remoteFilePath"> The remote file path on the FTP server.</param>
        /// <param name="overwriteItemIfExists"> A boolean indicating whether to overwrite the local file if it already exists.</param>
        /// <returns>
        /// A boolean indicating whether the download was successful.
        /// </returns>
        private bool DownloadFileFromFtpServer(string localFolderPath, string remoteFilePath, bool overwriteItemIfExists)
        {
            string remoteFileName = FtpPath.GetLastToken(remoteFilePath);
            var fullLocalFilePath = Path.Combine(localFolderPath, remoteFileName);

            Log.Info("FtpClientWrapper", $"Download of file '{remoteFilePath}' to '{fullLocalFilePath}' started");

            try
            {
                FtpLocalExists fileLocalExistsOption = overwriteItemIfExists ? FtpLocalExists.Overwrite : FtpLocalExists.Skip;
                var downloadResult = ftpClient.DownloadFile(fullLocalFilePath, remoteFilePath, fileLocalExistsOption, FtpVerify.None, (progress) =>
                {
                    progressAction(progress);
                });

                if (downloadResult == FtpStatus.Failed)
                {
                    Log.Error("FtpClientWrapper", $"Unable to download file '{remoteFilePath}' to '{fullLocalFilePath}'");
                    return false;
                }

                if (downloadResult == FtpStatus.Skipped)
                {
                    Log.Info("FtpClientWrapper", $"Download of file '{remoteFilePath}' to '{fullLocalFilePath}' was skipped because it already exists");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"An exception occurred while downloading file '{remoteFilePath}': {GetExceptionMessage(ex)}");
                return false;
            }

            Log.Info("FtpClientWrapper", $"File '{remoteFilePath}' downloaded successfully to '{fullLocalFilePath}'");

            return true;
        }

        /// <summary>
        /// This method downloads a folder from an FTP server to a specified local folder.
        /// </summary>
        /// <param name="localFolderPath"> The local folder path where the folder will be downloaded.</param>
        /// <param name="remoteFolderPath"> The remote folder path on the FTP server.</param>
        /// <param name="overwriteItemIfExists"> A boolean indicating whether to overwrite the local folder if it already exists.</param>
        /// <returns>
        /// A boolean indicating whether the download was successful.
        /// </returns>
        private bool DownloadFolderFromFtpServer(string localFolderPath, string remoteFolderPath, bool overwriteItemIfExists)
        {
            var remoteFolderName = FtpPath.GetLastToken(remoteFolderPath);
            var fullLocalFolderPath = FtpPath.Combine(localFolderPath, remoteFolderName);

            Log.Info("FtpClientWrapper", $"Download of folder '{remoteFolderPath}' to '{fullLocalFolderPath}' started");

            try
            {
                FtpLocalExists fileLocalExistsOption = overwriteItemIfExists ? FtpLocalExists.Overwrite : FtpLocalExists.Skip;
                var downloadResults = ftpClient.DownloadDirectory(fullLocalFolderPath, remoteFolderPath, FtpFolderSyncMode.Update, fileLocalExistsOption, FtpVerify.None, null, (progress) =>
                {
                    progressAction(progress);
                });

                foreach (var ftpResult in downloadResults)
                {
                    if (ftpResult.IsFailed)
                        Log.Error("FtpClientWrapper", $"Unable to download file '{ftpResult.RemotePath}' to '{fullLocalFolderPath}'");
                }

                Log.Info("FtpClientWrapper", $"Folder '{remoteFolderPath}' downloaded successfully to '{fullLocalFolderPath}'");
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"An exception occurred while downloading folder '{remoteFolderPath}': {GetExceptionMessage(ex)}");
                return false;
            }

            return true;
        }

        /// <summary>
        /// This method uploads a long-running task to an FTP server.
        /// <example>
        /// For example:
        /// <code>
        /// LongRunningTask task = ...;
        /// object arguments = ...; // Assume it's an instance of UploadLongRunningTaskArguments.
        /// UploadLongRunningTask(task, arguments);
        /// </code>
        /// The method will log errors and notify listeners about the upload completion based on the success or failure of the operation.
        /// </example>
        /// </summary>
        /// <param name="task">The long-running task to be uploaded.</param>
        /// <param name="arguments">The arguments containing information about the task, such as local path, remote folder path, and overwrite options.</param>
        /// <returns>
        /// A boolean indicating whether the upload was successful.
        /// </returns>
        /// <remarks>
        /// If the destination is not a valid directory, an error message is logged and the upload is aborted.
        /// Otherwise, the method attempts to upload either a folder or a file to the specified remote location.
        /// After the upload completes, it sets appropriate properties in the upload completed event args.
        /// The final state of the upload (success/failure) is then notified through the provided event args.
        /// </remarks>
        private void UploadLongRunningTask(LongRunningTask task, object arguments)
        {
            var uploadLongRunningTaskArguments = (UploadLongRunningTaskArguments)arguments;
            string localItemPath = uploadLongRunningTaskArguments.localItemPath;
            string remoteFolderPath = uploadLongRunningTaskArguments.remoteFolderPath;
            bool overwriteItemIfExists = uploadLongRunningTaskArguments.overwriteItemIfExists;

            var uploadCompletedEventArgs = new UploadOperationCompletedEventArgs();

            if (!IsDirectory(remoteFolderPath))
            {
                Log.Error("FtpClientWrapper", $"Cannot upload '{localItemPath}' to '{remoteFolderPath}' because the destination is not a valid folder");
                OnUploadCompleted(this, uploadCompletedEventArgs);
                return;
            }

            var itemIsDirectory = Directory.Exists(localItemPath);

            bool isSuccess;
            if (itemIsDirectory)
                isSuccess = UploadFolderToFtpServer(localItemPath, remoteFolderPath, overwriteItemIfExists);
            else
                isSuccess = UploadFileToFtpServer(localItemPath, remoteFolderPath, overwriteItemIfExists);

            if (isSuccess)
            {
                uploadCompletedEventArgs.isSuccess = true;
                uploadCompletedEventArgs.itemIsDirectory = itemIsDirectory;
                uploadCompletedEventArgs.localItemPath = localItemPath;
                uploadCompletedEventArgs.remoteFolderPath = remoteFolderPath;
            }

            OnUploadCompleted(this, uploadCompletedEventArgs);
        }

        /// <summary>
        /// This method uploads a file to an FTP server.
        /// </summary>
        /// <param name="localFilePath"> The local file path to be uploaded.</param>
        /// <param name="remoteFolderPath"> The remote folder path on the FTP server.</param>
        /// <param name="overwriteItemIfExists"> A boolean indicating whether to overwrite the file if it already exists.</param>
        /// <returns>
        /// A boolean indicating whether the upload was successful.
        /// </returns>
        private bool UploadFileToFtpServer(string localFilePath, string remoteFolderPath, bool overwriteItemIfExists)
        {
            var fullFileRemotePath = FtpPath.Combine(remoteFolderPath, Path.GetFileName(localFilePath));

            Log.Info("FtpClientWrapper", $"Upload of file '{localFilePath}' to '{fullFileRemotePath}' started");

            try
            {
                var fileRemoteExistsOption = overwriteItemIfExists ? FtpRemoteExists.Overwrite : FtpRemoteExists.Skip;
                var ftpStatus = ftpClient.UploadFile(localFilePath, fullFileRemotePath, fileRemoteExistsOption, false, FtpVerify.None, (progress) =>
                {
                    progressAction(progress);
                });

                if (ftpStatus == FtpStatus.Failed)
                {
                    Log.Error("FtpClientWrapper", $"Unable to upload file '{localFilePath}' to '{fullFileRemotePath}'");
                    return false;
                }

                if (ftpStatus == FtpStatus.Skipped)
                {
                    Log.Info("FtpClientWrapper", $"Upload of file '{localFilePath}' to '{fullFileRemotePath}' was skipped because it already exists");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"An exception occurred while uploading file '{localFilePath}': {GetExceptionMessage(ex)}");
                return false;
            }

            Log.Info("FtpClientWrapper", $"File '{localFilePath}' uploaded successfully to '{fullFileRemotePath}'");
            return true;
        }

        /// <summary>
        /// This method uploads a folder to an FTP server.
        /// It creates the folder on the server if it doesn't exist and uploads all files within it.
        /// If the folder already exists, it skips the upload based on the overwrite option.
        /// If the upload is successful, it returns true; otherwise, it returns false.
        /// </summary>
        /// <param name="localFolderPath"> The local folder path to be uploaded.</param>
        /// <param name="remoteFolderPath"> The remote folder path on the FTP server.</param>
        /// <param name="overwriteItemIfExists"> A boolean indicating whether to overwrite the folder if it already exists.</param>
        /// <returns>
        /// A boolean indicating whether the upload was successful.
        /// </returns>
        private bool UploadFolderToFtpServer(string localFolderPath, string remoteFolderPath, bool overwriteItemIfExists)
        {
            var fullFolderRemotePath = FtpPath.Combine(remoteFolderPath, Path.GetFileName(localFolderPath));

            Log.Info("FtpClientWrapper", $"Upload of folder '{localFolderPath}' to '{fullFolderRemotePath}' started");

            try
            {
                var fileRemoteExistsOption = overwriteItemIfExists ? FtpRemoteExists.Overwrite : FtpRemoteExists.Skip;
                var uploadResults = ftpClient.UploadDirectory(localFolderPath, fullFolderRemotePath, FtpFolderSyncMode.Update, fileRemoteExistsOption, FtpVerify.None, null, (progress) =>
                {
                    progressAction(progress);
                });

                foreach (FtpResult ftpResult in uploadResults)
                {
                    if (ftpResult.IsFailed)
                        Log.Error("FtpClientWrapper", $"Unable to upload file '{ftpResult.LocalPath}' to '{fullFolderRemotePath}'");
                }

                Log.Info("FtpClientWrapper", $"Upload of folder '{localFolderPath}' to '{fullFolderRemotePath}' completed");
            }
            catch (Exception ex)
            {
                Log.Error("FtpClientWrapper", $"An exception occurred while uploading file '{localFolderPath}': {GetExceptionMessage(ex)}");
                return false;
            }

            return true;
        }

        /// <summary>
        /// This method extracts an exception message including its inner exception details.
        /// If there's no inner exception, it returns just the original message.
        /// Example usage:
        /// <code>
        /// Exception ex = new Exception("Error occurred");
        /// string errorMessage = GetExceptionMessage(ex);
        /// </code>
        /// Results in <c>errorMessage</c> having the concatenated message with inner exception information or the original message without inner exception if available.
        /// </summary>
        /// <param name="ex">The exception instance to extract the message from.</param>
        /// <returns>
        /// A string containing the exception message along with inner exception details if present, otherwise just the original message.
        /// </returns>
        private string GetExceptionMessage(Exception ex)
        {
            // FluentFTP library uses sometimes inner exceptions to explain the error.
            var innerExceptionMessage = ex.InnerException?.Message;
            if (string.IsNullOrEmpty(innerExceptionMessage))
                return ex.Message;

            return ex.Message + " InnerException: " + innerExceptionMessage;
        }

        private struct UploadLongRunningTaskArguments
        {
            public string localItemPath;
            public string remoteFolderPath;
            public bool overwriteItemIfExists;
        };

        private struct DownloadLongRunningTaskArguments
        {
            public string localFolderPath;
            public string remoteItemPath;
            public bool overwriteItemIfExists;
        };

        /// <summary>
        /// Retrieves or generates a certificate based on provided file paths.
        /// If both clientCertificateFile and clientPrivateKeyFile are present, it uses them to load the certificate.
        /// Otherwise, it checks if a new certificate needs to be generated; if so, it creates one using the default path,
        /// otherwise, it attempts to load from the provided files.
        /// </summary>
        /// <param name="clientCertificateFile">Path to the client's certificate file.</param>
        /// <param name="clientPrivateKeyFile">Path to the client's private key file.</param>
        /// <returns>A newly created or loaded X509Certificate2 object.</returns>
        /// <remarks>
        /// Example usage:
        /// <code>
        /// X509Certificate2 certificate = GetCertificate("path/to/client/cert", "path/to/client/key");
        /// </code>
        /// Results in <c>certificate</c> being set to an instance representing the certificate retrieved or generated.
        /// </remarks>
        private X509Certificate2 GetCertificate(string clientCertificateFile, string clientPrivateKeyFile)
        {
            if (!string.IsNullOrEmpty(clientCertificateFile) && !string.IsNullOrEmpty(clientPrivateKeyFile))
            {
                return certificateUtils.GetCertificate(clientCertificateFile, clientPrivateKeyFile);
            }
            else
            {
                if (certificateUtils.ShouldGenerateNewCertificate())
                    return new X509Certificate2(certificateUtils.GenerateCertificate());
                else
                    return new X509Certificate2(certificateUtils.GetCertificate());
            }
        }

        #region Certificate Utils
        public class CertificateUtils
        {
            private string certificateFileName;
            private string keyFileName;

            public CertificateUtils(IUANode logicObject, string applicationDirectory)
            {
                var logicObjectId = logicObject.NodeId.Id.ToString();
                certificateFileName = Path.Combine(applicationDirectory, "PKI", "Own", "Certs", $"FtpClientCert{logicObjectId}.der");
                keyFileName = Path.Combine(applicationDirectory, "PKI", "Own", "Certs", $"FtpClientKey{logicObjectId}.pem");
            }

            /// <summary>
            /// Determines whether a new certificate should be generated based on the existence of a file with the specified name.
            /// <example>
            /// For example:
            /// <code>
            /// bool result = ShouldGenerateNewCertificate();
            /// </code>
            /// results in <c>result</c> indicating whether a new certificate should be generated (false if the file exists).
            /// </example>
            /// </summary>
            /// <returns>
            /// A boolean value indicating whether a new certificate should be generated.
            /// </returns>
            public bool ShouldGenerateNewCertificate()
            {
                return File.Exists(certificateFileName) ? false : true;
            }

            /// <summary>
            /// This method retrieves an X509 certificate from the specified file(s).
            /// If no files are provided, it defaults to using the default filenames.
            /// It imports the private key into the certificate object.
            /// The method then exports the certificate as a PFX file containing both the public and private keys.
            /// </summary>
            /// <param name="certificateFile">Path to the certificate file.</param>
            /// <param name="keyFile">Path to the private key file.</param>
            /// <returns>A new X509Certificate2 object representing the certificate with embedded private key.</returns>
            /// <remarks>
            /// Example usage:
            /// <code>
            /// X509Certificate2 certificate = GetCertificate("cert.pfx", "key.pvk");
            /// </code>
            /// Results in a certificate that contains the private key for further use.
            /// </remarks>
            public X509Certificate2 GetCertificate(string certificateFile = null, string keyFile = null)
            {
                if (string.IsNullOrEmpty(certificateFile))
                    certificateFile = certificateFileName;
                if (string.IsNullOrEmpty(keyFile))
                    keyFile = keyFileName;

                using (RSA rsaPrivateKey = RSA.Create())
                {
                    var pemPrivateKeyFile = File.ReadAllText(keyFile).ToCharArray();
                    rsaPrivateKey.ImportFromPem(pemPrivateKeyFile);

                    using (X509Certificate2 certificate = new X509Certificate2(certificateFile))
                    using (X509Certificate2 certificateWithPrivateKey = certificate.CopyWithPrivateKey(rsaPrivateKey))
                    {

                        return new X509Certificate2(certificateWithPrivateKey.Export(X509ContentType.Pfx));
                    }
                }
            }


            /// <summary>
            /// Generates a self-signed certificate for FTP client use.
            /// <example>
            /// For example:
            /// <code>
            /// X509Certificate2 certificate = GenerateCertificate();
            /// </code>
            /// results in <c>certificate</c> containing the generated certificate.
            /// </example>
            /// </summary>
            /// <returns>
            /// A <see cref="X509Certificate2"/> object representing the generated certificate.
            /// </returns>
            public X509Certificate2 GenerateCertificate()
            {
                using (var rsa = RSA.Create(4096))
                {
                    CertificateRequest req = new CertificateRequest(
                        "CN=FTPClient",
                        rsa,
                        HashAlgorithmName.SHA256,
                        RSASignaturePadding.Pkcs1);

                    req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));

                    req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, false));

                    req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.8") }, true));

                    req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));

                    Save(keyFileName, rsa.ExportRSAPrivateKey(), "-----BEGIN RSA PRIVATE KEY-----\r\n", "\r\n-----END RSA PRIVATE KEY-----");

                    using (var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(365)))
                    {
                        Save(certificateFileName, cert.Export(X509ContentType.Cert), "-----BEGIN CERTIFICATE-----\r\n", "\r\n-----END CERTIFICATE-----");
                        return GetCertificate();
                    }
                }
            }

            /// <summary>
            /// Saves a certificate to a specified file with optional headers and footers.
            /// If the directory does not exist, it will be created.
            /// The certificate data is encoded using Base64 before saving.
            /// </summary>
            /// <param name="fileName">The path where the certificate will be saved.</param>
            /// <param name="certificateRaw">The raw bytes of the certificate.</param>
            /// <param name="header">Optional text that goes at the beginning of the file content.</param>
            /// <param name="footer">Optional text that goes at the end of the file content.</param>
            private void Save(string fileName, byte[] certificateRaw, string header, string footer)
            {
                var filePath = Path.GetDirectoryName(fileName);
                if (!Directory.Exists(filePath))
                    Directory.CreateDirectory(filePath);
                File.WriteAllText(fileName, $"{header}{Convert.ToBase64String(certificateRaw, Base64FormattingOptions.InsertLineBreaks)}{footer}");
            }
        }
        #endregion

        private FtpClient ftpClient;
        private LongRunningTask connectionTask;
        private readonly IUAObject logicObject;
        private readonly CertificateUtils certificateUtils;
    }

    private static class FtpPath
    {
        /// <summary>
        /// Combines two paths by adding '/' at appropriate positions or normalizing them.
        /// If either path starts with '/', it adds '/' before the other path.
        /// Otherwise, it normalizes the paths by appending '/' at the end of one path and the beginning of the other.
        /// </summary>
        /// <param name="path1">First path to combine.</param>
        /// <param name="path2">Second path to combine.</param>
        /// <returns>A normalized combined path.</returns>
        public static string Combine(string path1, string path2)
        {
            if (path1 == "/")
                return NormalizePath("/" + path2);

            if (path1.EndsWith("/") || path2.StartsWith("/"))
                return NormalizePath(path1 + path2);

            return NormalizePath(path1 + "/" + path2);
        }

        /// <summary>
        /// Normalizes the provided path and extracts the last token.
        /// If the path is invalid or does not contain a forward slash, an error message is logged.
        /// The extracted token is then trimmed and replaced with an empty string for FtpRoot.
        /// Otherwise, it is returned as-is.
        /// </summary>
        /// <param name="path">The path from which to extract the last token.</param>
        /// <returns>The last token of the normalized path, optionally replacing '/' with '' for FtpRoot.</returns>
        public static string GetLastToken(string path)
        {
            var normalizedPath = NormalizePath(path);
            var lastForwardSlashIndex = normalizedPath.LastIndexOf("/");
            if (lastForwardSlashIndex == -1)
            {
                Log.Error("FtpClientWrapper", $"The given path '{path}' is not in a valid form");
                return string.Empty;
            }

            var result = normalizedPath.Substring(lastForwardSlashIndex);
            if (result == "/")
                return "FtpRoot";

            return result.Replace("/", string.Empty);
        }

        /// <summary>
        /// This method normalizes the provided file system path and extracts its parent directory.
        /// If the path does not contain a forward slash or starts with one, it returns an empty string.
        /// Otherwise, it returns the substring from the beginning up to but excluding the last forward slash.
        /// </summary>
        /// <param name="currentPath">The original file system path.</param>
        /// <returns>The parent directory of the given path as a string.</returns>
        public static string GetParentPath(string currentPath)
        {
            var normalizedPath = NormalizePath(currentPath);
            var lastForwardSlashIndex = normalizedPath.LastIndexOf("/");
            if (lastForwardSlashIndex == -1)
            {
                Log.Error("FtpClientWrapper", $"The given path '{currentPath}' is not in a valid form");
                return string.Empty;
            }

            // e.g. the parent folder of /myFolder is /
            if (lastForwardSlashIndex == 0)
                return "/";

            return normalizedPath.Substring(0, lastForwardSlashIndex);
        }

        /// <summary>
        /// This method normalizes an FTP path by replacing backslashes with forward slashes.
        /// <example>
        /// For example:
        /// <code>
        /// string normalizedPath = NormalizePath("C:\\Users\\Example\\Documents");
        /// </code>
        /// results in <c>normalizedPath</c>'s having the value "/Users/Example/Documents".
        /// </example>
        /// </summary>
        /// <param name="ftpPathToNormalize">The FTP path to normalize.</param>
        /// <returns>
        /// A string representing the normalized FTP path.
        /// </returns>
        private static string NormalizePath(string ftpPathToNormalize)
        {
            return ftpPathToNormalize.Replace("\\", "/");
        }
    }
    #endregion

    /// <summary>
    /// This method reads the configuration variables from the FtpClientLogic object.
    /// If any variable is not found, it throws a CoreConfigurationException with an appropriate message.
    /// </summary>
    private void ReadNetLogicConfigurationVariables()
    {
        ftpServerIPAddressVariable = LogicObject.GetVariable("FtpServerIPAddress");
        if (ftpServerIPAddressVariable == null)
            throw new CoreConfigurationException("FtpServerIPAddress variable not found in FtpClientLogic");

        ftpServerPortVariable = LogicObject.GetVariable("FtpServerPort");
        if (ftpServerPortVariable == null)
            throw new CoreConfigurationException("FtpServerPort variable not found in FtpClientLogic");

        usernameVariable = LogicObject.GetVariable("FtpServerUsername");
        if (usernameVariable == null)
            throw new CoreConfigurationException("FtpServerUsername variable not found in FtpClientLogic");

        passwordVariable = LogicObject.GetVariable("FtpServerUserPassword");
        if (passwordVariable == null)
            throw new CoreConfigurationException("FtpServerUserPassword variable not found in FtpClientLogic");

        overwriteFileIfExistsVariable = LogicObject.GetVariable("OverwriteFileIfExists");
        if (overwriteFileIfExistsVariable == null)
            throw new CoreConfigurationException("OverwriteFileIfExists variable not found in FtpClientLogic");

        operationInProgressVariable = LogicObject.GetVariable("FtpClientOperationInProgress");
        if (operationInProgressVariable == null)
            throw new CoreConfigurationException("FtpClientOperationInProgress variable not found in FtpClientLogic");

        ftpClientIsRunningVariable = LogicObject.GetVariable("FtpClientIsRunning");
        if (ftpClientIsRunningVariable == null)
            throw new CoreConfigurationException("FtpClientIsRunning variable not found in FtpClientLogic");

        clientCertificateFileVariable = LogicObject.GetVariable("ClientCertificateFile");
        if (clientCertificateFileVariable == null)
            throw new CoreConfigurationException("ClientCertificateFile variable not found");

        clientPrivateKeyFileVariable = LogicObject.GetVariable("ClientPrivateKeyFile");
        if (clientPrivateKeyFileVariable == null)
            throw new CoreConfigurationException("ClientPrivateKeyFile variable not found");

        useFtpsVariable = LogicObject.GetVariable("UseFTPS");
        if (useFtpsVariable == null)
            throw new CoreConfigurationException("UseFTPS variable not found");

        tlsVersionVariable = LogicObject.GetVariable("TLSVersion");
        if (tlsVersionVariable == null)
            throw new CoreConfigurationException("TLSVersion variable not found");
    }

    /// <summary>
    /// This method adds namespace prefix to the specified FTOptix runtime folder URI.
    /// If the resource URI starts with "%APPLICATIONDIR" or "%PROJECTDIR", it appends the namespace prefix to it.
    /// The modified URI includes the namespace index from the logic object's node ID.
    /// </summary>
    /// <param name="resourceUriString">The original resource URI string to be modified.</param>
    /// <returns>The modified resource URI string with the namespace prefix added.</returns>
    private string AddNamespacePrefixToFTOptixRuntimeFolder(string resourceUriString)
    {
        if (resourceUriString.StartsWith("%APPLICATIONDIR") || resourceUriString.StartsWith("%PROJECTDIR"))
            resourceUriString = $"ns={LogicObject.NodeId.NamespaceIndex};{resourceUriString}";

        return resourceUriString;
    }

    /// <summary>
    /// Checks if Ftp client is both running and not busy before attempting to download an element.
    /// If conditions are met, returns true; otherwise, logs errors and returns false.
    /// </summary>
    /// <returns>
    /// Returns true if the Ftp client can be executed successfully, or false if it cannot due to the client not being running or busy.
    /// </returns>
    private bool DownloadCanBeExecuted()
    {
        bool isClientRunning = ftpClientIsRunningVariable.Value;
        if (!isClientRunning)
        {
            Log.Error("FtpClientLogic", $"Ftp client is not running, cannot download the chosen element");
            return false;
        }

        bool ftpClientIsBusy = operationInProgressVariable.Value;
        if (ftpClientIsBusy)
        {
            Log.Error("FtpClientLogic", $"Ftp client is busy, cannot download the chosen element");
            return false;
        }

        return true;
    }

    /// <summary>
    /// This method checks if the FTP client is running and not busy before attempting an upload operation.
    /// If either condition is met, it logs an error message and returns false indicating that the upload cannot proceed.
    /// Otherwise, it returns true allowing the upload to be executed.
    /// </summary>
    /// <returns>
    /// A boolean value indicating whether the upload can be executed or not based on the conditions checked.
    /// </returns>
    private bool UploadCanBeExecuted()
    {
        bool isClientRunning = ftpClientIsRunningVariable.Value;
        if (!isClientRunning)
        {
            Log.Error("FtpClientLogic", $"Ftp client is not running, cannot upload the chosen element");
            return false;
        }

        bool ftpClientIsBusy = operationInProgressVariable.Value;
        if (ftpClientIsBusy)
        {
            Log.Error("FtpClientLogic", $"Ftp client is busy, cannot upload the chosen element");
            return false;
        }

        return true;
    }

    private FtpClientWrapper ftpClientWrapper;

    private IUAVariable ftpServerIPAddressVariable;
    private IUAVariable ftpServerPortVariable;
    private IUAVariable usernameVariable;
    private IUAVariable passwordVariable;
    private IUAVariable overwriteFileIfExistsVariable;
    private IUAVariable operationInProgressVariable;
    private IUAVariable ftpClientIsRunningVariable;
    private IUAVariable clientCertificateFileVariable;
    private IUAVariable clientPrivateKeyFileVariable;
    private IUAVariable useFtpsVariable;
    private IUAVariable tlsVersionVariable;

    private readonly int connectionTimeout = 2000;
}
