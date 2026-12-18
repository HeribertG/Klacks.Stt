// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttVersionTests
{
    private const string AdminKey = "admin-key-1";
    private const string AnnaKey = "anna-client-key";
    private const string VersionRoute = "/version";
    private readonly List<WebApplicationFactory<Program>> _derived = [];
    private SttApiFactory _factory = null!;
    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _derived.Clear();
        _factory = new SttApiFactory();
        _folder = Directory.CreateTempSubdirectory("stt-version-").FullName;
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

    [TestCase(AdminKey)]
    [TestCase(AnnaKey)]
    public async Task The_admin_key_and_a_client_key_read_the_version(string bearer)
    {
        using var client = Client(bearer);

        using var response = await client.GetAsync(VersionRoute);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["version"]);
        body.GetProperty("version").GetString().ShouldBe(ServiceVersion.Current);
    }

    [TestCase(null)]
    [TestCase("not-a-key")]
    public async Task The_version_needs_a_key_once_keys_are_configured(string? bearer)
    {
        using var client = Client(bearer);

        (await client.GetAsync(VersionRoute)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_client_key_may_not_post_to_the_version()
    {
        using var client = Client(AnnaKey);

        (await client.PostAsync(VersionRoute, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Without_any_key_the_version_is_open_like_every_route()
    {
        using var client = _factory.CreateClient();

        (await client.GetAsync(VersionRoute)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public void The_version_is_the_plain_project_version_without_a_commit_suffix()
    {
        var informational = typeof(SttOptions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        ServiceVersion.Current.ShouldMatch(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$");
        informational.ShouldStartWith(ServiceVersion.Current);
        ServiceVersion.Current.ShouldNotBe("1.0.0");
    }

    [TestCase("1.3.0", "1.3.0")]
    [TestCase("1.3.0+9eb3006abc", "1.3.0")]
    [TestCase("1.4.0-rc.1+9eb3006", "1.4.0-rc.1")]
    public void The_commit_suffix_is_stripped(string informational, string expected)
    {
        ServiceVersion.FromInformational(informational).ShouldBe(expected);
    }

    private HttpClient Client(string? bearer)
    {
        var derived = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stt:ApiKey", AdminKey);
            builder.UseSetting("Stt:ClientKeyFile", Path.Combine(_folder, "client-keys"));
        });
        _derived.Add(derived);
        var client = derived.CreateClient();
        if (bearer is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return client;
    }
}
