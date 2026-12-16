// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Orchestrates one transcription: language gate, model check, WAV decoding, chunking and joining the engine results.
/// The request may name the model: Ribbon answers only to its own id, every other name (or none) means Parakeet, because callers
/// written for other OpenAI-compatible services send names this service does not know. Chunks shorter than the minimum transcribable duration are skipped.
/// </summary>
/// <param name="engine">Recognizer that turns 16 kHz mono samples into text</param>
/// <param name="modelStore">Tells where the Parakeet files are and whether they are installed</param>
/// <param name="ribbonStore">The same for the Ribbon files</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public class TranscriptionService(IRecognizerEngine engine, IModelStore modelStore, IRibbonModelStore ribbonStore)
{
    private const int MinTranscribableSamples = (int)(SttConstants.MinTranscribableSeconds * SttConstants.SampleRate);

    public async Task<TranscriptionOutcome> TranscribeAsync(byte[] wav, string? language, string? model, CancellationToken cancellationToken)
    {
        if (!ParakeetLanguages.IsSupported(language))
        {
            return new TranscriptionOutcome(TranscriptionStatus.UnsupportedLanguage, string.Empty);
        }

        var store = string.Equals(model, RibbonConstants.ModelId, StringComparison.Ordinal) ? ribbonStore : modelStore;
        if (!store.IsInstalled)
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

            var text = await engine.TranscribeAsync(chunk, store.ModelPath, cancellationToken);
            if (text.Length > 0)
            {
                parts.Add(text);
            }
        }

        return new TranscriptionOutcome(TranscriptionStatus.Ok, string.Join(SttConstants.ChunkJoinSeparator, parts));
    }
}
