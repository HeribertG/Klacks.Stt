// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pinned definitions of the models the service can install: Parakeet and Ribbon 1 (speech to text) and Supertonic 3
/// (text to speech). The vocabulary file of Parakeet is not read by the engine; it marks the archive of 2026-12-14. An older and
/// less accurate copy without it stays usable, so an update never stops the recognition, and the next installation replaces it.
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
        SttConstants.DownloadFolder,
        SttConstants.VocabularyFile);

    public static readonly ModelDefinition Ribbon = new(
        RibbonConstants.ModelArchiveUrl,
        RibbonConstants.ModelArchiveSha256,
        RibbonConstants.ModelArchiveBytes,
        RibbonConstants.ModelArchiveRootFolder,
        Parakeet.RequiredFiles,
        RibbonConstants.DownloadFolder);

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
