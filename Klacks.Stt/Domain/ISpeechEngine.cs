// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Domain;

public interface ISpeechEngine
{
    Task<SpeechAudio> SynthesizeAsync(string text, int speakerId, float speed, string language, CancellationToken cancellationToken);
}
