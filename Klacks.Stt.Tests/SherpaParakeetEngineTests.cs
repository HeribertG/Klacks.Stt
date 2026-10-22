// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SherpaParakeetEngineTests
{
    private const int IdleUnloadSeconds = 300;
    private static readonly float[] Samples = new float[16000];

    private FakeTimeProvider _time = null!;
    private List<FakeRecognizerHandle> _handles = null!;
    private Func<float[], string>? _decode;

    [SetUp]
    public void SetUp()
    {
        _time = new FakeTimeProvider();
        _handles = [];
        _decode = null;
    }

    [Test]
    public async Task TranscribeAsync_FirstCall_LoadsOnceAndReusesHandle()
    {
        using var engine = CreateEngine();

        await engine.TranscribeAsync(Samples, CancellationToken.None);
        await engine.TranscribeAsync(Samples, CancellationToken.None);

        _handles.Count.ShouldBe(1);
        _handles[0].DecodeCount.ShouldBe(2);
    }

    [Test]
    public async Task IdleTimer_AfterIdlePeriod_UnloadsHandle()
    {
        using var engine = CreateEngine();
        await engine.TranscribeAsync(Samples, CancellationToken.None);

        _time.Advance(IdlePlusOneCheck());

        _handles[0].Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task IdleTimer_BeforeIdlePeriod_KeepsHandle()
    {
        using var engine = CreateEngine();
        await engine.TranscribeAsync(Samples, CancellationToken.None);

        _time.Advance(TimeSpan.FromSeconds(IdleUnloadSeconds / 2));

        _handles[0].Disposed.ShouldBeFalse();
    }

    [Test]
    public async Task IdleTimer_WhileDecodeInFlight_DoesNotUnload()
    {
        using var decodeStarted = new ManualResetEventSlim();
        using var releaseDecode = new ManualResetEventSlim();
        _decode = _ =>
        {
            decodeStarted.Set();
            releaseDecode.Wait();
            return "late";
        };
        using var engine = CreateEngine();
        var pending = engine.TranscribeAsync(Samples, CancellationToken.None);
        decodeStarted.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue();

        _time.Advance(IdlePlusOneCheck());
        _handles[0].Disposed.ShouldBeFalse();

        releaseDecode.Set();
        (await pending).ShouldBe("late");
        _time.Advance(TimeSpan.FromSeconds(IdleUnloadSeconds / 2));
        _handles[0].Disposed.ShouldBeFalse();
    }

    [Test]
    public async Task TranscribeAsync_AfterUnload_ReloadsHandle()
    {
        using var engine = CreateEngine();
        await engine.TranscribeAsync(Samples, CancellationToken.None);
        _time.Advance(IdlePlusOneCheck());

        await engine.TranscribeAsync(Samples, CancellationToken.None);

        _handles.Count.ShouldBe(2);
        _handles[0].Disposed.ShouldBeTrue();
        _handles[1].Disposed.ShouldBeFalse();
    }

    [Test]
    public async Task Dispose_WhileIdle_DisposesHandle()
    {
        var engine = CreateEngine();
        await engine.TranscribeAsync(Samples, CancellationToken.None);

        engine.Dispose();

        _handles[0].Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task TranscribeAsync_AfterDispose_ThrowsObjectDisposed()
    {
        var engine = CreateEngine();
        engine.Dispose();

        await Should.ThrowAsync<ObjectDisposedException>(() => engine.TranscribeAsync(Samples, CancellationToken.None));
    }

    [Test]
    public async Task TranscribeAsync_CancelledBeforeStart_Throws()
    {
        using var engine = CreateEngine();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => engine.TranscribeAsync(Samples, cts.Token));
        _handles.Count.ShouldBe(0);
    }

    private static TimeSpan IdlePlusOneCheck() =>
        TimeSpan.FromSeconds(IdleUnloadSeconds + SttConstants.IdleCheckIntervalSeconds);

    private SherpaParakeetEngine CreateEngine()
    {
        var options = Options.Create(new SttOptions { IdleUnloadSeconds = IdleUnloadSeconds });
        IRecognizerHandle Factory()
        {
            var handle = new FakeRecognizerHandle(_decode);
            _handles.Add(handle);
            return handle;
        }

        return new SherpaParakeetEngine(Factory, options, NullLogger<SherpaParakeetEngine>.Instance, _time);
    }
}
