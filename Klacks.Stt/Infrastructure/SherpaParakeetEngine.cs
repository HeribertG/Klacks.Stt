// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Parakeet TDT recognizer engine. The recognizer is created lazily on first use, requests are serialized without
/// blocking threads while they wait, and the recognizer is released after a period without requests to give the
/// memory back.
/// </summary>
/// <param name="handleFactory">Creates the recognizer handle when the model has to be loaded</param>
/// <param name="options">Supplies the idle time after which the model is unloaded</param>
/// <param name="logger">Logs model load and unload</param>
/// <param name="timeProvider">Clock for the idle timer and idle measurement</param>
namespace Klacks.Stt.Infrastructure;

using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;

public sealed class SherpaParakeetEngine : IRecognizerEngine, IDisposable
{
    private readonly Func<IRecognizerHandle> _handleFactory;
    private readonly SttOptions _options;
    private readonly ILogger<SherpaParakeetEngine> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ITimer _idleTimer;
    private IRecognizerHandle? _handle;
    private long _lastUseTimestamp;
    private volatile bool _disposed;

    public SherpaParakeetEngine(IModelStore modelStore, IOptions<SttOptions> options, ILogger<SherpaParakeetEngine> logger)
        : this(
            () => new SherpaRecognizerHandle(modelStore.ModelPath, options.Value.NumThreads),
            options,
            logger,
            TimeProvider.System)
    {
    }

    internal SherpaParakeetEngine(
        Func<IRecognizerHandle> handleFactory,
        IOptions<SttOptions> options,
        ILogger<SherpaParakeetEngine> logger,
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

    public async Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return await Task.Run(() => DecodeLoaded(samples), cancellationToken);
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

    private string DecodeLoaded(float[] samples)
    {
        _handle ??= LoadHandle();
        return _handle.Decode(samples);
    }

    private IRecognizerHandle LoadHandle()
    {
        var started = _timeProvider.GetTimestamp();
        var handle = _handleFactory();
        _logger.LogInformation("Parakeet model loaded in {ElapsedMs} ms", _timeProvider.GetElapsedTime(started).TotalMilliseconds);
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
                _logger.LogInformation("Parakeet model unloaded after {IdleSeconds} s idle", (long)idle.TotalSeconds);
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
