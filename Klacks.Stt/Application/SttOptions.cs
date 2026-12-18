// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Runtime configuration of the STT service (appsettings section "Stt", env Stt__*).
/// </summary>
/// <param name="ModelDirectory">Directory holding the extracted model folder</param>
/// <param name="NumThreads">ONNX intra-op threads; match the container CPU quota</param>
/// <param name="IdleUnloadSeconds">Unload the recognizer after this many seconds without a request</param>
/// <param name="ApiKey">Optional admin key; when set, every endpoint except GET /health requires "Authorization: Bearer key", and this key opens every route</param>
/// <param name="ApiKeyFile">Optional path of a file holding the admin key instead of ApiKey; read once at start, fail closed, never together with ApiKey</param>
/// <param name="ClientKeyFile">Optional path of the client key file ("name sha256-hex" per line); empty: no client keys</param>
/// <param name="MaxConcurrentTranscriptions">Transcriptions that may run at once; size it as cores / NumThreads</param>
/// <param name="MaxConcurrentSpeeches">Speech syntheses that may run at once; size it as cores / NumThreads</param>
namespace Klacks.Stt.Application;

public class SttOptions
{
    public const string SectionName = "Stt";

    public string ModelDirectory { get; set; } = "/models";

    public int NumThreads { get; set; } = 2;

    public int IdleUnloadSeconds { get; set; } = 300;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiKeyFile { get; set; } = string.Empty;

    public string ClientKeyFile { get; set; } = string.Empty;

    public int MaxConcurrentTranscriptions { get; set; } = SttConstants.DefaultMaxConcurrentTranscriptions;

    public int MaxConcurrentSpeeches { get; set; } = TtsConstants.DefaultMaxConcurrentSpeeches;

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    public bool IsValid() => NumThreads > 0 && IdleUnloadSeconds > 0 && MaxConcurrentTranscriptions > 0 && MaxConcurrentSpeeches > 0
        && !string.IsNullOrWhiteSpace(ModelDirectory);
}
