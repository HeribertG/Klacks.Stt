// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Domain;

public interface IRecognizerHandle : IDisposable
{
    string Decode(float[] samples);
}
