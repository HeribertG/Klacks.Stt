// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pinned definitions of the two models the service can install: Parakeet (speech to text) and Supertonic 3
/// (text to speech).
/// </summary>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public static class ModelDefinitions
{
    public static readonly ModelDefinition Parakeet = new(
        SttConstants.ModelArchiveUrl,
        SttConstants.ModelArchiveSha256,
        SttConstants.ModelArchiveBytes,
        SttConstants.ModelArchiveRootFolder,
        [
            SttConstants.EncoderFile,
            SttConstants.DecoderFile,
            SttConstants.JoinerFile,
            SttConstants.TokensFile,
        ],
        SttConstants.DownloadFolder);

    public static readonly ModelDefinition Supertonic = new(
        TtsConstants.ModelArchiveUrl,
        TtsConstants.ModelArchiveSha256,
        TtsConstants.ModelArchiveBytes,
        TtsConstants.ModelArchiveRootFolder,
        [
            TtsConstants.DurationPredictorFile,
            TtsConstants.TextEncoderFile,
            TtsConstants.VectorEstimatorFile,
            TtsConstants.VocoderFile,
            TtsConstants.TtsJsonFile,
            TtsConstants.UnicodeIndexerFile,
            TtsConstants.VoiceStyleFile,
        ],
        TtsConstants.DownloadFolder);
}
