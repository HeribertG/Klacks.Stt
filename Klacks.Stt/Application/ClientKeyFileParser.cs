// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Reads the client key file of a shared speech service: one client per line, "name sha256-hex-of-its-key"; blank lines and lines
/// starting with '#' are skipped. Any bad line, a name given twice or a hash given twice makes the whole file invalid (fail closed). A problem names
/// the line number only, never the line itself.
/// </summary>
namespace Klacks.Stt.Application;

using System.Buffers;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

public static partial class ClientKeyFileParser
{
    private const char CommentStart = '#';
    private const int FieldsPerLine = 2;
    private const string ClientNamePattern = "^[a-z][a-z0-9]{1,31}$";

    /// <summary>
    /// Parses the whole client key file.
    /// </summary>
    /// <param name="text">The whole content of the file</param>
    public static ClientKeyFileResult Parse(string text)
    {
        var hashes = new List<byte[]>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var uniqueHashes = new HashSet<string>(StringComparer.Ordinal);
        var lines = text.ReplaceLineEndings().Split(Environment.NewLine);
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0 || line[0] == CommentStart)
            {
                continue;
            }

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != FieldsPerLine || !NamePattern().IsMatch(parts[0]) || !names.Add(parts[0]) || !TryHash(parts[1], out var hash)
                || !uniqueHashes.Add(Convert.ToHexString(hash)))
            {
                return ClientKeyFileResult.Invalid(string.Format(SttConstants.ClientKeyLineProblem, index + 1));
            }

            hashes.Add(hash);
        }

        return ClientKeyFileResult.Valid(hashes);
    }

    private static bool TryHash(string hex, out byte[] hash)
    {
        hash = new byte[SHA256.HashSizeInBytes];
        return Convert.FromHexString(hex, hash, out var consumed, out var written) == OperationStatus.Done
            && consumed == hex.Length && written == SHA256.HashSizeInBytes;
    }

    [GeneratedRegex(ClientNamePattern, RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
