// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class WavDecoderTests
{
    [Test]
    public void Decode_Mono16k_ReturnsSameLengthNormalized()
    {
        var wav = TestAudio.Pcm16Wav([0, 16384, -32768], 16000, 1);
        var samples = WavDecoder.Decode(wav);
        samples.Length.ShouldBe(3);
        samples[1].ShouldBe(0.5f, 0.001f);
        samples[2].ShouldBe(-1f, 0.001f);
    }

    [Test]
    public void Decode_Stereo_AveragesChannels()
    {
        var wav = TestAudio.Pcm16Wav([16384, 0, 16384, 0], 16000, 2);
        WavDecoder.Decode(wav).ShouldBe([0.25f, 0.25f], 0.001f);
    }

    [Test]
    public void Decode_48k_ResamplesTo16k()
    {
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(48000, 1.0), 48000, 1);
        WavDecoder.Decode(wav).Length.ShouldBeInRange(15990, 16010);
    }

    [Test]
    public void Decode_NotRiff_Throws() =>
        Should.Throw<InvalidDataException>(() => WavDecoder.Decode("hello world, not a wav"u8.ToArray()));

    [Test]
    public void Decode_ListChunkBeforeData_IsSkipped()
    {
        var plain = TestAudio.Pcm16Wav([100, 200], 16000, 1);
        var list = "LIST"u8.ToArray().Concat(BitConverter.GetBytes(4)).Concat("INFO"u8.ToArray()).ToArray();
        var wav = plain[..36].Concat(list).Concat(plain[36..]).ToArray();
        WavDecoder.Decode(wav).Length.ShouldBe(2);
    }
}
