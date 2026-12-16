// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pinned definitions of the models the service can install: Parakeet and Ribbon 1 (speech to text) and Supertonic 3
/// (text to speech). The vocabulary file of the recognition models is not read by the engine; it is required because only the
/// Parakeet archive republished on 2026-12-14 has it, so an older and less accurate copy counts as not installed and is replaced.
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
            SttConstants.VocabularyFile,
        ],
        SttConstants.DownloadFolder);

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
