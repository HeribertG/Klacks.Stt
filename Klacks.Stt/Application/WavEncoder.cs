// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Encodes mono float samples as a RIFF/WAVE file with 16-bit PCM. Samples outside -1 to 1 are clamped.
/// </summary>
namespace Klacks.Stt.Application;

using System.Buffers.Binary;
using System.Text;

public static class WavEncoder
{
    private const string RiffId = "RIFF";
    private const string WaveId = "WAVE";
    private const string FormatChunkId = "fmt ";
    private const string DataChunkId = "data";
    private const int HeaderSize = 44;
    private const int RiffSizeBase = 36;
    private const int FormatChunkSize = 16;
    private const short FormatTagPcm = 1;
    private const short ChannelCount = 1;
    private const short BitsPerSample = 16;
    private const int BytesPerSample = 2;
    private const float Pcm16Scale = 32767f;
    private const int RiffSizeOffset = 4;
    private const int WaveIdOffset = 8;
    private const int FormatIdOffset = 12;
    private const int FormatSizeOffset = 16;
    private const int FormatTagOffset = 20;
    private const int ChannelsOffset = 22;
    private const int SampleRateOffset = 24;
    private const int ByteRateOffset = 28;
    private const int BlockAlignOffset = 32;
    private const int BitsPerSampleOffset = 34;
    private const int DataIdOffset = 36;
    private const int DataSizeOffset = 40;

    public static byte[] Encode(float[] samples, int sampleRate)
    {
        var dataBytes = samples.Length * BytesPerSample;
        var wav = new byte[HeaderSize + dataBytes];
        WriteHeader(wav, sampleRate, dataBytes);
        for (var i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(HeaderSize + i * BytesPerSample), ToPcm16(samples[i]));
        }

        return wav;
    }

    private static short ToPcm16(float sample)
    {
        if (float.IsNaN(sample))
        {
            return 0;
        }

        var clamped = Math.Clamp(sample, -1f, 1f);
        return (short)Math.Round(clamped * Pcm16Scale);
    }

    private static void WriteHeader(byte[] wav, int sampleRate, int dataBytes)
    {
        Encoding.ASCII.GetBytes(RiffId, wav.AsSpan(0));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(RiffSizeOffset), RiffSizeBase + dataBytes);
        Encoding.ASCII.GetBytes(WaveId, wav.AsSpan(WaveIdOffset));
        Encoding.ASCII.GetBytes(FormatChunkId, wav.AsSpan(FormatIdOffset));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(FormatSizeOffset), FormatChunkSize);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(FormatTagOffset), FormatTagPcm);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(ChannelsOffset), ChannelCount);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(SampleRateOffset), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(ByteRateOffset), sampleRate * ChannelCount * BytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(BlockAlignOffset), ChannelCount * BytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(BitsPerSampleOffset), BitsPerSample);
        Encoding.ASCII.GetBytes(DataChunkId, wav.AsSpan(DataIdOffset));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(DataSizeOffset), dataBytes);
    }
}
