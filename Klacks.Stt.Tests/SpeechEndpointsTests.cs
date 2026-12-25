// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SpeechEndpointsTests
{
    private const string LeakedPath = "/secret/models/path";
    private const string Route = "/v1/audio/speech";
    private const int Rate = 44100;

    private SttApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new SttApiFactory();
        _factory.SpeechModelStore.IsInstalled.Returns(true);
        _factory.SpeechEngine.SynthesizeAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(new SpeechAudio(new float[Rate / 10], Rate));
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Speech_ValidRequest_ReturnsWavFromTheEngineSampleRate()
    {
        var response = await Post(new { input = "Hallo Welt.", voice = "supertonic:F1", language = "de", speed = 1.0 });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("audio/wav");
        var wav = await response.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(wav, 0, 4).ShouldBe("RIFF");
        BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22)).ShouldBe((short)1);
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)).ShouldBe(Rate);
        BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(34)).ShouldBe((short)16);
        BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)).ShouldBe(Rate / 10 * 2);
    }

    [Test]
    public async Task Speech_SpeedOmitted_DefaultsToOne()
    {
        var response = await Post(new { input = "Hallo.", voice = "supertonic:F1", language = "de" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await _factory.SpeechEngine.Received(1).SynthesizeAsync("Hallo.", 0, 1f, "de", Arg.Any<CancellationToken>());
    }

    [TestCase("supertonic:F1", 0)]
    [TestCase("supertonic:F5", 4)]
    [TestCase("supertonic:M1", 5)]
    [TestCase("supertonic:M5", 9)]
    public async Task Speech_Voice_IsMappedToTheSpeakerId(string voice, int expectedSid)
    {
        var response = await Post(new { input = "Hallo.", voice, language = "de" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await _factory.SpeechEngine.Received(1).SynthesizeAsync(Arg.Any<string>(), expectedSid, Arg.Any<float>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Speech_SpeedAndLanguage_ArePassedToTheEngine()
    {
        await Post(new { input = "Bonjour.", voice = "supertonic:F2", language = "fr", speed = 0.5 });

        await _factory.SpeechEngine.Received(1).SynthesizeAsync("Bonjour.", 1, 0.5f, "fr", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Speech_InvalidJson_Returns400InvalidRequest()
    {
        var response = await _client.PostAsync(Route, new StringContent("{not json", Encoding.UTF8, "application/json"));

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Test]
    public async Task Speech_NotJsonContentType_Returns400InvalidRequest()
    {
        var response = await _client.PostAsync(Route, new StringContent("input=Hallo", Encoding.UTF8, "text/plain"));

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Test]
    public async Task Speech_JsonNull_Returns400InvalidRequest()
    {
        var response = await _client.PostAsync(Route, new StringContent("null", Encoding.UTF8, "application/json"));

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Test]
    public async Task Speech_SpeedWithWrongType_Returns400InvalidRequest()
    {
        var response = await _client.PostAsync(
            Route,
            new StringContent("""{"input":"a","voice":"supertonic:F1","language":"de","speed":"fast"}""", Encoding.UTF8, "application/json"));

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task Speech_EmptyInput_Returns400InvalidRequest(string input)
    {
        var response = await Post(new { input, voice = "supertonic:F1", language = "de" });

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Test]
    public async Task Speech_MissingInput_Returns400InvalidRequest()
    {
        var response = await Post(new { voice = "supertonic:F1", language = "de" });

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [TestCase(0.4)]
    [TestCase(2.1)]
    [TestCase(-1.0)]
    public async Task Speech_SpeedOutOfRange_Returns400InvalidRequest(double speed)
    {
        var response = await Post(new { input = "Hallo.", voice = "supertonic:F1", language = "de", speed });

        await AssertError(response, HttpStatusCode.BadRequest, "invalid_request");
    }

    [TestCase(0.5)]
    [TestCase(2.0)]
    public async Task Speech_SpeedAtBounds_Returns200(double speed)
    {
        var response = await Post(new { input = "Hallo.", voice = "supertonic:F1", language = "de", speed });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Speech_UnknownVoice_Returns400UnknownVoice()
    {
        var response = await Post(new { input = "Hallo.", voice = "supertonic:Z9", language = "de" });

        await AssertError(response, HttpStatusCode.BadRequest, "unknown_voice");
    }

    [Test]
    public async Task Speech_MissingVoice_Returns400UnknownVoice()
    {
        var response = await Post(new { input = "Hallo.", language = "de" });

        await AssertError(response, HttpStatusCode.BadRequest, "unknown_voice");
    }

    [TestCase("mt")]
    [TestCase("ja")]
    public async Task Speech_UnsupportedLanguage_Returns400AndNeverReachesTheEngine(string language)
    {
        var response = await Post(new { input = "Hallo.", voice = "supertonic:F1", language });

        await AssertError(response, HttpStatusCode.BadRequest, "unsupported_language");
        await _factory.SpeechEngine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [Test]
    public async Task Speech_TextOverLimit_Returns413TextTooLong()
    {
        var response = await Post(new { input = new string('a', TtsConstants.MaxInputChars + 1), voice = "supertonic:F1", language = "de" });

        await AssertError(response, HttpStatusCode.RequestEntityTooLarge, "text_too_long");
        await _factory.SpeechEngine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [Test]
    public async Task Speech_TextAtLimit_Returns200()
    {
        var input = string.Concat(Enumerable.Repeat("wort ", TtsConstants.MaxInputChars / 5));

        var response = await Post(new { input, voice = "supertonic:F1", language = "de" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Speech_BodyOverLimit_Returns413PayloadTooLarge()
    {
        using var kestrelFactory = new SttApiFactory();
        kestrelFactory.UseKestrel();
        using var client = kestrelFactory.CreateClient();
        client.DefaultRequestHeaders.ExpectContinue = true;
        var padding = new string('x', (int)TtsConstants.MaxRequestBodyBytes + 1);

        var response = await client.PostAsJsonAsync(Route, new { input = "a", voice = "supertonic:F1", language = "de", padding });

        await AssertError(response, HttpStatusCode.RequestEntityTooLarge, "payload_too_large");
    }

    [Test]
    public async Task Speech_ModelNotInstalled_Returns503()
    {
        _factory.SpeechModelStore.IsInstalled.Returns(false);

        var response = await Post(new { input = "Hallo.", voice = "supertonic:F1", language = "de" });

        await AssertError(response, HttpStatusCode.ServiceUnavailable, "model_not_installed");
    }

    [Test]
    public async Task Speech_EngineThrows_Returns500WithoutDetails()
    {
        _factory.SpeechEngine.SynthesizeAsync(default!, default, default, default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException(LeakedPath));

        var response = await Post(new { input = "Hallo.", voice = "supertonic:F1", language = "de" });

        await AssertError(response, HttpStatusCode.InternalServerError, "synthesis_failed");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LeakedPath);
    }

    [Test]
    public async Task Speech_GateFull_Returns429WithRetryAfter()
    {
        var release = new TaskCompletionSource<SpeechAudio>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.SpeechEngine.SynthesizeAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(_ =>
            {
                started.TrySetResult();
                return release.Task;
            });
        using var narrow = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<SpeechGate>();
            services.AddSingleton(new SpeechGate(1, 0));
        }));
        using var client = narrow.CreateClient();
        var body = JsonContent.Create(new { input = "Hallo.", voice = "supertonic:F1", language = "de" });

        var first = client.PostAsync(Route, body);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = await client.PostAsJsonAsync(Route, new { input = "Hallo.", voice = "supertonic:F1", language = "de" });
        release.SetResult(new SpeechAudio(new float[10], Rate));
        var firstResponse = await first;

        await AssertError(second, HttpStatusCode.TooManyRequests, "busy");
        second.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(SttConstants.BusyRetryAfterSeconds));
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Speech_DoesNotUseTheTranscriptionGate()
    {
        using var narrow = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TranscriptionGate>();
            services.AddSingleton(new TranscriptionGate(1, 0));
        }));
        var gate = narrow.Services.GetRequiredService<TranscriptionGate>();
        using var occupied = await gate.TryEnterAsync(CancellationToken.None);
        using var client = narrow.CreateClient();

        var response = await client.PostAsJsonAsync(Route, new { input = "Hallo.", voice = "supertonic:F1", language = "de" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Models_BothInstalled_ListsBoth()
    {
        _factory.ModelStore.IsInstalled.Returns(true);

        var json = await _client.GetFromJsonAsync<JsonElement>("/v1/models");

        json.GetProperty("data").EnumerateArray().Select(m => m.GetProperty("id").GetString())
            .ShouldBe([SttConstants.ModelId, TtsConstants.ModelId]);
    }

    [Test]
    public async Task Models_OnlySpeechInstalled_ListsOnlySpeech()
    {
        _factory.ModelStore.IsInstalled.Returns(false);

        var json = await _client.GetFromJsonAsync<JsonElement>("/v1/models");

        json.GetProperty("data").EnumerateArray().Select(m => m.GetProperty("id").GetString())
            .ShouldBe([TtsConstants.ModelId]);
    }

    [Test]
    public async Task InstallModel_Supertonic_NotInstalled_InstallsAndReturns201()
    {
        _factory.SpeechModelStore.IsInstalled.Returns(false);

        var response = await _client.PostAsync($"/v1/models/{TtsConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.SpeechModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
        await _factory.ModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [Test]
    public async Task InstallModel_Supertonic_AlreadyInstalled_Returns200WithoutDownload()
    {
        _factory.SpeechModelStore.IsCurrent.Returns(true);

        var response = await _client.PostAsync($"/v1/models/{TtsConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await _factory.SpeechModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [Test]
    public async Task InstallModel_Supertonic_DownloadFails_Returns502WithoutDetails()
    {
        _factory.SpeechModelStore.IsInstalled.Returns(false);
        _factory.SpeechModelStore.InstallAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ModelInstallException(SttConstants.ModelInstallFailedMessage, new IOException(LeakedPath)));

        var response = await _client.PostAsync($"/v1/models/{TtsConstants.ModelId}", null);

        await AssertError(response, HttpStatusCode.BadGateway, "download_failed");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LeakedPath);
    }

    private Task<HttpResponseMessage> Post(object body) => _client.PostAsJsonAsync(Route, body);

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("error").GetProperty("code").GetString().ShouldBe(code);
    }
}
