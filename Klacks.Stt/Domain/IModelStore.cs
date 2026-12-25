// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Domain;

public interface IModelStore
{
    bool IsInstalled { get; }

    bool IsCurrent { get; }

    string ModelPath { get; }

    Task InstallAsync(CancellationToken cancellationToken = default);
}
