// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Contract and model constants of the local Parakeet STT service: the model id the API and updater use, the pinned
/// sherpa-onnx model archive (URL, size, SHA-256), its file names, audio format and chunking limits.
/// </summary>
namespace Klacks.Stt.Application;

public static class SttConstants
{
    public const string ModelId = "parakeet-tdt-0.6b-v3-int8";
    public const string ModelArchiveUrl = "https://github.com/CogiArt/CogiArt.Atrium/releases/download/speech-model-parakeet-tdt-0.6b-v3-int8-r1/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2";
    public const string ModelArchiveSha256 = "c098d07fe4de3ae148d01ff52dcd789b7b4881434698e8649a7f8838c357fcc8";
    public const long ModelArchiveBytes = 487_638_082;
    public const string ModelArchiveRootFolder = "sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8";
    public const string EncoderFile = "encoder.int8.onnx";
    public const string DecoderFile = "decoder.int8.onnx";
    public const string JoinerFile = "joiner.int8.onnx";
    public const string TokensFile = "tokens.txt";
    public const string VocabularyFile = "bpe.vocab";
    public const string SherpaModelType = "nemo_transducer";
    public const string SherpaDecodingMethod = "greedy_search";
    public const int SampleRate = 16000;
    public const int FeatureDim = 80;
    public const double MaxChunkSeconds = 25.0;
    public const double MinChunkSeconds = 20.0;
    public const double EnergyWindowSeconds = 0.1;
    public const double MinTranscribableSeconds = 0.3;
    public const string ChunkJoinSeparator = " ";
    public const string ErrorUnsupportedLanguage = "unsupported_language";
    public const string ErrorModelNotInstalled = "model_not_installed";
    public const string ErrorUnknownModel = "unknown_model";
    public const string ErrorInvalidAudio = "invalid_audio";
    public const string ErrorDownloadFailed = "download_failed";
    public const string ErrorTranscriptionFailed = "transcription_failed";
    public const string ErrorPayloadTooLarge = "payload_too_large";
    public const string ErrorAudioTooLong = "audio_too_long";
    public const string ErrorBusy = "busy";
    public const string ErrorUnauthorized = "unauthorized";
    public const string ErrorForbiddenOrigin = "forbidden_origin";
    public const string BearerScheme = "Bearer";
    public const string BearerSchemeSeparator = " ";
    public const string ClientKeyLineProblem = "The client key file is invalid at line {0}; no client key is accepted until it is fixed.";
    public const string ClientKeyFileProblem = "The client key file cannot be read; no client key is accepted until it can.";
    public const int ClientKeyFileReloadIntervalSeconds = 1;
    public const string ProblemLogTemplate = "{Problem}";
    public const string ProblemWithErrorKindLogTemplate = "{Problem} ({ErrorKind})";
    public const string ApiKeyMissingWarning = "Stt:ApiKey is not set: every endpoint except /health accepts unauthenticated requests. Set Stt__ApiKey unless only trusted callers can reach this service.";
    public const string ClientKeysWithoutAdminKeyWarning = "Stt:ApiKey is not set: only the client keys of Stt:ClientKeyFile are accepted, and nobody can install a model. Set Stt__ApiKey to install models.";
    public const int MinWavSampleRate = 8000;
    public const int MaxWavSampleRate = 48000;
    public const int MaxWavChannels = 8;
    public const int MaxAudioSeconds = 600;
    public const int DefaultMaxConcurrentTranscriptions = 2;
    public const int MaxQueuedTranscriptions = 4;
    public const int BusyRetryAfterSeconds = 5;
    public const int KestrelMaxConcurrentConnections = 32;
    public const int RequestHeadersTimeoutSeconds = 15;
    public const int MinRequestBodyBytesPerSecond = 1024;
    public const int MinRequestBodyGraceSeconds = 5;
    public const string InvalidOptionsMessage = "Stt options are invalid: NumThreads, IdleUnloadSeconds, MaxConcurrentTranscriptions and MaxConcurrentSpeeches must be positive and ModelDirectory must be set.";
    public const string FormFieldFile = "file";
    public const string FormFieldLanguage = "language";
    public const string FormFieldModel = "model";
    public const string HttpClientName = "ModelDownload";
    public const string WindowsServiceName = "KlacksStt";
    public const int ModelDownloadTimeoutMinutes = 30;
    public const long MaxRequestBodyBytes = 25L * 1024 * 1024;
    public const string DownloadFolder = ".download";
    public const string ArchiveExtension = ".tar.bz2";
    public const string WorkFolderGuidFormat = "N";
    public const string ModelInstallFailedMessage = "Model installation failed.";
    public const int IdleCheckIntervalSeconds = 30;
    public const string ModelsRoute = "/v1/models";
    public const string ModelInstallRoute = "/v1/models/{**id}";
    public const string TranscriptionsRoute = "/v1/audio/transcriptions";
    public const string HealthRoute = "/health";
    public const string VersionRoute = "/version";
    public const char InformationalVersionMetadataSeparator = '+';
    public const int AdminKeyFileMaxBytes = 4096;
    public const string AdminKeyBothSetProblem = "Stt:ApiKey and Stt:ApiKeyFile are both set; set only one of them.";
    public const string AdminKeyFileMissingProblem = "The admin key file '{0}' (Stt:ApiKeyFile) does not exist.";
    public const string AdminKeyFileUnreadableProblem = "The admin key file '{0}' (Stt:ApiKeyFile) cannot be read ({1}).";
    public const string AdminKeyFileTooLargeProblem = "The admin key file '{0}' (Stt:ApiKeyFile) is larger than {1} bytes.";
    public const string AdminKeyFileTooOpenProblem = "The admin key file '{0}' (Stt:ApiKeyFile) is accessible to other users; allow only the service account (Linux: mode 0600 or 0400; Windows: no access for Everyone, Users, Authenticated Users, Interactive, Network, Guests or Anonymous).";
    public const string AdminKeyFileEmptyProblem = "The admin key file (Stt:ApiKeyFile) is empty.";
    public const string AdminKeyFileMalformedProblem = "The admin key in Stt:ApiKeyFile contains line breaks, control characters or surrounding spaces; only one trailing line break is allowed.";
}
