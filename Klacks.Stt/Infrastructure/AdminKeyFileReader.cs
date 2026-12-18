// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Resolves Stt:ApiKeyFile into Stt:ApiKey once, when the options are built at start. Fail closed: a configured file that is
/// missing, unreadable, too large, empty, malformed or accessible to other users stops the service with an
/// <see cref="AdminKeyFileException"/>, and so does setting Stt:ApiKey as well. The permissions are checked on the same open
/// handle that is read. The key is never logged and never part of a message.
/// </summary>
/// <param name="options">The bound options; ApiKey receives the key from the file</param>
/// <param name="path">Path of the admin key file</param>
namespace Klacks.Stt.Infrastructure;

using System.Text;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;

public static class AdminKeyFileReader
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static void Apply(SttOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKeyFile))
        {
            return;
        }

        if (options.HasApiKey)
        {
            throw new AdminKeyFileException(SttConstants.AdminKeyBothSetProblem);
        }

        options.ApiKey = Read(options.ApiKeyFile);
    }

    public static string Read(string path)
    {
        string content;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            EnsurePrivate(stream, path);
            if (stream.Length > SttConstants.AdminKeyFileMaxBytes)
            {
                throw new AdminKeyFileException(string.Format(SttConstants.AdminKeyFileTooLargeProblem, path, SttConstants.AdminKeyFileMaxBytes));
            }

            using var reader = new StreamReader(stream, StrictUtf8, detectEncodingFromByteOrderMarks: true);
            var buffer = new char[SttConstants.AdminKeyFileMaxBytes + 1];
            var length = reader.ReadBlock(buffer, 0, buffer.Length);
            if (length > SttConstants.AdminKeyFileMaxBytes)
            {
                throw new AdminKeyFileException(string.Format(SttConstants.AdminKeyFileTooLargeProblem, path, SttConstants.AdminKeyFileMaxBytes));
            }

            content = new string(buffer, 0, length);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new AdminKeyFileException(string.Format(SttConstants.AdminKeyFileMissingProblem, path));
        }
        catch (Exception exception) when (exception is not AdminKeyFileException)
        {
            throw new AdminKeyFileException(string.Format(SttConstants.AdminKeyFileUnreadableProblem, path, exception.GetType().Name));
        }

        return AdminKeyFileContent.ToKey(content);
    }

    private static void EnsurePrivate(FileStream stream, string path)
    {
        var isPrivate = OperatingSystem.IsWindows()
            ? AdminKeyFilePermissions.IsPrivate(stream.GetAccessControl())
            : AdminKeyFilePermissions.IsPrivate(File.GetUnixFileMode(stream.SafeFileHandle));
        if (!isPrivate)
        {
            throw new AdminKeyFileException(string.Format(SttConstants.AdminKeyFileTooOpenProblem, path));
        }
    }
}
