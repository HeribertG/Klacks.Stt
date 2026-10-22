// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class TranscriptionGateTests
{
    [Test]
    public async Task TryEnterAsync_BelowConcurrencyLimit_EntersImmediately()
    {
        var gate = new TranscriptionGate(2, 1);

        using var first = await gate.TryEnterAsync(CancellationToken.None);
        using var second = await gate.TryEnterAsync(CancellationToken.None);

        first.ShouldNotBeNull();
        second.ShouldNotBeNull();
    }

    [Test]
    public async Task TryEnterAsync_AtConcurrencyLimit_WaitsUntilALeaseIsReleased()
    {
        var gate = new TranscriptionGate(1, 1);
        var first = await gate.TryEnterAsync(CancellationToken.None);

        var queued = gate.TryEnterAsync(CancellationToken.None);

        queued.IsCompleted.ShouldBeFalse();
        first!.Dispose();
        using var lease = await queued.WaitAsync(TimeSpan.FromSeconds(5));
        lease.ShouldNotBeNull();
    }

    [Test]
    public async Task TryEnterAsync_QueueFull_ReturnsNull()
    {
        var gate = new TranscriptionGate(1, 1);
        using var running = await gate.TryEnterAsync(CancellationToken.None);
        var queued = gate.TryEnterAsync(CancellationToken.None);

        var rejected = await gate.TryEnterAsync(CancellationToken.None);

        rejected.ShouldBeNull();
        queued.IsCompleted.ShouldBeFalse();
    }

    [Test]
    public async Task TryEnterAsync_ZeroQueue_RejectsWhileRunning()
    {
        var gate = new TranscriptionGate(1, 0);
        using var running = await gate.TryEnterAsync(CancellationToken.None);

        var rejected = await gate.TryEnterAsync(CancellationToken.None);

        rejected.ShouldBeNull();
    }

    [Test]
    public async Task TryEnterAsync_CancelledWhileQueued_FreesTheQueuePlace()
    {
        var gate = new TranscriptionGate(1, 1);
        using var running = await gate.TryEnterAsync(CancellationToken.None);
        using var cts = new CancellationTokenSource();
        var queued = gate.TryEnterAsync(cts.Token);

        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => queued);
        var replacement = gate.TryEnterAsync(CancellationToken.None);
        replacement.IsCompleted.ShouldBeFalse();
        running!.Dispose();
        using var lease = await replacement.WaitAsync(TimeSpan.FromSeconds(5));
        lease.ShouldNotBeNull();
    }

    [Test]
    public async Task Lease_DisposedTwice_ReleasesOnlyOnce()
    {
        var gate = new TranscriptionGate(1, 0);
        var lease = await gate.TryEnterAsync(CancellationToken.None);
        lease!.Dispose();
        lease.Dispose();

        using var second = await gate.TryEnterAsync(CancellationToken.None);
        var third = await gate.TryEnterAsync(CancellationToken.None);

        second.ShouldNotBeNull();
        third.ShouldBeNull();
    }
}
