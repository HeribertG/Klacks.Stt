// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Bounds the number of speech syntheses that run at the same time and the number of requests that wait for a free
/// slot; independent from the transcription gate so long syntheses never block recognition.
/// </summary>
/// <param name="maxConcurrent">Number of syntheses that may run at once</param>
/// <param name="maxQueued">Number of further requests that may wait for a slot</param>
namespace Klacks.Stt.Application;

public sealed class SpeechGate(int maxConcurrent, int maxQueued)
{
    private readonly TranscriptionGate _gate = new(maxConcurrent, maxQueued);

    public Task<TranscriptionLease?> TryEnterAsync(CancellationToken cancellationToken) =>
        _gate.TryEnterAsync(cancellationToken);
}
