// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Options;

namespace Klacks.Stt.Tests;

public sealed class DisposalProbeOptionsValidator : IValidateOptions<SttOptions>, IDisposable
{
    public bool IsDisposed { get; private set; }

    public ValidateOptionsResult Validate(string? name, SttOptions options) => ValidateOptionsResult.Success;

    public void Dispose() => IsDisposed = true;
}
