// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttEndpointsTests
{
    private const string LeakedPath = "/secret/models/path";

    private SttApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new SttApiFactory();
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Models_NotInstalled_ReturnsEmptyList()
    {
        _factory.ModelStore.IsInstalled.Returns(false);

        var json = await GetJsonAsync("/v1/models");

        json.GetProperty("data").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Models_Installed_ReturnsModelId()
    {
        _factory.ModelStore.IsInstalled.Returns(true);

        var json = await GetJsonAsync("/v1/models");

        json.GetProperty("data")[0].GetProperty("id").GetString().ShouldBe(SttConstants.ModelId);
    }

    [Test]
    public async Task InstallModel_UnknownId_Returns404()
    {
        var response = await _client.PostAsync("/v1/models/some-other-model", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ErrorCodeAsync(response)).ShouldBe("unknown_model");
        await _factory.ModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [Test]
    public async Task InstallModel_NotInstalled_InstallsAndReturns201()
    {
        _factory.ModelStore.IsInstalled.Returns(false);

        var response = await _client.PostAsync($"/v1/models/{SttConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.ModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task InstallModel_AlreadyInstalled_Returns200WithoutDownload()
    {
        _factory.ModelStore.IsCurrent.Returns(true);

        var response = await _client.PostAsync($"/v1/models/{SttConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await _factory.ModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [Test]
    public async Task InstallModel_OlderCopyInstalled_InstallsTheCurrentOne()
    {
        _factory.ModelStore.IsInstalled.Returns(true);
        _factory.ModelStore.IsCurrent.Returns(false);

        var response = await _client.PostAsync($"/v1/models/{SttConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.ModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task InstallModel_DownloadFails_Returns502()
    {
        _factory.ModelStore.IsInstalled.Returns(false);
        _factory.ModelStore.InstallAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ModelInstallException(SttConstants.ModelInstallFailedMessage, new IOException(LeakedPath)));

        var response = await _client.PostAsync($"/v1/models/{SttConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await ErrorCodeAsync(response)).ShouldBe("download_failed");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LeakedPath);
    }

    [Test]
    public async Task Transcribe_UnsupportedLanguage_Returns400WithCode()
    {
        var response = await _client.PostAsync("/v1/audio/transcriptions", AudioForm("ja"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("unsupported_language");
    }

    [Test]
    public async Task Transcribe_Supported_ReturnsText()
    {
        _factory.ModelStore.IsInstalled.Returns(true);
        _factory.Engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("Hallo Welt");

        var response = await _client.PostAsync("/v1/audio/transcriptions", AudioForm("de"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("text").GetString().ShouldBe("Hallo Welt");
    }

    [Test]
    public async Task Transcribe_RibbonNamed_UsesTheRibbonFolder()
    {
        _factory.RibbonModelStore.IsInstalled.Returns(true);
        _factory.RibbonModelStore.ModelPath.Returns("/models/ribbon");
        _factory.Engine.TranscribeAsync(Arg.Any<float[]>(), "/models/ribbon", Arg.Any<CancellationToken>()).Returns("Nebel");

        var response = await _client.PostAsync("/v1/audio/transcriptions", AudioForm("de", RibbonConstants.ModelId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("text").GetString().ShouldBe("Nebel");
    }

    [Test]
    public async Task InstallModel_Ribbon_InstallsOnlyRibbonAndListsIt()
    {
        var response = await _client.PostAsync($"/v1/models/{RibbonConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.RibbonModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
        await _factory.ModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);

        _factory.RibbonModelStore.IsInstalled.Returns(true);
        (await GetJsonAsync("/v1/models")).GetProperty("data")[0].GetProperty("id").GetString().ShouldBe(RibbonConstants.ModelId);
    }

    [Test]
    public async Task Transcribe_MissingFile_Returns400()
    {
        var form = new MultipartFormDataContent { { new StringContent("de"), "language" } };

        var response = await _client.PostAsync("/v1/audio/transcriptions", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("invalid_audio");
    }

    [Test]
    public async Task Transcribe_NotMultipart_Returns400()
    {
        var response = await _client.PostAsync("/v1/audio/transcriptions", new StringContent("x"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Transcribe_ModelMissing_Returns503()
    {
        _factory.ModelStore.IsInstalled.Returns(false);

        var response = await _client.PostAsync("/v1/audio/transcriptions", AudioForm("de"));

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ErrorCodeAsync(response)).ShouldBe("model_not_installed");
    }

    [Test]
    public async Task Transcribe_GarbageAudio_Returns400()
    {
        _factory.ModelStore.IsInstalled.Returns(true);
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent("not audio"u8.ToArray()), "file", "audio.wav" },
            { new StringContent("de"), "language" },
        };

        var response = await _client.PostAsync("/v1/audio/transcriptions", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("invalid_audio");
    }

    [Test]
    public async Task Transcribe_EngineThrows_Returns500WithoutDetails()
    {
        _factory.ModelStore.IsInstalled.Returns(true);
        _factory.Engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException(LeakedPath));

        var response = await _client.PostAsync("/v1/audio/transcriptions", AudioForm("de"));

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await ErrorCodeAsync(response)).ShouldBe("transcription_failed");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LeakedPath);
    }

    [Test]
    public async Task Transcribe_MultipartWithoutBoundary_Returns400()
    {
        var content = new StringContent("garbage", System.Text.Encoding.UTF8, "multipart/form-data");

        var response = await _client.PostAsync("/v1/audio/transcriptions", content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("invalid_audio");
    }

    [Test]
    public async Task Transcribe_BodyOverLimit_Returns413()
    {
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(new byte[SttConstants.MaxRequestBodyBytes + 1]), "file", "audio.wav" },
        };

        using var kestrelFactory = new SttApiFactory();
        kestrelFactory.UseKestrel();
        using var client = kestrelFactory.CreateClient();
        client.DefaultRequestHeaders.ExpectContinue = true;

        var response = await client.PostAsync("/v1/audio/transcriptions", form);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await ErrorCodeAsync(response)).ShouldBe("payload_too_large");
    }

    [Test]
    public async Task Transcribe_AudioOverDurationLimit_Returns413AudioTooLong()
    {
        _factory.ModelStore.IsInstalled.Returns(true);
        var seconds = (int)SttConstants.MaxAudioSeconds + 1;
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(TestAudio.Pcm16Wav(new short[8000 * seconds], 8000, 1)), "file", "audio.wav" },
            { new StringContent("de"), "language" },
        };

        var response = await _client.PostAsync("/v1/audio/transcriptions", form);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await ErrorCodeAsync(response)).ShouldBe("audio_too_long");
        await _factory.Engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [Test]
    public async Task Transcribe_GateFull_Returns429WithRetryAfter()
    {
        _factory.ModelStore.IsInstalled.Returns(true);
        var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Engine.TranscribeAsync(Arg.Any<float[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                started.TrySetResult();
                return release.Task;
            });
        using var narrow = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TranscriptionGate>();
            services.AddSingleton(new TranscriptionGate(1, 0));
        }));
        using var client = narrow.CreateClient();

        var first = client.PostAsync("/v1/audio/transcriptions", AudioForm("de"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = await client.PostAsync("/v1/audio/transcriptions", AudioForm("de"));
        release.SetResult("done");
        var firstResponse = await first;

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await ErrorCodeAsync(second)).ShouldBe("busy");
        second.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(SttConstants.BusyRetryAfterSeconds));
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public void Kestrel_LimitsAreHardened()
    {
        var limits = _factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value.Limits;

        limits.MaxConcurrentConnections.ShouldBe(SttConstants.KestrelMaxConcurrentConnections);
        limits.RequestHeadersTimeout.ShouldBe(TimeSpan.FromSeconds(SttConstants.RequestHeadersTimeoutSeconds));
        limits.MinRequestBodyDataRate.ShouldNotBeNull();
        limits.MinRequestBodyDataRate!.BytesPerSecond.ShouldBe(SttConstants.MinRequestBodyBytesPerSecond);
        limits.MinRequestBodyDataRate.GracePeriod.ShouldBe(TimeSpan.FromSeconds(SttConstants.MinRequestBodyGraceSeconds));
    }

    private static MultipartFormDataContent AudioForm(string language, string model = "whisper-1")
    {
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 1), 16000, 1);
        return new MultipartFormDataContent
        {
            { new ByteArrayContent(wav), "file", "audio.wav" },
            { new StringContent(model), "model" },
            { new StringContent(language), "language" },
        };
    }

    private async Task<JsonElement> GetJsonAsync(string url) =>
        await _client.GetFromJsonAsync<JsonElement>(url);

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("error").GetProperty("code").GetString();
    }
}
