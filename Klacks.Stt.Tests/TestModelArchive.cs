// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Formats.Tar;
using System.Security.Cryptography;
using ICSharpCode.SharpZipLib.BZip2;

namespace Klacks.Stt.Tests;

public static class TestModelArchive
{
    public static readonly string[] ModelFiles =
    [
        SttConstants.EncoderFile,
        SttConstants.DecoderFile,
        SttConstants.JoinerFile,
        SttConstants.TokensFile,
    ];

    public static byte[] Build(IEnumerable<string> entryNames)
    {
        using var tar = new MemoryStream();
        using (var writer = new TarWriter(tar, leaveOpen: true))
        {
            foreach (var name in entryNames)
            {
                var entry = new PaxTarEntry(TarEntryType.RegularFile, name)
                {
                    DataStream = new MemoryStream("data"u8.ToArray()),
                };
                writer.WriteEntry(entry);
            }
        }

        tar.Position = 0;
        using var compressed = new MemoryStream();
        BZip2.Compress(tar, compressed, isStreamOwner: false, level: 1);
        return compressed.ToArray();
    }

    public static byte[] BuildValid() =>
        Build(ModelFiles.Select(f => $"{SttConstants.ModelArchiveRootFolder}/{f}"));

    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
