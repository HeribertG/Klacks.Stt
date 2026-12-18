// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Stt.Tests;

/// <summary>
/// The shared speech service must never store a recording or a text between requests: file writes are allowed only in the model
/// store (model archives and their extraction). The admin key file reader only opens its file read-only.
/// </summary>
[TestFixture]
public class NoRecordingWriteGuardTests
{
    private static readonly Regex WriteSite = new(
        @"File\.(Write|Create|Open|Move|Copy|Append)|new\s+FileStream|Directory\.Create|GetTempFileName|GetTempPath|StreamWriter\(",
        RegexOptions.CultureInvariant);

    private static readonly string[] Allowed = ["Infrastructure/ModelStore.cs", "Infrastructure/AdminKeyFileReader.cs"];

    [Test]
    public void Only_the_model_store_writes_files()
    {
        var root = SourceRoot();
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(relative => !Allowed.Contains(relative) && WriteSite.IsMatch(File.ReadAllText(Path.Combine(root, relative))))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static string SourceRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Klacks.Stt", "Presentation")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Klacks.Stt not found."), "Klacks.Stt");
    }
}
