// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Handle for one occupied transcription slot; disposing it more than once releases the slot only once.
/// </summary>
/// <param name="onRelease">Called exactly once on the first dispose</param>
namespace Klacks.Stt.Application;

public sealed class TranscriptionLease(Action onRelease) : IDisposable
{
    private int _released;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            onRelease();
        }
    }
}
