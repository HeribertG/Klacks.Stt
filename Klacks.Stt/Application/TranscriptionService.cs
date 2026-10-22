// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Orchestrates one transcription: language gate, model check, WAV decoding, chunking and joining the engine results.
/// Chunks shorter than the minimum transcribable duration are skipped.
/// </summary>
/// <param name="engine">Recognizer that turns 16 kHz mono samples into text</param>
/// <param name="modelStore">Tells whether the model files are installed</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public class TranscriptionService(IRecognizerEngine engine, IModelStore modelStore)
{
    private const int MinTranscribableSamples = (int)(SttConstants.MinTranscribableSeconds * SttConstants.SampleRate);

    public async Task<TranscriptionOutcome> TranscribeAsync(byte[] wav, string? language, CancellationToken cancellationToken)
    {
        if (!ParakeetLanguages.IsSupported(language))
        {
            return new TranscriptionOutcome(TranscriptionStatus.UnsupportedLanguage, string.Empty);
        }

        if (!modelStore.IsInstalled)
        {
            return new TranscriptionOutcome(TranscriptionStatus.ModelNotInstalled, string.Empty);
        }

        float[] samples;
        try
        {
            samples = WavDecoder.Decode(wav);
        }
        catch (AudioTooLongException)
        {
            return new TranscriptionOutcome(TranscriptionStatus.AudioTooLong, string.Empty);
        }
        catch (InvalidDataException)
        {
            return new TranscriptionOutcome(TranscriptionStatus.InvalidAudio, string.Empty);
        }

        var parts = new List<string>();
        foreach (var chunk in AudioChunker.Split(samples))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (chunk.Length < MinTranscribableSamples)
            {
                continue;
            }

            var text = await engine.TranscribeAsync(chunk, cancellationToken);
            if (text.Length > 0)
            {
                parts.Add(text);
            }
        }

        return new TranscriptionOutcome(TranscriptionStatus.Ok, string.Join(SttConstants.ChunkJoinSeparator, parts));
    }
}
