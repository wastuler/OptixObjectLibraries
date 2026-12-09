#region Using directives
using System;
using UAManagedCore;
using OpcUa = UAManagedCore.OpcUa;
using FTOptix.NativeUI;
using FTOptix.HMIProject;
using FTOptix.UI;
using FTOptix.Core;
using FTOptix.CoreBase;
using FTOptix.NetLogic;
using FTOptix.DataLogger;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using Utilities;
using System.Text.RegularExpressions;
#endregion

namespace Utilities
{
    public class FileSignAndVerifyUtilities
    {
        /// <summary>
        /// This method formats a given key by breaking it into multiple lines with a specified length per line.
        /// <example>
        /// For example:
        /// <code>
        /// string formattedKey = GetFormattedKey("verylongkeythatwillbebrokenintolevelsofseverallines");
        /// </code>
        /// results in <c>formattedKey</c>'s having each line containing up to 64 characters from the original key.
        /// </example>
        /// <param name="key">The key to be formatted.</param>
        /// <returns>
        /// A string representation of the formatted key.
        /// </returns>
        public static string GetFormattedKey(string key)
        {
            string result = "";
            int offset = 0;
            const int LINE_LENGTH = 64;
            while (offset < key.Length)
            {
                var lineEnd = Math.Min(offset + LINE_LENGTH, key.Length);
                result += key.Substring(offset, lineEnd - offset) + Environment.NewLine;
                offset = lineEnd;
            }

            return result.Remove(result.Length - 1, 1);
        }

        /// <summary>
        /// Converts an UAValue resource URI to its absolute file path.
        /// <example>
        /// For example:
        /// <code>
        /// string filePath = ResourceUriValueToAbsoluteFilePath(new ResourceUri("file:///C:/path/to/resource"));
        /// </code>
        /// results in <c>filePath</c>'s having the absolute file path "/C:/path/to/resource".
        /// </example>
        /// </summary>
        /// <param name="value">An instance of UAValue representing the resource URI.</param>
        /// <returns>
        /// A string containing the absolute file path derived from the provided resource URI.
        /// </returns>
        public static string ResourceUriValueToAbsoluteFilePath(UAValue value)
        {
            var resourceUri = new ResourceUri(value);
            return resourceUri.Uri;
        }

        /// <summary>
        /// Exports the private key of an RSA object to a specified output path.
        /// </summary>
        /// <param name="rsa">The RSA object containing the private key.</param>
        /// <param name="outputPath">The file path where the exported private key will be saved.</param>
        /// <remarks>
        /// The private key is formatted with specific headers and footers before writing it to the file.
        /// </remarks>
        public static void ExportPrivateKey(RSA rsa, string outputPath)
        {
            var privateKeyBytes = rsa.ExportRSAPrivateKey();

            const string header = "-----BEGIN RSA PRIVATE KEY-----";
            const string footer = "-----END RSA PRIVATE KEY-----";

            var builder = new StringBuilder();
            builder.AppendLine(header);

            var privateKeyString = Convert.ToBase64String(privateKeyBytes);
            string key = FileSignAndVerifyUtilities.GetFormattedKey(privateKeyString);
            builder.AppendLine(key);
            builder.Append(footer);

            var filePath = outputPath;
            File.WriteAllText(filePath, builder.ToString());
        }

        /// <summary>
        /// Exports the public key from an RSA object to a specified file path.
        /// </summary>
        /// <param name="rsa">The RSA object containing the public key.</param>
        /// <param name="outputPath">The output file path for the public key.</param>
        /// <remarks>
        /// The public key is formatted with a header (BEGIN PUBLIC KEY), followed by its Base64 encoded representation,
        /// and then terminated with an END PUBLIC KEY marker.
        /// </remarks>
        public static void ExportPublicKey(RSA rsa, string outputPath)
        {
            const string header = "-----BEGIN PUBLIC KEY-----";
            const string footer = "-----END PUBLIC KEY-----";

            var builder = new StringBuilder();
            builder.AppendLine(header);

            var publicKeyBytes = rsa.ExportSubjectPublicKeyInfo();
            var publicKeyString = Convert.ToBase64String(publicKeyBytes);
            builder.AppendLine(FileSignAndVerifyUtilities.GetFormattedKey(publicKeyString));
            builder.Append(footer);

            var filePath = outputPath;
            File.WriteAllText(filePath, builder.ToString());
        }

