// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Mono speech samples produced by the synthesizer.
/// </summary>
/// <param name="Samples">Samples in the range -1 to 1</param>
/// <param name="SampleRate">Sample rate in Hz as reported by the engine</param>
namespace Klacks.Stt.Domain;

public record SpeechAudio(float[] Samples, int SampleRate);
