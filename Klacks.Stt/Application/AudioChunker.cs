// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Splits long audio into segments of at most 25 seconds. Each cut lies in the centre of the lowest-energy 100 ms
/// window between 20 and 25 seconds after the previous cut, so words are rarely severed.
/// </summary>
namespace Klacks.Stt.Application;

public static class AudioChunker
{
    private const int MaxChunkSamples = (int)(SttConstants.MaxChunkSeconds * SttConstants.SampleRate);
    private const int MinChunkSamples = (int)(SttConstants.MinChunkSeconds * SttConstants.SampleRate);
    private const int WindowSamples = (int)(SttConstants.EnergyWindowSeconds * SttConstants.SampleRate);

    public static IReadOnlyList<float[]> Split(float[] samples)
    {
        if (samples.Length <= MaxChunkSamples)
        {
            return [samples];
        }

        var energy = BuildCumulativeEnergy(samples);
        var chunks = new List<float[]>();
        var start = 0;
        while (samples.Length - start > MaxChunkSamples)
        {
            var cut = FindQuietCut(energy, start + MinChunkSamples, start + MaxChunkSamples);
            chunks.Add(samples[start..cut]);
            start = cut;
        }

        chunks.Add(samples[start..]);
        return chunks;
    }

    private static double[] BuildCumulativeEnergy(float[] samples)
    {
        var cumulative = new double[samples.Length + 1];
        for (var i = 0; i < samples.Length; i++)
        {
            cumulative[i + 1] = cumulative[i] + ((double)samples[i] * samples[i]);
        }

        return cumulative;
    }

    private static int FindQuietCut(double[] cumulative, int regionStart, int regionEnd)
    {
        var bestStart = regionStart;
        var bestEnergy = double.MaxValue;
        for (var windowStart = regionStart; windowStart + WindowSamples <= regionEnd; windowStart++)
        {
            var energy = cumulative[windowStart + WindowSamples] - cumulative[windowStart];
            if (energy < bestEnergy)
            {
                bestEnergy = energy;
                bestStart = windowStart;
            }
        }

        return bestStart + (WindowSamples / 2);
    }
}
