// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Owns one sherpa-onnx offline text-to-speech engine configured for the Supertonic 3 model.
/// </summary>
/// <param name="modelPath">Folder with the Supertonic model files</param>
/// <param name="numThreads">ONNX intra-op thread count</param>
namespace Klacks.Stt.Infrastructure;

using System.Collections;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using SherpaOnnx;

public sealed class SherpaTtsHandle : ISpeechHandle
{
    private readonly OfflineTts _tts;

    public SherpaTtsHandle(string modelPath, int numThreads)
    {
        EnsureFilesExist(modelPath);
        var config = new OfflineTtsConfig();
        config.Model.Supertonic.DurationPredictor = Path.Combine(modelPath, TtsConstants.DurationPredictorFile);
        config.Model.Supertonic.TextEncoder = Path.Combine(modelPath, TtsConstants.TextEncoderFile);
        config.Model.Supertonic.VectorEstimator = Path.Combine(modelPath, TtsConstants.VectorEstimatorFile);
        config.Model.Supertonic.Vocoder = Path.Combine(modelPath, TtsConstants.VocoderFile);
        config.Model.Supertonic.TtsJson = Path.Combine(modelPath, TtsConstants.TtsJsonFile);
        config.Model.Supertonic.UnicodeIndexer = Path.Combine(modelPath, TtsConstants.UnicodeIndexerFile);
        config.Model.Supertonic.VoiceStyle = Path.Combine(modelPath, TtsConstants.VoiceStyleFile);
        config.Model.NumThreads = numThreads;
        _tts = new OfflineTts(config);
    }

    public SpeechAudio Generate(string text, int speakerId, float speed, string language)
    {
        var generation = new OfflineTtsGenerationConfig
        {
            Speed = speed,
            Sid = speakerId,
            NumSteps = TtsConstants.NumSteps,
            Extra = new Hashtable { [TtsConstants.LanguageExtraKey] = language },
        };

        try
        {
            return GenerateAudio(text, generation);
        }
        catch (NullReferenceException exception)
        {
            throw new InvalidOperationException(TtsConstants.SynthesisFailedMessage, exception);
        }
    }

    private SpeechAudio GenerateAudio(string text, OfflineTtsGenerationConfig generation)
    {
        var audio = _tts.GenerateWithConfig(text, generation, null!);
        try
        {
            var samples = audio.Samples;
            if (samples.Length == 0)
            {
                throw new InvalidOperationException(TtsConstants.SynthesisFailedMessage);
            }

            return new SpeechAudio((float[])samples.Clone(), audio.SampleRate);
        }
        finally
        {
            audio.Dispose();
        }
    }

    public void Dispose() => _tts.Dispose();

    private static void EnsureFilesExist(string modelPath)
    {
        foreach (var file in ModelDefinitions.Supertonic.RequiredFiles)
        {
            var path = Path.Combine(modelPath, file);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(TtsConstants.ModelLoadFailedMessage, path);
            }
        }
    }
}
