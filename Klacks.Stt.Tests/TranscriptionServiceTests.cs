// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class TranscriptionServiceTests
{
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
    public void Transcribe_UnsupportedLanguage_DoesNotCallEngine()
    {
        var outcome = _service.Transcribe(ShortWav(), "ja");

        outcome.Status.ShouldBe(TranscriptionStatus.UnsupportedLanguage);
        _engine.DidNotReceiveWithAnyArgs().Transcribe(default!);
    }

    [Test]
    public void Transcribe_ModelMissing_ReturnsModelNotInstalled()
    {
        _modelStore.IsInstalled.Returns(false);

        var outcome = _service.Transcribe(ShortWav(), "de");

        outcome.Status.ShouldBe(TranscriptionStatus.ModelNotInstalled);
        _engine.DidNotReceiveWithAnyArgs().Transcribe(default!);
    }

    [Test]
    public void Transcribe_GarbageBytes_ReturnsInvalidAudio()
    {
        var outcome = _service.Transcribe("not audio"u8.ToArray(), "de");

        outcome.Status.ShouldBe(TranscriptionStatus.InvalidAudio);
    }

    [Test]
    public void Transcribe_ShortAudio_ReturnsEngineText()
    {
        _engine.Transcribe(Arg.Any<float[]>()).Returns("Hallo Welt");

        var outcome = _service.Transcribe(ShortWav(), "de-CH");

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBe("Hallo Welt");
    }

    [Test]
    public void Transcribe_EmptyAudio_ReturnsEmptyTextWithoutCallingEngine()
    {
        var outcome = _service.Transcribe(TestAudio.Pcm16Wav([], 16000, 1), null);

        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldBeEmpty();
        _engine.DidNotReceiveWithAnyArgs().Transcribe(default!);
    }

    [Test]
    public void Transcribe_LongAudio_CallsEnginePerChunkAndJoins()
    {
        _engine.Transcribe(Arg.Any<float[]>()).Returns("a", "b", "c");
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        var outcome = _service.Transcribe(wav, "de");

        _engine.ReceivedCalls().Count().ShouldBeGreaterThanOrEqualTo(3);
        outcome.Text.ShouldBe("a b c");
    }

    [Test]
    public void Transcribe_EmptyEngineResults_AreSkipped()
    {
        _engine.Transcribe(Arg.Any<float[]>()).Returns("a", string.Empty, "c");
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 60), 16000, 1);

        var outcome = _service.Transcribe(wav, "de");

        outcome.Text.ShouldBe("a c");
    }

    private static byte[] ShortWav() => TestAudio.Pcm16Wav(TestAudio.Sine(16000, 1), 16000, 1);
}
