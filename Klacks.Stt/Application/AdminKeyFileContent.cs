// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Turns the content of the admin key file (Stt:ApiKeyFile) into the admin key: removes exactly one trailing line break
/// ("\n" or "\r\n") and refuses empty content, further line breaks, control characters and surrounding spaces. Error messages
/// never contain the content.
/// </summary>
/// <param name="content">The decoded text of the admin key file</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public static class AdminKeyFileContent
{
    private const string WindowsLineBreak = "\r\n";
    private const string UnixLineBreak = "\n";

    public static string ToKey(string content)
    {
        var key = WithoutOneTrailingLineBreak(content);
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new AdminKeyFileException(SttConstants.AdminKeyFileEmptyProblem);
        }

        if (key.Any(char.IsControl) || char.IsWhiteSpace(key[0]) || char.IsWhiteSpace(key[^1]))
        {
            throw new AdminKeyFileException(SttConstants.AdminKeyFileMalformedProblem);
        }

        return key;
    }

    private static string WithoutOneTrailingLineBreak(string content)
    {
        if (content.EndsWith(WindowsLineBreak, StringComparison.Ordinal))
        {
            return content[..^WindowsLineBreak.Length];
        }

        return content.EndsWith(UnixLineBreak, StringComparison.Ordinal) ? content[..^UnixLineBreak.Length] : content;
    }
}
