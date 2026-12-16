// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttSecurityTests
{
    private const string ApiKey = "s3cret-key";
    private const string UnknownHost = "evil.example";
    private const string Origin = "https://evil.example";

    private SttApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SttApiFactory();

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public async Task ApiKeySet_NoAuthorizationHeader_Returns401WithoutTouchingTheModel()
    {
        using var client = ClientWithKey(ApiKey);

        var response = await client.PostAsync("/v1/audio/transcriptions", AudioForm());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ErrorCodeAsync(response)).ShouldBe("unauthorized");
        response.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer");
        _ = _factory.ModelStore.DidNotReceive().IsInstalled;
        await _factory.Engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [TestCase("wrong-key")]
    [TestCase("s3cret-ke")]
    [TestCase("s3cret-key-and-more")]
    public async Task ApiKeySet_WrongBearer_Returns401(string token)
    {
        using var client = ClientWithKey(ApiKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/v1/models");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ApiKeySet_WrongScheme_Returns401()
    {
        using var client = ClientWithKey(ApiKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", ApiKey);

        var response = await client.GetAsync("/v1/models");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("Bearer")]
    [TestCase("bearer")]
    public async Task ApiKeySet_CorrectBearer_Passes(string scheme)
    {
        using var client = ClientWithKey(ApiKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(scheme, ApiKey);

        var response = await client.GetAsync("/v1/models");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task ApiKeySet_HealthNeedsNoAuthorization()
    {
        using var client = ClientWithKey(ApiKey);

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task ApiKeySet_ModelInstallWithoutAuthorization_Returns401()
    {
        using var client = ClientWithKey(ApiKey);

        var response = await client.PostAsync($"/v1/models/{SttConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await _factory.ModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task ApiKeyEmptyOrWhitespace_NoAuthorizationRequired(string key)
    {
        using var client = ClientWithKey(key);

        var response = await client.GetAsync("/v1/models");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task OriginHeader_Returns403_EvenWithCorrectKey()
    {
        using var client = ClientWithKey(ApiKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
        client.DefaultRequestHeaders.Add("Origin", Origin);

        var response = await client.GetAsync("/v1/models");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorCodeAsync(response)).ShouldBe("forbidden_origin");
    }

    [Test]
    public async Task OriginHeader_WithoutApiKey_Returns403ForHealthToo()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", Origin);

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorCodeAsync(response)).ShouldBe("forbidden_origin");
    }

    [Test]
    public async Task OriginHeader_OnTranscription_NeverReachesTheEngine()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", Origin);

        var response = await client.PostAsync("/v1/audio/transcriptions", AudioForm());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await _factory.Engine.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default);
    }

    [Test]
    public async Task UnknownHostHeader_IsRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Host = UnknownHost;

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ConfiguredHostHeader_IsAccepted()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Host = "klacks-stt:8000";

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AllowedHostsOverride_AcceptsTheConfiguredHost()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("AllowedHosts", UnknownHost));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Host = UnknownHost;

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public void ApiKeyEmpty_LogsWarningAtStartup()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(provider)));

        using var client = factory.CreateClient();

        provider.Messages.ShouldContain(m => m.Level == LogLevel.Warning && m.Text.Contains("Stt:ApiKey"));
    }

    [Test]
    public void ApiKeySet_DoesNotLogWarningOrTheKey()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stt:ApiKey", ApiKey);
            builder.ConfigureLogging(logging => logging.AddProvider(provider));
        });

        using var client = factory.CreateClient();

        provider.Messages.ShouldNotContain(m => m.Text.Contains("Stt:ApiKey"));
        provider.Messages.ShouldNotContain(m => m.Text.Contains(ApiKey));
    }

    private HttpClient ClientWithKey(string key) =>
        _factory.WithWebHostBuilder(builder => builder.UseSetting("Stt:ApiKey", key)).CreateClient();

    private static MultipartFormDataContent AudioForm()
    {
        var wav = TestAudio.Pcm16Wav(TestAudio.Sine(16000, 1), 16000, 1);
        return new MultipartFormDataContent
        {
            { new ByteArrayContent(wav), "file", "audio.wav" },
            { new StringContent("de"), "language" },
        };
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("error").GetProperty("code").GetString();
    }
}
