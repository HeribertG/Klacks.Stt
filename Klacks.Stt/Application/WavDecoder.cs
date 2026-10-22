// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Decodes RIFF/WAVE bytes (PCM 16-bit or IEEE float 32-bit, 1 to 8 channels, 8 to 48 kHz, at most the maximum audio
/// duration) into mono float samples at the recognizer sample rate.
/// </summary>
namespace Klacks.Stt.Application;

using System.Buffers.Binary;
using System.Text;

public static class WavDecoder
{
    private const string RiffId = "RIFF";
    private const string WaveId = "WAVE";
    private const string FormatChunkId = "fmt ";
    private const string DataChunkId = "data";
    private const int RiffHeaderSize = 12;
    private const int ChunkHeaderSize = 8;
    private const int FormatChunkMinSize = 16;
    private const int FormatTagPcm = 1;
    private const int FormatTagFloat = 3;
    private const int PcmBitsPerSample = 16;
    private const int FloatBitsPerSample = 32;
    private const float Pcm16Scale = 32768f;
    private const int FourCcLength = 4;
    private const int BitsPerByte = 8;
    private const int ChunkPaddingMask = 1;
    private const int RiffIdOffset = 0;
    private const int WaveIdOffset = 8;
    private const int ChannelsOffset = 2;
    private const int SampleRateOffset = 4;
    private const int BitsPerSampleOffset = 14;

    public static float[] Decode(byte[] wav)
    {
        var format = ReadChunks(wav, out var dataOffset, out var dataLength);
        EnsureWithinDurationLimit(dataLength, format);
        var interleaved = ReadSamples(wav, dataOffset, dataLength, format);
        var mono = ToMono(interleaved, format.Channels);
        return Resample(mono, format.SampleRate, SttConstants.SampleRate);
    }

    private static WavFormat ReadChunks(byte[] wav, out int dataOffset, out int dataLength)
    {
        if (wav.Length < RiffHeaderSize || ReadId(wav, RiffIdOffset) != RiffId || ReadId(wav, WaveIdOffset) != WaveId)
        {
            throw new InvalidDataException("Unsupported WAV format: missing RIFF/WAVE header");
        }

        WavFormat? format = null;
        var position = RiffHeaderSize;
        while (position + ChunkHeaderSize <= wav.Length)
        {
            var id = ReadId(wav, position);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(wav.AsSpan(position + FourCcLength));
            var bodyStart = position + ChunkHeaderSize;

            if (id == FormatChunkId)
            {
                format = ParseFormat(wav, bodyStart, size);
            }
            else if (id == DataChunkId)
            {
                if (format is null)
                {
                    throw new InvalidDataException("Unsupported WAV format: data chunk before fmt chunk");
                }

                dataOffset = bodyStart;
                dataLength = (int)Math.Min(size, (uint)(wav.Length - bodyStart));
                return format;
            }

            var next = (long)bodyStart + size + (size & ChunkPaddingMask);
            if (next > wav.Length)
            {
                break;
            }

            position = (int)next;
        }

        throw new InvalidDataException("Unsupported WAV format: no data chunk");
    }

    private static WavFormat ParseFormat(byte[] wav, int bodyStart, uint size)
    {
        if (size < FormatChunkMinSize || bodyStart + FormatChunkMinSize > wav.Length)
        {
            throw new InvalidDataException("Unsupported WAV format: fmt chunk too small");
        }

        var span = wav.AsSpan(bodyStart);
        var tag = BinaryPrimitives.ReadUInt16LittleEndian(span);
        var channels = BinaryPrimitives.ReadUInt16LittleEndian(span[ChannelsOffset..]);
        var sampleRate = BinaryPrimitives.ReadInt32LittleEndian(span[SampleRateOffset..]);
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(span[BitsPerSampleOffset..]);

        var supported = (tag == FormatTagPcm && bits == PcmBitsPerSample)
            || (tag == FormatTagFloat && bits == FloatBitsPerSample);
        var rangesValid = channels is >= 1 and <= SttConstants.MaxWavChannels
            && sampleRate is >= SttConstants.MinWavSampleRate and <= SttConstants.MaxWavSampleRate;
        if (!supported || !rangesValid)
        {
            throw new InvalidDataException($"Unsupported WAV format: tag {tag}, {bits} bit, {channels} channels, {sampleRate} Hz");
        }

        return new WavFormat(tag, channels, sampleRate, bits);
    }

    private static void EnsureWithinDurationLimit(int dataLength, WavFormat format)
    {
        var bytesPerFrame = (long)(format.BitsPerSample / BitsPerByte) * format.Channels;
        var seconds = (double)(dataLength / bytesPerFrame) / format.SampleRate;
        if (seconds > SttConstants.MaxAudioSeconds)
        {
            throw new AudioTooLongException($"Audio exceeds the maximum duration of {SttConstants.MaxAudioSeconds} seconds");
        }
    }

    private static float[] ReadSamples(byte[] wav, int offset, int length, WavFormat format)
    {
        var bytesPerSample = format.BitsPerSample / BitsPerByte;
        var count = length / bytesPerSample;
        var samples = new float[count];
        var span = wav.AsSpan(offset);
        for (var i = 0; i < count; i++)
        {
            samples[i] = format.Tag == FormatTagFloat
                ? BinaryPrimitives.ReadSingleLittleEndian(span[(i * bytesPerSample)..])
                : BinaryPrimitives.ReadInt16LittleEndian(span[(i * bytesPerSample)..]) / Pcm16Scale;
        }

        return samples;
    }

    private static float[] ToMono(float[] interleaved, int channels)
    {
        if (channels == 1)
        {
            return interleaved;
        }

        var frames = interleaved.Length / channels;
        var mono = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            var sum = 0f;
            for (var c = 0; c < channels; c++)
            {
                sum += interleaved[(i * channels) + c];
            }

            mono[i] = sum / channels;
        }

        return mono;
    }

    private static float[] Resample(float[] input, int fromRate, int toRate)
    {
        if (fromRate == toRate || input.Length == 0)
        {
            return input;
        }

        var length = checked((int)Math.Round(input.Length * (double)toRate / fromRate));
        var output = new float[length];
        for (var i = 0; i < length; i++)
        {
            var position = (double)i * fromRate / toRate;
            var lower = Math.Min((int)position, input.Length - 1);
            var upper = Math.Min(lower + 1, input.Length - 1);
            output[i] = (float)(input[lower] + ((input[upper] - input[lower]) * (position - lower)));
        }

        return output;
    }

    private static string ReadId(byte[] data, int offset) => Encoding.ASCII.GetString(data, offset, FourCcLength);

    private sealed record WavFormat(int Tag, int Channels, int SampleRate, int BitsPerSample);
}
