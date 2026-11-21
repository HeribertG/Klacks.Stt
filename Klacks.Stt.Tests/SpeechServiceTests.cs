// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SpeechServiceTests
{
    private const int Rate = 44100;
    private const int SilenceSamples = Rate * 150 / 1000;

    private ISpeechEngine _engine = null!;
    private ISpeechModelStore _modelStore = null!;
    private SpeechService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _engine = Substitute.For<ISpeechEngine>();
        _modelStore = Substitute.For<ISpeechModelStore>();
        _modelStore.IsInstalled.Returns(true);
        _engine.SynthesizeAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(new SpeechAudio(new float[1000], Rate));
        _service = new SpeechService(_engine, _modelStore);
    }

    [Test]
    public async Task Synthesize_ValidRequest_ReturnsWavAndPassesSpeakerSpeedAndLanguage()
    {
        var outcome = await _service.SynthesizeAsync(Request(voice: "supertonic:M2", language: "de-CH", speed: 1.25), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.Ok);
        System.Text.Encoding.ASCII.GetString(outcome.Wav, 0, 4).ShouldBe("RIFF");
        BinaryPrimitives.ReadInt32LittleEndian(outcome.Wav.AsSpan(24)).ShouldBe(Rate);
        await _engine.Received(1).SynthesizeAsync("Hallo Welt.", 6, 1.25f, "de", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Synthesize_NoSpeed_UsesDefaultOfOne()
    {
        await _service.SynthesizeAsync(Request(), CancellationToken.None);

        await _engine.Received(1).SynthesizeAsync(Arg.Any<string>(), Arg.Any<int>(), 1f, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Synthesize_SeveralChunks_ConcatenatesWithSilenceBetween()
    {
        var sentence = new string('a', 300) + ".";
        var request = Request(input: sentence + " " + sentence + " " + sentence);
        _engine.SynthesizeAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(new SpeechAudio(new float[1000], Rate));

        var outcome = await _service.SynthesizeAsync(request, CancellationToken.None);

        await _engine.Received(3).SynthesizeAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<float>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        var dataBytes = BinaryPrimitives.ReadInt32LittleEndian(outcome.Wav.AsSpan(40));
        dataBytes.ShouldBe((3 * 1000 + 2 * SilenceSamples) * 2);
    }

    [Test]
    public async Task Synthesize_ChunksAreSynthesizedInOrder()
    {
        var sentence = new string('a', 300) + ".";
        var other = new string('b', 300) + ".";
        var seen = new List<string>();
        _engine.SynthesizeAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(call =>
            {
                seen.Add(call.ArgAt<string>(0));
                return new SpeechAudio(new float[10], Rate);
            });

        await _service.SynthesizeAsync(Request(input: sentence + " " + other), CancellationToken.None);

        seen.ShouldBe([sentence, other]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("... ???")]
    public async Task Synthesize_NoSpeakableInput_IsInvalidRequest(string? input)
    {
        var outcome = await _service.SynthesizeAsync(Request(input: input), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.InvalidRequest);
        await _engine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [TestCase(0.49)]
    [TestCase(2.01)]
    [TestCase(0.0)]
    [TestCase(-1.0)]
    [TestCase(double.NaN)]
    public async Task Synthesize_SpeedOutOfRange_IsInvalidRequest(double speed)
    {
        var outcome = await _service.SynthesizeAsync(Request(speed: speed), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.InvalidRequest);
    }

    [TestCase(0.5)]
    [TestCase(2.0)]
    public async Task Synthesize_SpeedAtBounds_IsAccepted(double speed)
    {
        var outcome = await _service.SynthesizeAsync(Request(speed: speed), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.Ok);
    }

    [Test]
    public async Task Synthesize_MissingLanguage_IsInvalidRequest()
    {
        var outcome = await _service.SynthesizeAsync(Request(language: null), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.InvalidRequest);
    }

    [Test]
    public async Task Synthesize_TextOverLimit_IsTextTooLong()
    {
        var outcome = await _service.SynthesizeAsync(Request(input: new string('a', TtsConstants.MaxInputChars + 1)), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.TextTooLong);
        await _engine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [Test]
    public async Task Synthesize_UnknownVoice_IsUnknownVoice()
    {
        var outcome = await _service.SynthesizeAsync(Request(voice: "supertonic:X9"), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.UnknownVoice);
    }

    [TestCase("mt")]
    [TestCase("ja")]
    public async Task Synthesize_UnsupportedLanguage_NeverReachesTheEngine(string language)
    {
        var outcome = await _service.SynthesizeAsync(Request(language: language), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.UnsupportedLanguage);
        await _engine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [Test]
    public async Task Synthesize_ModelNotInstalled_IsModelNotInstalled()
    {
        _modelStore.IsInstalled.Returns(false);

        var outcome = await _service.SynthesizeAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(SpeechStatus.ModelNotInstalled);
        await _engine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [Test]
    public async Task Synthesize_EngineThrows_Propagates()
    {
        _engine.SynthesizeAsync(default!, default, default, default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("boom"));

        await Should.ThrowAsync<InvalidOperationException>(() => _service.SynthesizeAsync(Request(), CancellationToken.None));
    }

    [Test]
    public async Task Synthesize_Cancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _service.SynthesizeAsync(Request(), cts.Token));
    }

    private static SpeechRequest Request(
        string? input = "Hallo Welt.",
        string? voice = "supertonic:F1",
        string? language = "de",
        double? speed = null) =>
        new() { Input = input, Voice = voice, Language = language, Speed = speed };
}
