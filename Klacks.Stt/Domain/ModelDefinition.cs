// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Pinned description of one downloadable model archive.
/// </summary>
/// <param name="ArchiveUrl">Download location of the .tar.bz2 archive</param>
/// <param name="ArchiveSha256">Expected SHA-256 of the archive</param>
/// <param name="ArchiveBytes">Maximum accepted archive size in bytes</param>
/// <param name="RootFolder">Folder inside the archive and inside the model directory that holds the model files</param>
/// <param name="RequiredFiles">Files that must exist in the root folder for the model to count as installed</param>
/// <param name="WorkFolder">Folder inside the model directory used for download and extraction; unique per model</param>
/// <param name="CurrentFile">File only the pinned archive has; a model without it stays usable and is replaced by the next installation. Null when no older copy exists</param>
namespace Klacks.Stt.Domain;

public record ModelDefinition(
    string ArchiveUrl,
    string ArchiveSha256,
    long ArchiveBytes,
    string RootFolder,
    IReadOnlyList<string> RequiredFiles,
    string WorkFolder,
    string? CurrentFile = null);
