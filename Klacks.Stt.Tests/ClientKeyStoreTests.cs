// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Stt.Application;
using Klacks.Stt.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Klacks.Stt.Tests;

[TestFixture]
public class ClientKeyStoreTests
{
    private static readonly DateTime FixedWriteTime = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan ReloadInterval = TimeSpan.FromSeconds(SttConstants.ClientKeyFileReloadIntervalSeconds);
    private string _folder = null!;
    private string _file = null!;
    private FakeTimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("stt-keys-").FullName;
        _file = Path.Combine(_folder, "client-keys");
        _time = new FakeTimeProvider();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private static string Line(string name, string key) => $"{name} {Convert.ToHexStringLower(Hash(key))}\n";

    private ClientKeyStore Store(string? path, ILogger<ClientKeyStore>? logger = null) =>
        new(Options.Create(new SttOptions { ClientKeyFile = path ?? string.Empty }), logger ?? NullLogger<ClientKeyStore>.Instance, _time);

    private void Write(string text)
    {
        var temporary = _file + ".new";
        File.WriteAllText(temporary, text);
        File.SetLastWriteTimeUtc(temporary, FixedWriteTime);
        File.Move(temporary, _file, overwrite: true);
    }

    [Test]
    public void Without_a_configured_file_no_client_is_known_and_the_store_is_off()
    {
        var store = Store(null);

        store.IsConfigured.ShouldBeFalse();
        store.Matches(Hash("x")).ShouldBeFalse();
    }

    [Test]
    public void A_listed_key_matches_and_a_revocation_is_effective_after_the_interval()
    {
        Write(Line("anna", "anna-key"));
        var store = Store(_file);
        store.Matches(Hash("anna-key")).ShouldBeTrue();
        store.Matches(Hash("other")).ShouldBeFalse();

        Write("# anna removed\n");
        _time.Advance(ReloadInterval);

        store.Matches(Hash("anna-key")).ShouldBeFalse();
    }

    [Test]
    public void A_revocation_into_an_invalid_file_stays_effective_even_when_logging_the_problem_fails()
    {
        Write(Line("anna", "anna-key"));
        var store = Store(_file, new ThrowingOnErrorLogger());
        store.Matches(Hash("anna-key")).ShouldBeTrue();

        Write("not a valid line\n");
        _time.Advance(ReloadInterval);
        Should.Throw<InvalidOperationException>(() => store.Matches(Hash("anna-key")));
        _time.Advance(ReloadInterval);

        store.Matches(Hash("anna-key")).ShouldBeFalse();
    }

    [Test]
    public void The_file_is_read_at_most_once_per_interval()
    {
        Write(Line("anna", "anna-key"));
        var store = Store(_file);

        Write("# anna removed\n");
        _time.Advance(ReloadInterval - TimeSpan.FromTicks(1));

        store.Matches(Hash("anna-key")).ShouldBeTrue();
    }

    [Test]
    public void A_key_swap_of_the_same_length_with_the_same_write_time_is_picked_up_within_the_interval()
    {
        Write(Line("anna", "old-key-1"));
        var store = Store(_file);
        store.Matches(Hash("old-key-1")).ShouldBeTrue();
        var lengthBefore = new FileInfo(_file).Length;

        Write(Line("anna", "new-key-1"));
        new FileInfo(_file).Length.ShouldBe(lengthBefore);
        File.GetLastWriteTimeUtc(_file).ShouldBe(FixedWriteTime);
        _time.Advance(ReloadInterval);

        store.Matches(Hash("new-key-1")).ShouldBeTrue();
        store.Matches(Hash("old-key-1")).ShouldBeFalse();
    }

    [Test]
    public void A_key_added_later_matches_without_a_new_store()
    {
        Write(Line("anna", "anna-key"));
        var store = Store(_file);
        store.Matches(Hash("bob-key")).ShouldBeFalse();

        Write(Line("anna", "anna-key") + Line("bob", "bob-key"));
        _time.Advance(ReloadInterval);

        store.Matches(Hash("bob-key")).ShouldBeTrue();
        store.Matches(Hash("anna-key")).ShouldBeTrue();
    }

    [Test]
    public void A_missing_or_invalid_file_accepts_no_client()
    {
        var store = Store(_file);
        store.IsConfigured.ShouldBeTrue();
        store.Matches(Hash("anna-key")).ShouldBeFalse();

        Write("anna not-a-hash\n");
        _time.Advance(ReloadInterval);

        store.Matches(Hash("anna-key")).ShouldBeFalse();
    }

    [Test]
    public void A_file_locked_at_the_first_read_is_read_again_after_the_interval()
    {
        Write(Line("anna", "anna-key"));
        ClientKeyStore store;
        using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store = Store(_file);
            store.Matches(Hash("anna-key")).ShouldBeFalse();
        }

        _time.Advance(ReloadInterval);

        store.Matches(Hash("anna-key")).ShouldBeTrue();
    }

    [Test]
    public void An_unusable_path_accepts_no_client_and_does_not_throw()
    {
        var store = Store("bad\0path");

        Should.NotThrow(() => store.Matches(Hash("anna-key"))).ShouldBeFalse();
    }

    [Test]
    public void A_configured_file_is_read_when_the_store_is_created()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(provider));

        _ = Store(_file, factory.CreateLogger<ClientKeyStore>());

        provider.Messages.ShouldContain(message => message.Level == LogLevel.Error && message.Text == SttConstants.ClientKeyFileProblem);
    }

    [Test]
    public void An_invalid_file_is_logged_once_per_change_and_never_with_its_content()
    {
        const string PlainKeyByMistake = "anna-plaintext-key-by-mistake";
        var provider = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(provider));
        Write($"anna {PlainKeyByMistake}\n");
        var store = Store(_file, factory.CreateLogger<ClientKeyStore>());

        store.Matches(Hash(PlainKeyByMistake)).ShouldBeFalse();
        _time.Advance(ReloadInterval);
        store.Matches(Hash(PlainKeyByMistake)).ShouldBeFalse();

        var errors = provider.Messages.Where(message => message.Level == LogLevel.Error).ToList();
        errors.Count.ShouldBe(1);
        errors[0].Text.ShouldBe(string.Format(SttConstants.ClientKeyLineProblem, 1));
        provider.Messages.ShouldAllBe(message => !message.Text.Contains(PlainKeyByMistake) && !message.Text.Contains("anna"));
    }
}
