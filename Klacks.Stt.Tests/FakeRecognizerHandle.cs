// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

public sealed class FakeRecognizerHandle(Func<float[], string>? decode = null) : IRecognizerHandle
{
    public bool Disposed { get; private set; }

    public int DecodeCount { get; private set; }

    public string Decode(float[] samples)
    {
        DecodeCount++;
        return decode?.Invoke(samples) ?? "text";
    }

    public void Dispose() => Disposed = true;
}
