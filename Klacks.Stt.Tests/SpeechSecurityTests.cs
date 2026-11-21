// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SpeechSecurityTests
{
    private const string ApiKey = "s3cret-key";
    private const string Origin = "https://evil.example";
    private const string Route = "/v1/audio/speech";

    private SttApiFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new SttApiFactory();
        _factory.SpeechModelStore.IsInstalled.Returns(true);
        _factory.SpeechEngine.SynthesizeAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(new SpeechAudio(new float[100], 44100));
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public async Task ApiKeySet_NoAuthorizationHeader_Returns401WithoutTouchingTheEngine()
    {
        using var client = ClientWithKey(ApiKey);

        var response = await client.PostAsJsonAsync(Route, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ErrorCodeAsync(response)).ShouldBe("unauthorized");
        _ = _factory.SpeechModelStore.DidNotReceive().IsInstalled;
        await _factory.SpeechEngine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    [Test]
    public async Task ApiKeySet_WrongBearer_Returns401()
    {
        using var client = ClientWithKey(ApiKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-key");

        var response = await client.PostAsJsonAsync(Route, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ApiKeySet_CorrectBearer_Passes()
    {
        using var client = ClientWithKey(ApiKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);

        var response = await client.PostAsJsonAsync(Route, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task ApiKeySet_ModelInstallOfSupertonicWithoutAuthorization_Returns401()
    {
        using var client = ClientWithKey(ApiKey);

        var response = await client.PostAsync($"/v1/models/{TtsConstants.ModelId}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await _factory.SpeechModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [Test]
    public async Task OriginHeader_Returns403_NeverReachesTheEngine()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", Origin);

        var response = await client.PostAsJsonAsync(Route, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorCodeAsync(response)).ShouldBe("forbidden_origin");
        await _factory.SpeechEngine.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default, default!, default);
    }

    private static object Body() => new { input = "Hallo.", voice = "supertonic:F1", language = "de" };

    private HttpClient ClientWithKey(string key) =>
        _factory.WithWebHostBuilder(builder => builder.UseSetting("Stt:ApiKey", key)).CreateClient();

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("error").GetProperty("code").GetString();
    }
}
