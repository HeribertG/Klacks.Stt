// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttClientKeyTests
{
    private const string AdminKey = "admin-key-1";
    private const string AnnaKey = "anna-client-key";
    private const string InstallRoute = "/v1/models/parakeet-tdt-0.6b-v3-int8";
    private readonly List<WebApplicationFactory<Program>> _derived = [];
    private SttApiFactory _factory = null!;
    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _derived.Clear();
        _factory = new SttApiFactory();
        _folder = Directory.CreateTempSubdirectory("stt-client-").FullName;
        File.WriteAllText(Path.Combine(_folder, "client-keys"),
            $"anna {Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(AnnaKey)))}\n");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var derived in _derived)
        {
            derived.Dispose();
        }

        _factory.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private HttpClient Client(string? adminKey, string? bearer) =>
        WithBearer(Derived(builder =>
        {
            builder.UseSetting("Stt:ApiKey", adminKey ?? string.Empty);
            builder.UseSetting("Stt:ClientKeyFile", Path.Combine(_folder, "client-keys"));
        }), bearer);

    private WebApplicationFactory<Program> Derived(Action<IWebHostBuilder> configure)
    {
        var derived = _factory.WithWebHostBuilder(configure);
        _derived.Add(derived);
        return derived;
    }

    private static HttpClient WithBearer(WebApplicationFactory<Program> factory, string? bearer)
    {
        var client = factory.CreateClient();
        if (bearer is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return client;
    }

    [Test]
    public async Task A_client_key_may_list_the_models()
    {
        using var client = Client(AdminKey, AnnaKey);

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_client_route_is_matched_regardless_of_case()
    {
        using var client = Client(AdminKey, AnnaKey);

        (await client.GetAsync("/V1/MODELS")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/VERSION")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_client_key_with_an_origin_header_is_refused_with_403()
    {
        using var client = Client(AdminKey, AnnaKey);
        client.DefaultRequestHeaders.Add("Origin", "https://evil.example");

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_client_key_with_the_basic_scheme_is_refused()
    {
        using var client = Client(AdminKey, null);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", AnnaKey);

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_client_key_passes_the_guard_for_transcription_and_speech()
    {
        using var client = Client(AdminKey, AnnaKey);

        (await client.PostAsync("/v1/audio/transcriptions", new StringContent(string.Empty))).StatusCode
            .ShouldNotBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/v1/audio/speech", new StringContent("{}", Encoding.UTF8, "application/json"))).StatusCode
            .ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_client_key_may_not_install_a_model()
    {
        using var client = Client(AdminKey, AnnaKey);

        var response = await client.PostAsync(InstallRoute, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await _factory.ModelStore.DidNotReceiveWithAnyArgs().InstallAsync(default);
    }

    [TestCase("/v1/models/")]
    [TestCase("/v1/models/x")]
    [TestCase("/v1/modelsx")]
    [TestCase("/v1/audio/transcriptions/x")]
    [TestCase("/version/")]
    [TestCase("/versionx")]
    [TestCase("/v1/version")]
    public async Task Client_routes_match_exactly_not_by_prefix(string path)
    {
        using var client = Client(AdminKey, AnnaKey);

        (await client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_client_key_may_not_use_a_client_route_with_another_method()
    {
        using var client = Client(AdminKey, AnnaKey);

        (await client.PostAsync("/v1/models", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_admin_key_still_opens_every_route()
    {
        using var client = Client(AdminKey, AdminKey);

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsync(InstallRoute, null)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.ModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_single_api_key_without_a_client_key_file_works_as_before()
    {
        var singleKey = Derived(builder => builder.UseSetting("Stt:ApiKey", AdminKey));
        using var admin = WithBearer(singleKey, AdminKey);
        using var anna = WithBearer(singleKey, AnnaKey);
        using var anonymous = WithBearer(singleKey, null);

        (await admin.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PostAsync(InstallRoute, null)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.ModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
        (await anna.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_unknown_key_is_refused_when_only_client_keys_are_configured()
    {
        using var client = Client(null, "not-a-client");

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Without_an_admin_key_nobody_installs_a_model_once_client_keys_exist()
    {
        using var client = Client(null, null);

        (await client.PostAsync(InstallRoute, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_missing_client_key_file_without_an_admin_key_opens_nothing()
    {
        File.Delete(Path.Combine(_folder, "client-keys"));
        using var client = Client(null, AnnaKey);

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Health_stays_open()
    {
        using var client = Client(AdminKey, null);

        (await client.GetAsync("/health")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public void A_missing_client_key_file_is_logged_at_start_before_any_request()
    {
        File.Delete(Path.Combine(_folder, "client-keys"));
        var provider = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stt:ApiKey", AdminKey);
            builder.UseSetting("Stt:ClientKeyFile", Path.Combine(_folder, "client-keys"));
            builder.ConfigureLogging(logging => logging.AddProvider(provider));
        });

        using var client = factory.CreateClient();

        provider.Messages.ShouldContain(m => m.Level == LogLevel.Error && m.Text == SttConstants.ClientKeyFileProblem);
    }

    [Test]
    public async Task Client_keys_without_an_admin_key_log_their_own_warning_and_no_key()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stt:ClientKeyFile", Path.Combine(_folder, "client-keys"));
            builder.ConfigureLogging(logging => logging.AddProvider(provider));
        });

        using var client = WithBearer(factory, AnnaKey);
        using var response = await client.GetAsync("/v1/models");

        provider.Messages.ShouldContain(m => m.Level == LogLevel.Warning && m.Text == SttConstants.ClientKeysWithoutAdminKeyWarning);
        provider.Messages.ShouldNotContain(m => m.Text == SttConstants.ApiKeyMissingWarning);
        provider.Messages.ShouldNotContain(m => m.Text.Contains(AnnaKey));
    }
}