        /// <summary>
        /// This method inserts newlines every 'lineLength' characters into the given text.
        /// Example usage:
        /// <code>
        /// string result = SpliceText("This is a test", 10);
        /// </code>
        /// Results in <c>result</c> containing "This\nis\ntest".
        /// </summary>
        /// <param name="text">The original text to be modified.</param>
        /// <param name="lineLength">The length at which to insert newlines.</param>
        /// <returns>A string with lines separated by newlines of specified length.</returns>
        /// <remarks>
        /// The function uses regular expressions to find substrings that are exactly 'lineLength' long and replaces them with the substring followed by a newline character.
        /// </remarks>
        public static string SpliceText(string text, int lineLength)
        {
            return Regex.Replace(text, "(.{" + lineLength + "})", "$1" + Environment.NewLine);
        }
    }
}

public class FileSignVerify : BaseNetLogic
{
    public override void Start()
    {
    }

    public override void Stop()
    {
    }

    /// <summary>
    /// Signs a specified file using a private key.
    /// If no private key is available or the file cannot be found, an error message is logged.
    /// The function computes the SHA-256 hash of the file content, signs it with the provided private key,
    /// and writes the signed data as a Base64-encoded string to a new file named with the original file's extension plus '.sign'.
    /// </summary>
    /// <param name="filePath">The path to the file to be signed.</param>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// SignFile(@"C:\path\to\file.txt");
    /// </code>
    /// </remarks>
    /// <returns>A Base64 encoded string representing the signed file contents.</returns>
    [ExportMethod]
    public void SignFile(string filePath)
    {
        LoadPrivateKey();
        if (privateKey == null)
        {
            Log.Error("FileSignVerify", "Missing private key. Unable to sign file.");
            return;
        }

        var fileAbsolutePath = FileSignAndVerifyUtilities.ResourceUriValueToAbsoluteFilePath(filePath);
        if (!File.Exists(fileAbsolutePath))
            Log.Error("FileSignVerify", "Unable to find file to sign");

        HashAlgorithm hasher = SHA256.Create();
        byte[] hash = hasher.ComputeHash(File.ReadAllBytes(fileAbsolutePath));
        byte[] signature = privateKey.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        var base64String = Convert.ToBase64String(signature);
        var signatureFilePath = fileAbsolutePath + ".sign";
        File.WriteAllText(signatureFilePath, FileSignAndVerifyUtilities.SpliceText(base64String, 64));
    }

    /// <summary>
    /// Verifies the signature of a file using its public key.
    /// <example>
    /// For example:
    /// <code>
    /// bool verificationResult = VerifyFileSignature(@"C:\path\to\file.txt", @"C:\path\to\sig_file.asc", out verificationResult);
    /// </code>
    /// results in <c>verificationResult</c> indicating whether the signature was verified successfully or not.
    /// </example>
    /// </summary>
    /// <param name="filePath">The path to the file to be verified.</param>
    /// <param name="signatureFilePath">The path to the signature file.</param>
    /// <param name="verifyResult">
    /// A boolean value indicating the result of the verification process.
    /// </param>
    [ExportMethod]
    public void VerifyFileSignature(string filePath, string signatureFilePath, out bool verifyResult)
    {
        LoadPublicKey();
        if (publicKey == null)
        {
            verifyResult = false;
            return;
        }

        var fileAbsolutePath = FileSignAndVerifyUtilities.ResourceUriValueToAbsoluteFilePath(filePath);
        var signatureFileAbsolutePath = FileSignAndVerifyUtilities.ResourceUriValueToAbsoluteFilePath(signatureFilePath);
        if (!File.Exists(fileAbsolutePath))
        {
            Log.Error("FileSignVerify", "Unable to locate file to verify.");
            verifyResult = false;
            return;
        }

        if (!File.Exists(signatureFileAbsolutePath))
        {
            Log.Error("FileSignVerify", "Unable to locate signature file.");
            verifyResult = false;
            return;
        }

        var signature = File.ReadAllText(signatureFileAbsolutePath);
        var result = publicKey.VerifyData(File.ReadAllBytes(fileAbsolutePath),
                                          Convert.FromBase64String(signature),
                                          HashAlgorithmName.SHA256,
                                          RSASignaturePadding.Pkcs1);

        verifyResult = result;
    }

