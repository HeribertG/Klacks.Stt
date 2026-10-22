// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class TranscriptionServiceTests
{
    private const int MinTranscribableSamples = 4800;

    private IRecognizerEngine _engine = null!;
    private IModelStore _modelStore = null!;
    private TranscriptionService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _engine = Substitute.For<IRecognizerEngine>();
        _modelStore = Substitute.For<IModelStore>();
        _modelStore.IsInstalled.Returns(true);
        _service = new TranscriptionService(_engine, _modelStore);
    }

    [Test]
    public async Task TranscribeAsync_UnsupportedLanguage_DoesNotCallEngine()
    {
        var outcome = await _service.TranscribeAsync(ShortWav(), "ja", CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.UnsupportedLanguage);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default);
    }

    [Test]
    public async Task TranscribeAsync_ModelMissing_ReturnsModelNotInstalled()
    {
        _modelStore.IsInstalled.Returns(false);

        var outcome = await _service.TranscribeAsync(ShortWav(), "de", CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.ModelNotInstalled);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default);
    }

    [Test]
    public async Task TranscribeAsync_GarbageBytes_ReturnsInvalidAudio()
    {
        var outcome = await _service.TranscribeAsync("not audio"u8.ToArray(), "de", CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.InvalidAudio);
    }

    [Test]
    public async Task TranscribeAsync_ShortAudio_ReturnsEngineText()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).Returns("Hallo Welt");

        var outcome = await _service.TranscribeAsync(ShortWav(), "de-CH", CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBe("Hallo Welt");
    }

    [Test]
    public async Task TranscribeAsync_EmptyAudio_ReturnsEmptyTextWithoutCallingEngine()
    {
        var outcome = await _service.TranscribeAsync(TestAudio.Pcm16Wav([], 16000, 1), null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBeEmpty();
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default);
    }

    [Test]
    public async Task TranscribeAsync_AudioShorterThanMinimum_ReturnsEmptyOkWithoutCallingEngine()
    {
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 0.2), 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBeEmpty();
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default);
    }

    [Test]
    public async Task TranscribeAsync_AudioOfExactlyMinimumLength_CallsEngine()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).Returns("ok");
        var wav = TestAudio.Pcm16Wav(new short[MinTranscribableSamples], 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", CancellationToken.None);

        outcome.Text.ShouldBe("ok");
    }

    [Test]
    public async Task TranscribeAsync_LongAudio_CallsEnginePerChunkAndJoins()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).Returns("a", "b", "c");
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", CancellationToken.None);

        _engine.ReceivedCalls().Count().ShouldBeGreaterThanOrEqualTo(3);
        outcome.Text.ShouldBe("a b c");
    }

    [Test]
    public async Task TranscribeAsync_EmptyEngineResults_AreSkipped()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>()).Returns("a", string.Empty, "c");
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", CancellationToken.None);

        outcome.Text.ShouldBe("a c");
    }

    [Test]
    public async Task TranscribeAsync_CancelledBetweenChunks_StopsAndThrows()
    {
        using var cts = new CancellationTokenSource();
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return "a";
            });
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        await Should.ThrowAsync<OperationCanceledException>(() => _service.TranscribeAsync(wav, "de", cts.Token));

        _engine.ReceivedCalls().Count().ShouldBe(1);
    }

    [Test]
    public async Task TranscribeAsync_AudioOverDurationLimit_ReturnsAudioTooLongWithoutCallingEngine()
    {
        var seconds = (int)SttConstants.MaxAudioSeconds + 1;
        var wav = TestAudio.Pcm16Wav(new short[8000 * seconds], 8000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.AudioTooLong);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default);
    }

    private static byte[] ShortWav() => TestAudio.Pcm16Wav(TestAudio.Sine(16000, 1), 16000, 1);
}
