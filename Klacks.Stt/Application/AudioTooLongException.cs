// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Raised by the WAV decoder when the audio duration exceeds the configured maximum, before any sample buffer is allocated.
/// </summary>
namespace Klacks.Stt.Application;

public sealed class AudioTooLongException(string message) : Exception(message);
