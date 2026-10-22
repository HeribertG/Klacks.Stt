// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Orchestrates one transcription: language gate, model check, WAV decoding, chunking and joining the engine results.
/// </summary>
/// <param name="engine">Recognizer that turns 16 kHz mono samples into text</param>
/// <param name="modelStore">Tells whether the model files are installed</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;
using Klacks.Stt.Infrastructure;

public class TranscriptionService(IRecognizerEngine engine, IModelStore modelStore)
{
    public TranscriptionOutcome Transcribe(byte[] wav, string? language)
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
        catch (InvalidDataException)
        {
            return new TranscriptionOutcome(TranscriptionStatus.InvalidAudio, string.Empty);
        }

        if (samples.Length == 0)
        {
            return new TranscriptionOutcome(TranscriptionStatus.Ok, string.Empty);
        }

        var parts = AudioChunker.Split(samples).Select(engine.Transcribe).Where(text => text.Length > 0);
        return new TranscriptionOutcome(TranscriptionStatus.Ok, string.Join(SttConstants.ChunkJoinSeparator, parts));
    }
}
