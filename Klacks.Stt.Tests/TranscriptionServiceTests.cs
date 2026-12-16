// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class TranscriptionServiceTests
{
    private const int MinTranscribableSamples = 4800;
    private const string ParakeetPath = "/models/parakeet";
    private const string RibbonPath = "/models/ribbon";

    private IRecognizerEngine _engine = null!;
    private IModelStore _modelStore = null!;
    private IRibbonModelStore _ribbonStore = null!;
    private TranscriptionService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _engine = Substitute.For<IRecognizerEngine>();
        _modelStore = Substitute.For<IModelStore>();
        _modelStore.IsInstalled.Returns(true);
        _modelStore.ModelPath.Returns(ParakeetPath);
        _ribbonStore = Substitute.For<IRibbonModelStore>();
        _ribbonStore.IsInstalled.Returns(true);
        _ribbonStore.ModelPath.Returns(RibbonPath);
        _service = new TranscriptionService(_engine, _modelStore, _ribbonStore);
    }

    [Test]
    public async Task TranscribeAsync_UnsupportedLanguage_DoesNotCallEngine()
    {
        var outcome = await _service.TranscribeAsync(ShortWav(), "ja", null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.UnsupportedLanguage);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [Test]
    public async Task TranscribeAsync_ModelMissing_ReturnsModelNotInstalled()
    {
        _modelStore.IsInstalled.Returns(false);

        var outcome = await _service.TranscribeAsync(ShortWav(), "de", null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.ModelNotInstalled);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [TestCase(RibbonConstants.ModelId, RibbonPath)]
    [TestCase(SttConstants.ModelId, ParakeetPath)]
    [TestCase("deepdml/faster-whisper-large-v3-turbo-ct2", ParakeetPath)]
    [TestCase("", ParakeetPath)]
    [TestCase(null, ParakeetPath)]
    public async Task TranscribeAsync_NamedModel_UsesItsFolderAndParakeetForEveryOtherName(string? model, string expectedPath)
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("ok");

        var outcome = await _service.TranscribeAsync(ShortWav(), "de", model, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        await _engine.Received(1).TranscribeAsync(Arg.Any<float[]>(), expectedPath, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task TranscribeAsync_RibbonNamedButMissing_ReturnsModelNotInstalledAndNeverFallsBack()
    {
        _ribbonStore.IsInstalled.Returns(false);

        var outcome = await _service.TranscribeAsync(ShortWav(), "de", RibbonConstants.ModelId, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.ModelNotInstalled);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [Test]
    public async Task TranscribeAsync_GarbageBytes_ReturnsInvalidAudio()
    {
        var outcome = await _service.TranscribeAsync("not audio"u8.ToArray(), "de", null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.InvalidAudio);
    }

    [Test]
    public async Task TranscribeAsync_ShortAudio_ReturnsEngineText()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("Hallo Welt");

        var outcome = await _service.TranscribeAsync(ShortWav(), "de-CH", null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBe("Hallo Welt");
    }

    [Test]
    public async Task TranscribeAsync_EmptyAudio_ReturnsEmptyTextWithoutCallingEngine()
    {
        var outcome = await _service.TranscribeAsync(TestAudio.Pcm16Wav([], 16000, 1), null, null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBeEmpty();
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [Test]
    public async Task TranscribeAsync_AudioShorterThanMinimum_ReturnsEmptyOkWithoutCallingEngine()
    {
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 0.2), 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBeEmpty();
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [Test]
    public async Task TranscribeAsync_AudioOfExactlyMinimumLength_CallsEngine()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("ok");
        var wav = TestAudio.Pcm16Wav(new short[MinTranscribableSamples], 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", null, CancellationToken.None);

        outcome.Text.ShouldBe("ok");
    }

    [Test]
    public async Task TranscribeAsync_LongAudio_CallsEnginePerChunkAndJoins()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("a", "b", "c");
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", null, CancellationToken.None);

        _engine.ReceivedCalls().Count().ShouldBeGreaterThanOrEqualTo(3);
        outcome.Text.ShouldBe("a b c");
    }

    [Test]
    public async Task TranscribeAsync_EmptyEngineResults_AreSkipped()
    {
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("a", string.Empty, "c");
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", null, CancellationToken.None);

        outcome.Text.ShouldBe("a c");
    }

    [Test]
    public async Task TranscribeAsync_CancelledBetweenChunks_StopsAndThrows()
    {
        using var cts = new CancellationTokenSource();
        _engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return "a";
            });
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        await Should.ThrowAsync<OperationCanceledException>(() => _service.TranscribeAsync(wav, "de", null, cts.Token));

        _engine.ReceivedCalls().Count().ShouldBe(1);
    }

    [Test]
    public async Task TranscribeAsync_AudioOverDurationLimit_ReturnsAudioTooLongWithoutCallingEngine()
    {
        var seconds = (int)SttConstants.MaxAudioSeconds + 1;
        var wav = TestAudio.Pcm16Wav(new short[8000 * seconds], 8000, 1);

        var outcome = await _service.TranscribeAsync(wav, "de", null, CancellationToken.None);

        outcome.Status.ShouldBe(TranscriptionStatus.AudioTooLong);
        await _engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    private static byte[] ShortWav() => TestAudio.Pcm16Wav(TestAudio.Sine(16000, 1), 16000, 1);
}
