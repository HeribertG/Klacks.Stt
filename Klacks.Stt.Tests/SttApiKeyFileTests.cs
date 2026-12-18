// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttApiKeyFileTests
{
    private const string FileKey = "admin-key-from-file-7f3a9c";
    private const string InstallRoute = "/v1/models/parakeet-tdt-0.6b-v3-int8";
    private const string UnreadableMarker = "<error-kind>";
    private readonly List<WebApplicationFactory<Program>> _derived = [];
    private SttApiFactory _factory = null!;
    private string _folder = null!;
    private string _keyFile = null!;

    [SetUp]
    public void SetUp()
    {
        _derived.Clear();
        _factory = new SttApiFactory();
        _folder = Directory.CreateTempSubdirectory("stt-admin-").FullName;
        _keyFile = Path.Combine(_folder, "stt-admin-key");
        WriteKeyFile(FileKey + "\n");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var derived in _derived)
        {
            derived.Dispose();
        }

        _factory.Dispose();
        if (OperatingSystem.IsWindows())
        {
            RemoveTestRules();
        }

        if (!OperatingSystem.IsWindows() && File.Exists(_keyFile))
        {
            File.SetUnixFileMode(_keyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task The_key_from_the_file_opens_the_admin_routes()
    {
        using var client = Client(FileKey, ("Stt:ApiKeyFile", _keyFile));

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsync(InstallRoute, null)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await _factory.ModelStore.Received(1).InstallAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_key_file_written_with_a_windows_line_break_works_too()
    {
        WriteKeyFile(FileKey + "\r\n");
        using var client = Client(FileKey, ("Stt:ApiKeyFile", _keyFile));

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(null)]
    [TestCase("not-the-file-key")]
    public async Task Without_the_file_key_the_service_stays_closed(string? bearer)
    {
        using var client = Client(bearer, ("Stt:ApiKeyFile", _keyFile));

        (await client.GetAsync("/v1/models")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync(InstallRoute, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public void Setting_both_the_key_and_the_key_file_fails_at_start()
    {
        var exception = StartFailure(("Stt:ApiKey", "config-key-123"), ("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldBe(SttConstants.AdminKeyBothSetProblem);
    }

    [Test]
    public void A_missing_key_file_fails_at_start()
    {
        File.Delete(_keyFile);

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldBe(string.Format(SttConstants.AdminKeyFileMissingProblem, _keyFile));
    }

    [Test]
    public void A_folder_instead_of_a_key_file_fails_at_start()
    {
        var exception = StartFailure(("Stt:ApiKeyFile", _folder));

        exception.Message.ShouldStartWith(string.Format(SttConstants.AdminKeyFileUnreadableProblem, _folder, UnreadableMarker).Split(UnreadableMarker)[0]);
    }

    [TestCase("")]
    [TestCase("\n")]
    [TestCase("   \r\n")]
    public void An_empty_key_file_fails_at_start(string content)
    {
        WriteKeyFile(content);

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldBe(SttConstants.AdminKeyFileEmptyProblem);
    }

    [Test]
    public void An_oversized_key_file_fails_at_start()
    {
        WriteKeyFile(new string('k', SttConstants.AdminKeyFileMaxBytes + 1));

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldBe(string.Format(SttConstants.AdminKeyFileTooLargeProblem, _keyFile, SttConstants.AdminKeyFileMaxBytes));
    }

    [TestCase(UnixFileMode.GroupRead)]
    [TestCase(UnixFileMode.OtherRead)]
    [TestCase(UnixFileMode.GroupRead | UnixFileMode.OtherRead)]
    [TestCase(UnixFileMode.OtherWrite)]
    [Platform("Linux,MacOsX")]
    [UnsupportedOSPlatform("windows")]
    public void A_key_file_open_to_group_or_others_fails_at_start_on_unix(UnixFileMode extra)
    {
        File.SetUnixFileMode(_keyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | extra);

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldBe(string.Format(SttConstants.AdminKeyFileTooOpenProblem, _keyFile));
    }

    [Test]
    [Platform("Linux,MacOsX")]
    [UnsupportedOSPlatform("windows")]
    public void An_unreadable_key_file_fails_at_start_on_unix()
    {
        if (Environment.UserName == "root")
        {
            Assert.Ignore("root reads every file.");
        }

        File.SetUnixFileMode(_keyFile, UnixFileMode.None);

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldStartWith(string.Format(SttConstants.AdminKeyFileUnreadableProblem, _keyFile, UnreadableMarker).Split(UnreadableMarker)[0]);
    }

    [TestCase(WellKnownSidType.BuiltinUsersSid)]
    [TestCase(WellKnownSidType.WorldSid)]
    [TestCase(WellKnownSidType.AuthenticatedUserSid)]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void A_key_file_readable_by_a_broad_group_fails_at_start_on_windows(WellKnownSidType group)
    {
        AddRule(new SecurityIdentifier(group, null), AccessControlType.Allow);

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldBe(string.Format(SttConstants.AdminKeyFileTooOpenProblem, _keyFile));
    }

    [Test]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void An_unreadable_key_file_fails_at_start_on_windows()
    {
        AddRule(WindowsIdentity.GetCurrent().User!, AccessControlType.Deny);

        var exception = StartFailure(("Stt:ApiKeyFile", _keyFile));

        exception.Message.ShouldStartWith(string.Format(SttConstants.AdminKeyFileUnreadableProblem, _keyFile, UnreadableMarker).Split(UnreadableMarker)[0]);
    }

    [Test]
    public async Task The_file_key_is_never_logged()
    {
        var provider = new CapturingLoggerProvider();
        var factory = Derived(builder =>
        {
            builder.UseSetting("Stt:ApiKeyFile", _keyFile);
            builder.ConfigureLogging(logging => logging.AddProvider(provider));
        });
        using var client = WithBearer(factory, "wrong-key");

        using var response = await client.GetAsync("/v1/models");

        provider.Messages.ShouldNotBeEmpty();
        provider.Messages.ShouldNotContain(m => m.Text.Contains(FileKey));
        provider.Messages.ShouldNotContain(m => m.Text == SttConstants.ApiKeyMissingWarning);
    }

    [Test]
    public void No_start_error_ever_contains_the_key()
    {
        var both = StartFailure(("Stt:ApiKey", "config-key-123"), ("Stt:ApiKeyFile", _keyFile));
        WriteKeyFile(FileKey + "\n\n");
        var malformed = StartFailure(("Stt:ApiKeyFile", _keyFile));

        both.ToString().ShouldNotContain("config-key-123");
        both.ToString().ShouldNotContain(FileKey);
        malformed.ToString().ShouldNotContain(FileKey);
    }

    private void WriteKeyFile(string content)
    {
        if (!OperatingSystem.IsWindows() && File.Exists(_keyFile))
        {
            File.SetUnixFileMode(_keyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.WriteAllText(_keyFile, content);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(_keyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    private HttpClient Client(string? bearer, params (string Key, string Value)[] settings) =>
        WithBearer(Derived(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        }), bearer);

    private AdminKeyFileException StartFailure(params (string Key, string Value)[] settings)
    {
        var failure = Should.Throw<Exception>(() =>
        {
            using var client = Client(null, settings);
        });

        for (Exception? current = failure; current is not null; current = current.InnerException)
        {
            if (current is AdminKeyFileException adminKeyFileException)
            {
                return adminKeyFileException;
            }
        }

        throw new AssertionException($"Expected an AdminKeyFileException, got: {failure}");
    }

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

    [SupportedOSPlatform("windows")]
    private void AddRule(SecurityIdentifier identity, AccessControlType type)
    {
        var file = new FileInfo(_keyFile);
        var security = file.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.Read, type));
        file.SetAccessControl(security);
    }

    [SupportedOSPlatform("windows")]
    private void RemoveTestRules()
    {
        if (!File.Exists(_keyFile))
        {
            return;
        }

        var file = new FileInfo(_keyFile);
        var security = file.GetAccessControl();
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, false, typeof(SecurityIdentifier)))
        {
            security.RemoveAccessRuleSpecific(rule);
        }

        file.SetAccessControl(security);
    }
}
