// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The client keys of a shared speech service, read from <see cref="SttOptions.ClientKeyFile"/> when the store is created and
/// again at most once per <see cref="SttConstants.ClientKeyFileReloadIntervalSeconds"/>; the hashes are replaced only when the
/// content of the file differs, so a client is added, swapped or revoked without a restart. Holds only SHA-256 hashes. A missing,
/// unreadable or invalid file accepts no client (fail closed) and logs the problem once per change, never the content.
/// </summary>
/// <param name="options">Supplies the path of the client key file</param>
/// <param name="logger">Receives the problem of a missing, unreadable or invalid file</param>
/// <param name="timeProvider">Clock that limits how often the file is read</param>
namespace Klacks.Stt.Infrastructure;

using System.Security.Cryptography;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;

public sealed class ClientKeyStore : IClientKeyStore
{
    private static readonly TimeSpan ReloadInterval = TimeSpan.FromSeconds(SttConstants.ClientKeyFileReloadIntervalSeconds);
    private readonly string _path;
    private readonly ILogger<ClientKeyStore> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _gate = new();
    private long? _lastCheck;
    private bool _hasSnapshot;
    private string? _lastContent;
    private string? _lastFailure;
    private IReadOnlyList<byte[]> _hashes = [];

    public ClientKeyStore(IOptions<SttOptions> options, ILogger<ClientKeyStore> logger)
        : this(options, logger, TimeProvider.System)
    {
    }

    internal ClientKeyStore(IOptions<SttOptions> options, ILogger<ClientKeyStore> logger, TimeProvider timeProvider)
    {
        _path = options.Value.ClientKeyFile;
        _logger = logger;
        _timeProvider = timeProvider;
        Current();
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_path);

    public bool Matches(byte[] presentedHash)
    {
        var matched = false;
        foreach (var hash in Current())
        {
            matched |= CryptographicOperations.FixedTimeEquals(hash, presentedHash);
        }

        return matched;
    }

    private IReadOnlyList<byte[]> Current()
    {
        if (!IsConfigured)
        {
            return [];
        }

        lock (_gate)
        {
            var now = _timeProvider.GetTimestamp();
            if (_lastCheck is null || _timeProvider.GetElapsedTime(_lastCheck.Value, now) >= ReloadInterval)
            {
                _lastCheck = now;
                Refresh();
            }

            return _hashes;
        }
    }

    private void Refresh()
    {
        string? content = null;
        string? failure = null;
        try
        {
            content = File.Exists(_path) ? File.ReadAllText(_path) : null;
        }
        catch (Exception exception)
        {
            failure = exception.GetType().Name;
        }

        if (_hasSnapshot && string.Equals(content, _lastContent, StringComparison.Ordinal)
            && string.Equals(failure, _lastFailure, StringComparison.Ordinal))
        {
            return;
        }

        _hashes = [];
        _hasSnapshot = true;
        _lastContent = content;
        _lastFailure = failure;
        _hashes = Parse(content, failure);
    }

    private IReadOnlyList<byte[]> Parse(string? content, string? failure)
    {
        if (failure is not null)
        {
            _logger.LogError(SttConstants.ProblemWithErrorKindLogTemplate, SttConstants.ClientKeyFileProblem, failure);
            return [];
        }

        if (content is null)
        {
            _logger.LogError(SttConstants.ProblemLogTemplate, SttConstants.ClientKeyFileProblem);
            return [];
        }

        var result = ClientKeyFileParser.Parse(content);
        if (!result.IsValid)
        {
            _logger.LogError(SttConstants.ProblemLogTemplate, result.Problem);
        }

        return result.Hashes;
    }
}
