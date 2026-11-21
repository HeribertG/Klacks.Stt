// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// JSON body of POST /v1/audio/speech: Input is the text to speak, Voice a voice id from supertonic:F1 to supertonic:M5,
/// Language an ISO 639-1 code and Speed an optional factor from 0.5 to 2.0 (default 1.0).
/// </summary>
namespace Klacks.Stt.Application;

public record SpeechRequest
{
    public string? Input { get; init; }

    public string? Voice { get; init; }

    public string? Language { get; init; }

    public double? Speed { get; init; }
}
