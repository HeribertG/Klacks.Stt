// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Bounds the number of transcriptions that decode and recognise at the same time and the number of requests that wait
/// for a free slot; requests beyond both limits are rejected immediately.
/// </summary>
/// <param name="maxConcurrent">Number of transcriptions that may run at once</param>
/// <param name="maxQueued">Number of further requests that may wait for a slot</param>
namespace Klacks.Stt.Application;

public sealed class TranscriptionGate(int maxConcurrent, int maxQueued)
{
    private readonly SemaphoreSlim _slots = new(maxConcurrent, maxConcurrent);
    private readonly int _capacity = maxConcurrent + maxQueued;
    private int _admitted;

    public async Task<TranscriptionLease?> TryEnterAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _admitted) > _capacity)
        {
            Interlocked.Decrement(ref _admitted);
            return null;
        }

        try
        {
            await _slots.WaitAsync(cancellationToken);
        }
        catch
        {
            Interlocked.Decrement(ref _admitted);
            throw;
        }

        return new TranscriptionLease(() =>
        {
            _slots.Release();
            Interlocked.Decrement(ref _admitted);
        });
    }
}
