// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SherpaSupertonicEngineTests
{
    private const int IdleUnloadSeconds = 300;
    private const string Language = "de";

    private FakeTimeProvider _time = null!;
    private List<FakeSpeechHandle> _handles = null!;
    private Func<string, SpeechAudio>? _generate;

    [SetUp]
    public void SetUp()
    {
        _time = new FakeTimeProvider();
        _handles = [];
        _generate = null;
    }

    [Test]
    public async Task SynthesizeAsync_FirstCall_LoadsOnceAndReusesHandle()
    {
        using var engine = CreateEngine();

        await engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);
        await engine.SynthesizeAsync("b", 0, 1f, Language, CancellationToken.None);

        _handles.Count.ShouldBe(1);
        _handles[0].GenerateCount.ShouldBe(2);
    }

    [Test]
    public async Task SynthesizeAsync_ReturnsTheHandleAudio()
    {
        _generate = _ => new SpeechAudio(new float[7], 22050);
        using var engine = CreateEngine();

        var audio = await engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);

        audio.Samples.Length.ShouldBe(7);
        audio.SampleRate.ShouldBe(22050);
    }

    [Test]
    public async Task IdleTimer_AfterIdlePeriod_UnloadsHandle()
    {
        using var engine = CreateEngine();
        await engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);

        _time.Advance(IdlePlusOneCheck());

        _handles[0].Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task IdleTimer_BeforeIdlePeriod_KeepsHandle()
    {
        using var engine = CreateEngine();
        await engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);

        _time.Advance(TimeSpan.FromSeconds(IdleUnloadSeconds / 2));

        _handles[0].Disposed.ShouldBeFalse();
    }

    [Test]
    public async Task IdleTimer_WhileSynthesisInFlight_DoesNotUnload()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        _generate = _ =>
        {
            started.Set();
            release.Wait();
            return new SpeechAudio(new float[1], 44100);
        };
        using var engine = CreateEngine();
        var pending = engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);
        started.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue();

        _time.Advance(IdlePlusOneCheck());
        _handles[0].Disposed.ShouldBeFalse();

        release.Set();
        await pending;
        _time.Advance(TimeSpan.FromSeconds(IdleUnloadSeconds / 2));
        _handles[0].Disposed.ShouldBeFalse();
    }

    [Test]
    public async Task SynthesizeAsync_AfterUnload_ReloadsHandle()
    {
        using var engine = CreateEngine();
        await engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);
        _time.Advance(IdlePlusOneCheck());

        await engine.SynthesizeAsync("b", 0, 1f, Language, CancellationToken.None);

        _handles.Count.ShouldBe(2);
        _handles[0].Disposed.ShouldBeTrue();
        _handles[1].Disposed.ShouldBeFalse();
    }

    [Test]
    public async Task Dispose_WhileIdle_DisposesHandle()
    {
        var engine = CreateEngine();
        await engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None);

        engine.Dispose();

        _handles[0].Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task SynthesizeAsync_AfterDispose_ThrowsObjectDisposed()
    {
        var engine = CreateEngine();
        engine.Dispose();

        await Should.ThrowAsync<ObjectDisposedException>(() => engine.SynthesizeAsync("a", 0, 1f, Language, CancellationToken.None));
    }

    [Test]
    public async Task SynthesizeAsync_CancelledBeforeStart_Throws()
    {
        using var engine = CreateEngine();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => engine.SynthesizeAsync("a", 0, 1f, Language, cts.Token));
        _handles.Count.ShouldBe(0);
    }

    private static TimeSpan IdlePlusOneCheck() =>
        TimeSpan.FromSeconds(IdleUnloadSeconds + SttConstants.IdleCheckIntervalSeconds);

    private SherpaSupertonicEngine CreateEngine()
    {
        var options = Options.Create(new SttOptions { IdleUnloadSeconds = IdleUnloadSeconds });
        ISpeechHandle Factory()
        {
            var handle = new FakeSpeechHandle(_generate);
            _handles.Add(handle);
            return handle;
        }

        return new SherpaSupertonicEngine(Factory, options, NullLogger<SherpaSupertonicEngine>.Instance, _time);
    }
}
