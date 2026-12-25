// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Downloads a pinned model archive (Parakeet, Ribbon or Supertonic), verifies its SHA-256, extracts it atomically into the model
/// directory and reports whether all model files are present. One installation runs at a time per model.
/// </summary>
/// <param name="httpClientFactory">Provides the HTTP client used for the archive download</param>
/// <param name="options">Supplies the model directory</param>
/// <param name="logger">Logs download, verification and extraction</param>
/// <param name="archiveUrl">Parakeet archive location; defaults to the pinned constant, overridable for tests</param>
/// <param name="archiveSha256">Expected Parakeet archive hash; defaults to the pinned constant, overridable for tests</param>
/// <param name="maxArchiveBytes">Maximum accepted Parakeet archive size; defaults to the pinned size, overridable for tests</param>
/// <param name="definition">Model to manage; the other constructors manage Parakeet</param>
namespace Klacks.Stt.Infrastructure;

using System.Formats.Tar;
using System.Security.Cryptography;
using ICSharpCode.SharpZipLib;
using ICSharpCode.SharpZipLib.BZip2;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;

public class ModelStore : IModelStore, IRibbonModelStore, ISpeechModelStore
{
    private const int CopyBufferSize = 81920;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SttOptions _options;
    private readonly ILogger<ModelStore> _logger;
    private readonly ModelDefinition _definition;
    private readonly SemaphoreSlim _installLock = new(1, 1);

    public ModelStore(IHttpClientFactory httpClientFactory, IOptions<SttOptions> options, ILogger<ModelStore> logger)
        : this(httpClientFactory, options, logger, ModelDefinitions.Parakeet)
    {
    }

    internal ModelStore(
        IHttpClientFactory httpClientFactory,
        IOptions<SttOptions> options,
        ILogger<ModelStore> logger,
        string archiveUrl,
        string archiveSha256,
        long maxArchiveBytes)
        : this(
            httpClientFactory,
            options,
            logger,
            ModelDefinitions.Parakeet with { ArchiveUrl = archiveUrl, ArchiveSha256 = archiveSha256, ArchiveBytes = maxArchiveBytes })
    {
    }

    internal ModelStore(
        IHttpClientFactory httpClientFactory,
        IOptions<SttOptions> options,
        ILogger<ModelStore> logger,
        ModelDefinition definition)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
        _definition = definition;
    }

    public string ModelPath => Path.Combine(_options.ModelDirectory, _definition.RootFolder);

    public bool IsInstalled => _definition.RequiredFiles.All(file => File.Exists(Path.Combine(ModelPath, file)));

    public bool IsCurrent => IsInstalled && (_definition.CurrentFile is null || File.Exists(Path.Combine(ModelPath, _definition.CurrentFile)));

    public async Task InstallAsync(CancellationToken cancellationToken = default)
    {
        if (IsCurrent)
        {
            return;
        }

        await _installLock.WaitAsync(cancellationToken);
        try
        {
            if (IsCurrent)
            {
                return;
            }

            await DownloadVerifyAndExtractAsync(cancellationToken);
        }
        catch (Exception exception) when (IsInstallFailure(exception, cancellationToken))
        {
            _logger.LogError(exception, "Model installation failed");
            throw new ModelInstallException(SttConstants.ModelInstallFailedMessage, exception);
        }
        finally
        {
            _installLock.Release();
        }
    }

    private async Task DownloadVerifyAndExtractAsync(CancellationToken cancellationToken)
    {
        var workRoot = Path.Combine(_options.ModelDirectory, _definition.WorkFolder);
        DeleteDirectoryQuietly(workRoot);
        var token = Guid.NewGuid().ToString(SttConstants.WorkFolderGuidFormat);
        var archivePath = Path.Combine(workRoot, token + SttConstants.ArchiveExtension);
        var extractPath = Path.Combine(workRoot, token);
        Directory.CreateDirectory(extractPath);

        try
        {
            await DownloadAsync(archivePath, cancellationToken);
            await ExtractAsync(archivePath, extractPath, cancellationToken);
            MoveIntoPlace(extractPath);
            _logger.LogInformation("Model installed at {ModelPath}", ModelPath);
        }
        finally
        {
            DeleteQuietly(archivePath);
            DeleteDirectoryQuietly(extractPath);
        }
    }

    private async Task DownloadAsync(string archivePath, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Downloading model archive from {Url}", _definition.ArchiveUrl);
        using var client = _httpClientFactory.CreateClient(SttConstants.HttpClientName);
        using var response = await client.GetAsync(_definition.ArchiveUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var target = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, CopyBufferSize, useAsync: true))
        {
            var buffer = new byte[CopyBufferSize];
            long total = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                total += read;
                if (total > _definition.ArchiveBytes)
                {
                    throw new InvalidDataException("Model archive exceeds the expected size");
                }

                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
        }

        var actual = Convert.ToHexString(hash.GetHashAndReset());
        if (!string.Equals(actual, _definition.ArchiveSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Model archive checksum mismatch");
        }
    }

    private static async Task ExtractAsync(string archivePath, string extractPath, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, CopyBufferSize, useAsync: true);
        await using var decompressed = new BZip2InputStream(file);
        await TarFile.ExtractToDirectoryAsync(decompressed, extractPath, overwriteFiles: true, cancellationToken);
    }

    private void MoveIntoPlace(string extractPath)
    {
        var extractedModel = Path.Combine(extractPath, _definition.RootFolder);
        if (!Directory.Exists(extractedModel))
        {
            throw new InvalidDataException("Model archive does not contain the expected model folder");
        }

        DeleteDirectoryQuietly(ModelPath);
        Directory.Move(extractedModel, ModelPath);
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void DeleteDirectoryQuietly(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool IsInstallFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException or SharpZipBaseException
        || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested);
}
