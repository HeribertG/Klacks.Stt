// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Parakeet TDT recognizer on sherpa-onnx. The model is loaded lazily on first use, requests are serialized, and the
/// recognizer is released after a period without requests to give the memory back.
/// </summary>
/// <param name="modelStore">Provides the folder with the model files</param>
/// <param name="options">Supplies thread count and the idle time after which the model is unloaded</param>
/// <param name="logger">Logs model load and unload</param>
namespace Klacks.Stt.Infrastructure;

using System.Diagnostics;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;
using SherpaOnnx;

public sealed class SherpaParakeetEngine : IRecognizerEngine, IDisposable
{
    private const int MillisecondsPerSecond = 1000;

    private readonly IModelStore _modelStore;
    private readonly SttOptions _options;
    private readonly ILogger<SherpaParakeetEngine> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Timer _idleTimer;
    private OfflineRecognizer? _recognizer;
    private long _lastUseTicks;

    public SherpaParakeetEngine(IModelStore modelStore, IOptions<SttOptions> options, ILogger<SherpaParakeetEngine> logger)
    {
        _modelStore = modelStore;
        _options = options.Value;
        _logger = logger;
        var interval = TimeSpan.FromSeconds(SttConstants.IdleCheckIntervalSeconds);
        _idleTimer = new Timer(_ => UnloadIfIdle(), null, interval, interval);
    }

    public string Transcribe(float[] samples)
    {
        _gate.Wait();
        try
        {
            _recognizer ??= LoadRecognizer();
            using var stream = _recognizer.CreateStream();
            stream.AcceptWaveform(SttConstants.SampleRate, samples);
            _recognizer.Decode(stream);
            return stream.Result.Text.Trim();
        }
        finally
        {
            _lastUseTicks = Environment.TickCount64;
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _idleTimer.Dispose();
        _gate.Wait();
        try
        {
            _recognizer?.Dispose();
            _recognizer = null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private OfflineRecognizer LoadRecognizer()
    {
        var stopwatch = Stopwatch.StartNew();
        var modelPath = _modelStore.ModelPath;
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = SttConstants.SampleRate;
        config.FeatConfig.FeatureDim = SttConstants.FeatureDim;
        config.ModelConfig.Transducer.Encoder = Path.Combine(modelPath, SttConstants.EncoderFile);
        config.ModelConfig.Transducer.Decoder = Path.Combine(modelPath, SttConstants.DecoderFile);
        config.ModelConfig.Transducer.Joiner = Path.Combine(modelPath, SttConstants.JoinerFile);
        config.ModelConfig.Tokens = Path.Combine(modelPath, SttConstants.TokensFile);
        config.ModelConfig.NumThreads = _options.NumThreads;
        config.ModelConfig.ModelType = SttConstants.SherpaModelType;
        config.DecodingMethod = SttConstants.SherpaDecodingMethod;
        var recognizer = new OfflineRecognizer(config);
        _logger.LogInformation("Parakeet model loaded in {ElapsedMs} ms", stopwatch.ElapsedMilliseconds);
        return recognizer;
    }

    private void UnloadIfIdle()
    {
        if (!_gate.Wait(0))
        {
            return;
        }

        try
        {
            var idleMilliseconds = Environment.TickCount64 - _lastUseTicks;
            if (_recognizer is not null && idleMilliseconds > _options.IdleUnloadSeconds * (long)MillisecondsPerSecond)
            {
                _recognizer.Dispose();
                _recognizer = null;
                _logger.LogInformation("Parakeet model unloaded after {IdleSeconds} s idle", idleMilliseconds / MillisecondsPerSecond);
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
