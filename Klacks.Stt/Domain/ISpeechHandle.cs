// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Domain;

public interface ISpeechHandle : IDisposable
{
    SpeechAudio Generate(string text, int speakerId, float speed, string language);
}
