// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Outcome of reading the client key file: the SHA-256 hashes of the client keys, or no hash and the problem when the file is invalid.
/// </summary>
/// <param name="IsValid">True when every line of the file was understood</param>
/// <param name="Hashes">The SHA-256 hashes of the client keys; empty when the file is invalid</param>
/// <param name="Problem">The problem of an invalid file (names the line number only); null when valid</param>
namespace Klacks.Stt.Application;

public sealed record ClientKeyFileResult(bool IsValid, IReadOnlyList<byte[]> Hashes, string? Problem)
{
    public static ClientKeyFileResult Valid(IReadOnlyList<byte[]> hashes) => new(true, hashes, null);

    public static ClientKeyFileResult Invalid(string problem) => new(false, [], problem);
}
