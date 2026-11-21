// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Orchestrates one speech request: validates input, voice, language and speed, checks the model, splits the text into
/// chunks, synthesizes them in order and returns one WAV with a short silence between the chunks.
/// </summary>
/// <param name="engine">Synthesizer that turns one chunk of text into mono samples</param>
/// <param name="modelStore">Tells whether the Supertonic model files are installed</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public class SpeechService(ISpeechEngine engine, ISpeechModelStore modelStore)
{
    public async Task<SpeechOutcome> SynthesizeAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        var speed = request.Speed ?? TtsConstants.DefaultSpeed;
        if (string.IsNullOrWhiteSpace(request.Input)
            || string.IsNullOrWhiteSpace(request.Language)
            || speed is not (>= TtsConstants.MinSpeed and <= TtsConstants.MaxSpeed))
        {
            return Failure(SpeechStatus.InvalidRequest);
        }

        if (request.Input.Length > TtsConstants.MaxInputChars)
        {
            return Failure(SpeechStatus.TextTooLong);
        }

        if (!SupertonicVoices.TryGetSpeakerId(request.Voice, out var speakerId))
        {
            return Failure(SpeechStatus.UnknownVoice);
        }

        if (!SupertonicLanguages.TryNormalize(request.Language, out var language))
        {
            return Failure(SpeechStatus.UnsupportedLanguage);
        }

        var chunks = SentenceSplitter.Split(request.Input);
        if (chunks.Count == 0)
        {
            return Failure(SpeechStatus.InvalidRequest);
        }

        if (!modelStore.IsInstalled)
        {
            return Failure(SpeechStatus.ModelNotInstalled);
        }

        var wav = await SynthesizeChunksAsync(chunks, speakerId, (float)speed, language, cancellationToken);
        return new SpeechOutcome(SpeechStatus.Ok, wav);
    }

    private static SpeechOutcome Failure(SpeechStatus status) => new(status, []);

    private async Task<byte[]> SynthesizeChunksAsync(
        IReadOnlyList<string> chunks,
        int speakerId,
        float speed,
        string language,
        CancellationToken cancellationToken)
    {
        var parts = new List<float[]>(chunks.Count);
        var sampleRate = 0;
        foreach (var chunk in chunks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var audio = await engine.SynthesizeAsync(chunk, speakerId, speed, language, cancellationToken);
            sampleRate = audio.SampleRate;
            parts.Add(audio.Samples);
        }

        return WavEncoder.Encode(Join(parts, sampleRate), sampleRate);
    }

    private static float[] Join(IReadOnlyList<float[]> parts, int sampleRate)
    {
        var silenceLength = sampleRate * TtsConstants.ChunkSilenceMilliseconds / TtsConstants.MillisecondsPerSecond;
        var samples = new float[parts.Sum(part => part.Length) + silenceLength * (parts.Count - 1)];
        var offset = 0;
        for (var i = 0; i < parts.Count; i++)
        {
            if (i > 0)
            {
                offset += silenceLength;
            }

            parts[i].CopyTo(samples, offset);
            offset += parts[i].Length;
        }

        return samples;
    }
}
