// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Raised at start when Stt:ApiKeyFile is configured but cannot supply a usable admin key; the message names the problem and at
/// most the path, never the key.
/// </summary>
/// <param name="message">Problem description without any key material</param>
namespace Klacks.Stt.Domain;

public sealed class AdminKeyFileException(string message) : Exception(message);
