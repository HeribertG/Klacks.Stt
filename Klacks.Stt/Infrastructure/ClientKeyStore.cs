// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The client keys of a shared speech service, read from <see cref="SttOptions.ClientKeyFile"/> and read again when the file's last
/// write time or length changes, so a client is added or revoked without a restart. Holds only SHA-256 hashes. A missing, unreadable
/// or invalid file accepts no client (fail closed) and logs the problem once per change, never the content; a file that cannot be
/// read is tried again on the next request.
/// </summary>
/// <param name="options">Supplies the path of the client key file</param>
/// <param name="logger">Receives the problem of an unreadable or invalid file</param>
namespace Klacks.Stt.Infrastructure;

using System.Security.Cryptography;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;

public sealed class ClientKeyStore(IOptions<SttOptions> options, ILogger<ClientKeyStore> logger) : IClientKeyStore
{
    private readonly string _path = options.Value.ClientKeyFile;
    private readonly Lock _gate = new();
    private bool _loaded;
    private bool _readFailureLogged;
    private (DateTime WriteTime, long Length)? _stamp;
    private IReadOnlyList<byte[]> _hashes = [];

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
            try
            {
                var info = new FileInfo(_path);
                (DateTime, long)? stamp = info.Exists ? (info.LastWriteTimeUtc, info.Length) : null;
                if (_loaded && stamp == _stamp)
                {
                    return _hashes;
                }

                _hashes = Load(info.Exists);
                _stamp = stamp;
                _loaded = true;
                _readFailureLogged = false;
            }
            catch (Exception exception)
            {
                _hashes = [];
                _loaded = false;
                if (!_readFailureLogged)
                {
                    logger.LogError(SttConstants.ProblemWithErrorKindLogTemplate, SttConstants.ClientKeyFileProblem, exception.GetType().Name);
                    _readFailureLogged = true;
                }
            }

            return _hashes;
        }
    }

    private IReadOnlyList<byte[]> Load(bool exists)
    {
        if (!exists)
        {
            logger.LogError(SttConstants.ProblemLogTemplate, SttConstants.ClientKeyFileProblem);
            return [];
        }

        var result = ClientKeyFileParser.Parse(File.ReadAllText(_path));
        if (!result.IsValid)
        {
            logger.LogError(SttConstants.ProblemLogTemplate, result.Problem);
        }

        return result.Hashes;
    }
}
