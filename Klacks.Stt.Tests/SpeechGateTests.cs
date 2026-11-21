// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class SpeechGateTests
{
    [Test]
    public async Task TryEnterAsync_BelowLimit_Enters()
    {
        var gate = new SpeechGate(2, 1);

        using var first = await gate.TryEnterAsync(CancellationToken.None);
        using var second = await gate.TryEnterAsync(CancellationToken.None);

        first.ShouldNotBeNull();
        second.ShouldNotBeNull();
    }

    [Test]
    public async Task TryEnterAsync_QueueFull_ReturnsNull()
    {
        var gate = new SpeechGate(1, 1);
        using var running = await gate.TryEnterAsync(CancellationToken.None);
        var queued = gate.TryEnterAsync(CancellationToken.None);

        var rejected = await gate.TryEnterAsync(CancellationToken.None);

        rejected.ShouldBeNull();
        queued.IsCompleted.ShouldBeFalse();
    }

    [Test]
    public async Task TryEnterAsync_IsIndependentFromTheTranscriptionGate()
    {
        var transcription = new TranscriptionGate(1, 0);
        var speech = new SpeechGate(1, 0);
        using var busyTranscription = await transcription.TryEnterAsync(CancellationToken.None);

        using var lease = await speech.TryEnterAsync(CancellationToken.None);

        lease.ShouldNotBeNull();
    }

    [Test]
    public async Task TryEnterAsync_AfterRelease_AdmitsAgain()
    {
        var gate = new SpeechGate(1, 0);
        var first = await gate.TryEnterAsync(CancellationToken.None);
        first!.Dispose();

        using var second = await gate.TryEnterAsync(CancellationToken.None);

        second.ShouldNotBeNull();
    }
}
