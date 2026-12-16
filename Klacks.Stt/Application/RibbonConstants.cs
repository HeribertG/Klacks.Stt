// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Model constants of the second speech-to-text model, Ribbon 1 by OpenWhispr: a fine-tuned Parakeet TDT 0.6B v3 with the same
/// languages, file names and runtime, but its own pinned archive. The archive address names a fixed revision of the repository.
/// </summary>
namespace Klacks.Stt.Application;

public static class RibbonConstants
{
    public const string ModelId = "ribbon-1-int8";
    public const string ModelArchiveUrl = "https://huggingface.co/OpenWhispr/ribbon-1/resolve/54e728bc1eaa755c71c825240fd751088f534d08/onnx/sherpa-onnx-ribbon-1-int8.tar.bz2";
    public const string ModelArchiveSha256 = "fddc7856f0d0bba14ce162963c0cb56001d0f1358c6fb56eb475161bf5e1c39c";
    public const long ModelArchiveBytes = 508_471_871;
    public const string ModelArchiveRootFolder = "sherpa-onnx-ribbon-1-int8";
    public const string DownloadFolder = ".download-ribbon";
}