    /// <summary>
    /// Generates a public and private key pair using RSA with a 2048-bit key size.
    /// The private key is exported to the specified path for signing purposes.
    /// The public key is also exported to the same path for verification.
    /// </summary>
    /// <remarks>
    /// The function creates an RSA object with a 2048-bit key length.
    /// It then exports both the private and public keys to the provided paths.
    /// </remarks>
    [ExportMethod]
    public void GeneratePublicAndPrivateKey()
    {
        RSA rsa = RSA.Create(2048);
        FileSignAndVerifyUtilities.ExportPrivateKey(rsa, GetPrivateKeyPath());
        FileSignAndVerifyUtilities.ExportPublicKey(rsa, GetPublicKeyPath());
    }

    /// <summary>
    /// Loads the private key from the specified path.
    /// If the file does not exist, it returns without loading the key.
    /// </summary>
    /// <remarks>
    /// The private key is loaded using RSA.Create() and imported into an instance of RSA with data read from the provided path.
    /// </remarks>
    private void LoadPrivateKey()
    {
        var privateKeyPath = GetPrivateKeyPath();
        if (!File.Exists(privateKeyPath))
            return;

        privateKey = RSA.Create();
        string privateKeyString = File.ReadAllText(privateKeyPath);
        privateKey.ImportFromPem(privateKeyString.ToCharArray());
    }

    /// <summary>
    /// Loads the public key from the specified path.
    /// If the file does not exist, it logs an error and returns without verification.
    /// </summary>
    /// <remarks>
    /// The public key is loaded using RSA.Create() and imported into an instance of RSA with data read from the provided path.
    /// </remarks>
    private void LoadPublicKey()
    {
        var publicKeyPath = GetPublicKeyPath();
        if (!File.Exists(publicKeyPath))
        {
            Log.Error("FileSignVerify", "Missing public key. Unable to verify file.");
            return;
        }

        publicKey = RSA.Create();
        string publicKeyString = File.ReadAllText(publicKeyPath);
        publicKey.ImportFromPem(publicKeyString.ToCharArray());
    }

    /// <summary>
    /// This method retrieves the path for the private key based on its resource URI.
    /// <example>
    /// For example:
    /// <code>
    /// string privateKeyPath = GetPrivateKeyPath();
    /// </code>
    /// results in <c>privateKeyPath</c>'s having the absolute file path of the private key.
    /// </example>
    /// </summary>
    /// <returns>
    /// A string representing the absolute file path of the private key.
    /// </returns>
    private string GetPrivateKeyPath()
    {
        return FileSignAndVerifyUtilities.ResourceUriValueToAbsoluteFilePath(LogicObject.GetVariable("PrivateKey").Value);
    }

    /// <summary>
    /// Retrieves the public key path by converting its resource URI to an absolute file path.
    /// </summary>
    /// <returns>Absolute file path for the public key.</returns>
    private string GetPublicKeyPath()
    {
        return FileSignAndVerifyUtilities.ResourceUriValueToAbsoluteFilePath(LogicObject.GetVariable("PublicKey").Value);
    }

    private RSA privateKey;
    private RSA publicKey;
}
