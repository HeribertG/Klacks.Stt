// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Contract and model constants of the local text-to-speech part of the service: the Supertonic 3 model id and its
/// pinned sherpa-onnx archive (URL, size, SHA-256), file names, voice naming, generation parameters and request limits.
/// </summary>
namespace Klacks.Stt.Application;

public static class TtsConstants
{
    public const string ModelId = "supertonic-3-int8";
    public const string ModelArchiveUrl = "https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/sherpa-onnx-supertonic-3-tts-int8-2026-05-11.tar.bz2";
    public const string ModelArchiveSha256 = "82fa96f91c4ef8abaae3a14a3f4153facf88bed821d1f7331cec2700f432c427";
    public const long ModelArchiveBytes = 128_774_318;
    public const string ModelArchiveRootFolder = "sherpa-onnx-supertonic-3-tts-int8-2026-05-11";
    public const string DurationPredictorFile = "duration_predictor.int8.onnx";
    public const string TextEncoderFile = "text_encoder.int8.onnx";
    public const string VectorEstimatorFile = "vector_estimator.int8.onnx";
    public const string VocoderFile = "vocoder.int8.onnx";
    public const string TtsJsonFile = "tts.json";
    public const string UnicodeIndexerFile = "unicode_indexer.bin";
    public const string VoiceStyleFile = "voice.bin";
    public const string DownloadFolder = ".download-tts";
    public const string SpeechRoute = "/v1/audio/speech";
    public const string WavMediaType = "audio/wav";
    public const string VoiceIdPrefix = "supertonic:";
    public const char FemaleVoiceCode = 'F';
    public const char MaleVoiceCode = 'M';
    public const int VoicesPerGender = 5;
    public const string LanguageExtraKey = "lang";
    public const int NumSteps = 8;
    public const int MaxChunkChars = 400;
    public const int MaxInputChars = 4_000;
    public const int ChunkSilenceMilliseconds = 150;
    public const int MillisecondsPerSecond = 1000;
    public const double MinSpeed = 0.5;
    public const double MaxSpeed = 2.0;
    public const double DefaultSpeed = 1.0;
    public const long MaxRequestBodyBytes = 256L * 1024;
    public const int DefaultMaxConcurrentSpeeches = 2;
    public const int MaxQueuedSpeeches = 4;
    public const string ErrorInvalidRequest = "invalid_request";
    public const string ErrorUnknownVoice = "unknown_voice";
    public const string ErrorTextTooLong = "text_too_long";
    public const string ErrorSynthesisFailed = "synthesis_failed";
    public const string SynthesisFailedMessage = "Speech synthesis failed.";
    public const string ModelLoadFailedMessage = "The speech model could not be loaded.";
}
