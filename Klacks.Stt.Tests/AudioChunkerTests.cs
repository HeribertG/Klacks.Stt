// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class AudioChunkerTests
{
    private const int Rate = 16000;

    [Test]
    public void Split_ShortAudio_ReturnsSingleChunk() =>
        AudioChunker.Split(new float[Rate * 10]).Count.ShouldBe(1);

    [Test]
    public void Split_60Seconds_ReturnsChunksNotLongerThan25Seconds()
    {
        var chunks = AudioChunker.Split(Loud(60));
        chunks.Count.ShouldBeGreaterThanOrEqualTo(3);
        chunks.ShouldAllBe(c => c.Length <= Rate * 25);
        chunks.Sum(c => c.Length).ShouldBe(Rate * 60);
    }

    [Test]
    public void Split_CutsAtQuietestWindowBetween20And25Seconds()
    {
        var audio = Loud(40);
        Array.Clear(audio, Rate * 22, Rate / 5);
        var first = AudioChunker.Split(audio)[0];
        first.Length.ShouldBeInRange(Rate * 22, Rate * 22 + Rate / 5);
    }

    private static float[] Loud(int seconds) => Enumerable.Repeat(0.5f, Rate * seconds).ToArray();
}
