// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

public static class TestAudio
{
    public static byte[] Pcm16Wav(short[] samples, int sampleRate, int channels)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        var dataBytes = samples.Length * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + dataBytes); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)channels);
        w.Write(sampleRate); w.Write(sampleRate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(dataBytes);
        foreach (var s in samples) w.Write(s);
        return ms.ToArray();
    }

    public static byte[] Float32Wav(float[] samples, int sampleRate, int channels)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        var dataBytes = samples.Length * 4;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + dataBytes); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)3); w.Write((short)channels);
        w.Write(sampleRate); w.Write(sampleRate * channels * 4); w.Write((short)(channels * 4)); w.Write((short)32);
        w.Write("data"u8.ToArray()); w.Write(dataBytes);
        foreach (var s in samples) w.Write(s);
        return ms.ToArray();
    }

    public static byte[] WithDeclaredDataSize(byte[] wav, uint declaredSize)
    {
        var copy = (byte[])wav.Clone();
        BitConverter.GetBytes(declaredSize).CopyTo(copy, 40);
        return copy;
    }

    public static short[] Sine(int sampleRate, double seconds, double frequency = 440, short amplitude = 8000)
    {
        var n = (int)(sampleRate * seconds);
        return Enumerable.Range(0, n).Select(i => (short)(amplitude * Math.Sin(2 * Math.PI * frequency * i / sampleRate))).ToArray();
    }
}
