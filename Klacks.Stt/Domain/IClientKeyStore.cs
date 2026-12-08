// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Domain;

public interface IClientKeyStore
{
    bool IsConfigured { get; }

    bool Matches(byte[] presentedHash);
}
