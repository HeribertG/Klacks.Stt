// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;

namespace Klacks.Stt.Tests;

[TestFixture]
public class WavEncoderTests
{
    private const int Rate = 44100;

    [Test]
    public void Encode_WritesMono16BitPcmHeader()
    {
        var wav = WavEncoder.Encode(new float[100], Rate);

        Encoding.ASCII.GetString(wav, 0, 4).ShouldBe("RIFF");
        Encoding.ASCII.GetString(wav, 8, 4).ShouldBe("WAVE");
        Encoding.ASCII.GetString(wav, 12, 4).ShouldBe("fmt ");
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(16)).ShouldBe(16);
        BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(20)).ShouldBe((short)1);
        BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22)).ShouldBe((short)1);
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)).ShouldBe(Rate);
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(28)).ShouldBe(Rate * 2);
        BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(32)).ShouldBe((short)2);
        BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(34)).ShouldBe((short)16);
        Encoding.ASCII.GetString(wav, 36, 4).ShouldBe("data");
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)).ShouldBe(200);
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)).ShouldBe(36 + 200);
        wav.Length.ShouldBe(44 + 200);
    }

    [Test]
    public void Encode_ScalesAndClampsSamples()
    {
        var wav = WavEncoder.Encode([0f, 0.5f, -0.5f, 1f, -1f, 2f, -2f], Rate);

        short At(int i) => BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(44 + i * 2));
        At(0).ShouldBe((short)0);
        At(1).ShouldBe((short)16384);
        At(2).ShouldBe((short)-16384);
        At(3).ShouldBe(short.MaxValue);
        At(4).ShouldBe((short)-32767);
        At(5).ShouldBe(short.MaxValue);
        At(6).ShouldBe((short)-32767);
    }

    [Test]
    public void Encode_RoundTripsThroughTheDecoder()
    {
        var samples = TestAudio.Sine(16000, 0.5).Select(s => s / 32768f).ToArray();

        var decoded = WavDecoder.Decode(WavEncoder.Encode(samples, 16000));

        decoded.Length.ShouldBe(samples.Length);
        decoded[100].ShouldBe(samples[100], 0.001f);
    }
}
