// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Stt.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Klacks.Stt.Tests;

/// <summary>
/// Test logger that throws on every error entry, to prove the client key store stays fail closed when logging fails.
/// </summary>
public sealed class ThrowingOnErrorLogger : ILogger<ClientKeyStore>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (logLevel >= LogLevel.Error)
        {
            throw new InvalidOperationException("logger failed");
        }
    }
}
