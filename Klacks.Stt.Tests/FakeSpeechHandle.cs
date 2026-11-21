// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

public sealed class FakeSpeechHandle(Func<string, SpeechAudio>? generate = null) : ISpeechHandle
{
    public bool Disposed { get; private set; }

    public int GenerateCount { get; private set; }

    public SpeechAudio Generate(string text, int speakerId, float speed, string language)
    {
        GenerateCount++;
        return generate?.Invoke(text) ?? new SpeechAudio(new float[100], 44100);
    }

    public void Dispose() => Disposed = true;
}
