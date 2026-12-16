// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Domain;

public interface IRecognizerEngine
{
    Task<string> TranscribeAsync(float[] samples, string modelPath, CancellationToken cancellationToken);
}
