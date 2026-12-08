// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Stt.Application;
using Klacks.Stt.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Klacks.Stt.Tests;

[TestFixture]
public class ClientKeyStoreTests
{
    private string _folder = null!;
    private string _file = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("stt-keys-").FullName;
        _file = Path.Combine(_folder, "client-keys");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private ClientKeyStore Store(string? path) =>
        new(Options.Create(new SttOptions { ClientKeyFile = path ?? string.Empty }), NullLogger<ClientKeyStore>.Instance);

    private void Write(string text)
    {
        var temporary = _file + ".new";
        File.WriteAllText(temporary, text);
        File.Move(temporary, _file, overwrite: true);
        File.SetLastWriteTimeUtc(_file, DateTime.UtcNow.AddSeconds(Random.Shared.Next(1, 1000)));
    }

    [Test]
    public void Without_a_configured_file_no_client_is_known_and_the_store_is_off()
    {
        var store = Store(null);

        store.IsConfigured.ShouldBeFalse();
        store.Matches(Hash("x")).ShouldBeFalse();
    }

    [Test]
    public void A_listed_key_matches_and_a_revoked_key_stops_matching_without_a_new_store()
    {
        Write($"anna {Convert.ToHexStringLower(Hash("anna-key"))}\n");
        var store = Store(_file);
        store.Matches(Hash("anna-key")).ShouldBeTrue();
        store.Matches(Hash("other")).ShouldBeFalse();

        Write("# anna removed\n");

        store.Matches(Hash("anna-key")).ShouldBeFalse();
    }

    [Test]
    public void A_key_added_later_matches_without_a_new_store()
    {
        Write($"anna {Convert.ToHexStringLower(Hash("anna-key"))}\n");
        var store = Store(_file);
        store.Matches(Hash("bob-key")).ShouldBeFalse();

        Write($"anna {Convert.ToHexStringLower(Hash("anna-key"))}\nbob {Convert.ToHexStringLower(Hash("bob-key"))}\n");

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

        store.Matches(Hash("anna-key")).ShouldBeFalse();
    }

    [Test]
    public void A_file_locked_at_the_first_read_is_read_again_once_the_lock_is_gone()
    {
        Write($"anna {Convert.ToHexStringLower(Hash("anna-key"))}\n");
        var store = Store(_file);
        using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Matches(Hash("anna-key")).ShouldBeFalse();
        }

        store.Matches(Hash("anna-key")).ShouldBeTrue();
    }

    [Test]
    public void An_unusable_path_accepts_no_client_and_does_not_throw()
    {
        var store = Store("bad\0path");

        Should.NotThrow(() => store.Matches(Hash("anna-key"))).ShouldBeFalse();
    }

    [Test]
    public void An_invalid_file_is_logged_once_per_change_and_never_with_its_content()
    {
        const string PlainKeyByMistake = "anna-plaintext-key-by-mistake";
        var provider = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(provider));
        var store = new ClientKeyStore(
            Options.Create(new SttOptions { ClientKeyFile = _file }), factory.CreateLogger<ClientKeyStore>());
        Write($"anna {PlainKeyByMistake}\n");

        store.Matches(Hash(PlainKeyByMistake)).ShouldBeFalse();
        store.Matches(Hash(PlainKeyByMistake)).ShouldBeFalse();

        var errors = provider.Messages.Where(message => message.Level == LogLevel.Error).ToList();
        errors.Count.ShouldBe(1);
        errors[0].Text.ShouldBe(string.Format(SttConstants.ClientKeyLineProblem, 1));
        provider.Messages.ShouldAllBe(message => !message.Text.Contains(PlainKeyByMistake) && !message.Text.Contains("anna"));
    }
}
