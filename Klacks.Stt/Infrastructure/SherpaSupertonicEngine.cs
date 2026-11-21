// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Supertonic text-to-speech engine. The synthesizer is created lazily on first use, requests are serialized without
/// blocking threads while they wait, and the synthesizer is released after a period without requests to give the
/// memory back.
/// </summary>
/// <param name="handleFactory">Creates the synthesizer handle when the model has to be loaded</param>
/// <param name="options">Supplies the idle time after which the model is unloaded</param>
/// <param name="logger">Logs model load and unload</param>
/// <param name="timeProvider">Clock for the idle timer and idle measurement</param>
namespace Klacks.Stt.Infrastructure;

using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;

public sealed class SherpaSupertonicEngine : ISpeechEngine, IDisposable
{
    private readonly Func<ISpeechHandle> _handleFactory;
    private readonly SttOptions _options;
    private readonly ILogger<SherpaSupertonicEngine> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ITimer _idleTimer;
    private ISpeechHandle? _handle;
    private long _lastUseTimestamp;
    private volatile bool _disposed;

    public SherpaSupertonicEngine(ISpeechModelStore modelStore, IOptions<SttOptions> options, ILogger<SherpaSupertonicEngine> logger)
        : this(
            () => new SherpaTtsHandle(modelStore.ModelPath, options.Value.NumThreads),
            options,
            logger,
            TimeProvider.System)
    {
    }

    internal SherpaSupertonicEngine(
        Func<ISpeechHandle> handleFactory,
        IOptions<SttOptions> options,
        ILogger<SherpaSupertonicEngine> logger,
        TimeProvider timeProvider)
    {
        _handleFactory = handleFactory;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider;
        _lastUseTimestamp = timeProvider.GetTimestamp();
        var interval = TimeSpan.FromSeconds(SttConstants.IdleCheckIntervalSeconds);
        _idleTimer = timeProvider.CreateTimer(_ => UnloadIfIdle(), null, interval, interval);
    }

    public async Task<SpeechAudio> SynthesizeAsync(
        string text,
        int speakerId,
        float speed,
        string language,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return await Task.Run(() => GenerateLoaded(text, speakerId, speed, language), cancellationToken);
        }
        finally
        {
            _lastUseTimestamp = _timeProvider.GetTimestamp();
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _idleTimer.Dispose();
        _gate.Wait();
        try
        {
            _disposed = true;
            _handle?.Dispose();
            _handle = null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private SpeechAudio GenerateLoaded(string text, int speakerId, float speed, string language)
    {
        _handle ??= LoadHandle();
        return _handle.Generate(text, speakerId, speed, language);
    }

    private ISpeechHandle LoadHandle()
    {
        var started = _timeProvider.GetTimestamp();
        var handle = _handleFactory();
        _logger.LogInformation("Supertonic model loaded in {ElapsedMs} ms", _timeProvider.GetElapsedTime(started).TotalMilliseconds);
        return handle;
    }

    private void UnloadIfIdle()
    {
        if (!_gate.Wait(0))
        {
            return;
        }

        try
        {
            var idle = _timeProvider.GetElapsedTime(_lastUseTimestamp);
            if (_handle is not null && idle > TimeSpan.FromSeconds(_options.IdleUnloadSeconds))
            {
                _handle.Dispose();
                _handle = null;
                _logger.LogInformation("Supertonic model unloaded after {IdleSeconds} s idle", (long)idle.TotalSeconds);
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
