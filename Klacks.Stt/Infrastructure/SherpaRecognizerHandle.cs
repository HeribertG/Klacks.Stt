// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Owns one sherpa-onnx offline recognizer configured for the Parakeet TDT transducer model.
/// </summary>
/// <param name="modelPath">Folder with the encoder, decoder, joiner and tokens files</param>
/// <param name="numThreads">ONNX intra-op thread count</param>
namespace Klacks.Stt.Infrastructure;

using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using SherpaOnnx;

public sealed class SherpaRecognizerHandle : IRecognizerHandle
{
    private readonly OfflineRecognizer _recognizer;

    public SherpaRecognizerHandle(string modelPath, int numThreads)
    {
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = SttConstants.SampleRate;
        config.FeatConfig.FeatureDim = SttConstants.FeatureDim;
        config.ModelConfig.Transducer.Encoder = Path.Combine(modelPath, SttConstants.EncoderFile);
        config.ModelConfig.Transducer.Decoder = Path.Combine(modelPath, SttConstants.DecoderFile);
        config.ModelConfig.Transducer.Joiner = Path.Combine(modelPath, SttConstants.JoinerFile);
        config.ModelConfig.Tokens = Path.Combine(modelPath, SttConstants.TokensFile);
        config.ModelConfig.NumThreads = numThreads;
        config.ModelConfig.ModelType = SttConstants.SherpaModelType;
        config.DecodingMethod = SttConstants.SherpaDecodingMethod;
        _recognizer = new OfflineRecognizer(config);
    }

    public string Decode(float[] samples)
    {
        using var stream = _recognizer.CreateStream();
        stream.AcceptWaveform(SttConstants.SampleRate, samples);
        _recognizer.Decode(stream);
        return stream.Result.Text.Trim();
    }

    public void Dispose() => _recognizer.Dispose();
}
