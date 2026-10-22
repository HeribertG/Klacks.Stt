// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class ModelStoreTests
{
    private const string ArchiveUrl = "https://example.invalid/model.tar.bz2";
    private string _directory = null!;

    [SetUp]
    public void SetUp() =>
        _directory = Path.Combine(Path.GetTempPath(), "klacks-stt-tests", Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public async Task InstallAsync_ValidArchive_ExtractsAllFilesAndIsInstalled()
    {
        var archive = TestModelArchive.BuildValid();
        var (store, _) = CreateStore(archive, TestModelArchive.Sha256Hex(archive));

        await store.InstallAsync();

        store.IsInstalled.ShouldBeTrue();
        foreach (var file in TestModelArchive.ModelFiles)
        {
            File.Exists(Path.Combine(store.ModelPath, file)).ShouldBeTrue(file);
        }

        DownloadFolderEntries().ShouldBeEmpty();
    }

    [Test]
    public async Task InstallAsync_ChecksumMismatch_ThrowsAndLeavesNothingBehind()
    {
        var archive = TestModelArchive.BuildValid();
        var (store, _) = CreateStore(archive, new string('0', 64));

        var exception = await Should.ThrowAsync<ModelInstallException>(() => store.InstallAsync());

        exception.InnerException.ShouldBeOfType<InvalidDataException>().Message.ShouldContain("checksum mismatch");
        Directory.Exists(store.ModelPath).ShouldBeFalse();
        DownloadFolderEntries().ShouldBeEmpty();
    }

    [Test]
    public async Task InstallAsync_AlreadyInstalled_DoesNotDownload()
    {
        var archive = TestModelArchive.BuildValid();
        var (store, handler) = CreateStore(archive, TestModelArchive.Sha256Hex(archive));
        CreateModelFiles(store.ModelPath, TestModelArchive.ModelFiles);

        await store.InstallAsync();

        handler.CallCount.ShouldBe(0);
    }

    [Test]
    public void IsInstalled_MissingTokensFile_ReturnsFalse()
    {
        var (store, _) = CreateStore([], string.Empty);
        CreateModelFiles(store.ModelPath, TestModelArchive.ModelFiles.Where(f => f != SttConstants.TokensFile));

        store.IsInstalled.ShouldBeFalse();
    }

    [Test]
    public async Task InstallAsync_EntryEscapingTargetDirectory_Throws()
    {
        var archive = TestModelArchive.Build(["../../escaped.txt"]);
        var (store, _) = CreateStore(archive, TestModelArchive.Sha256Hex(archive));

        var exception = await Should.ThrowAsync<ModelInstallException>(() => store.InstallAsync());

        exception.InnerException.ShouldBeAssignableTo<IOException>();

        File.Exists(Path.Combine(_directory, "escaped.txt")).ShouldBeFalse();
        File.Exists(Path.Combine(Path.GetDirectoryName(_directory)!, "escaped.txt")).ShouldBeFalse();
        Directory.Exists(store.ModelPath).ShouldBeFalse();
        DownloadFolderEntries().ShouldBeEmpty();
    }

    [Test]
    public async Task InstallAsync_StaleDownloadLeftoversFromKilledInstall_AreRemoved()
    {
        var staleFolder = Path.Combine(_directory, SttConstants.DownloadFolder, "stale");
        Directory.CreateDirectory(staleFolder);
        var staleFile = Path.Combine(_directory, SttConstants.DownloadFolder, "stale.tar.bz2");
        File.WriteAllText(staleFile, "partial");
        var archive = TestModelArchive.BuildValid();
        var (store, _) = CreateStore(archive, TestModelArchive.Sha256Hex(archive));

        await store.InstallAsync();

        File.Exists(staleFile).ShouldBeFalse();
        Directory.Exists(staleFolder).ShouldBeFalse();
        store.IsInstalled.ShouldBeTrue();
    }

    [Test]
    public async Task InstallAsync_ArchiveLargerThanCap_ThrowsAndLeavesNothingBehind()
    {
        const long cap = 1024;
        var (store, _) = CreateStore(new byte[cap + 1], new string('0', 64), cap);

        var exception = await Should.ThrowAsync<ModelInstallException>(() => store.InstallAsync());

        exception.InnerException.ShouldBeOfType<InvalidDataException>().Message.ShouldContain("exceeds");
        Directory.Exists(store.ModelPath).ShouldBeFalse();
        DownloadFolderEntries().ShouldBeEmpty();
    }

    [Test]
    public async Task InstallAsync_ArchiveExactlyAtCap_Installs()
    {
        var archive = TestModelArchive.BuildValid();
        var (store, _) = CreateStore(archive, TestModelArchive.Sha256Hex(archive), archive.Length);

        await store.InstallAsync();

        store.IsInstalled.ShouldBeTrue();
    }

    [Test]
    public async Task InstallAsync_ServerError_ThrowsModelInstallException()
    {
        var (store, _) = CreateStore([], string.Empty, status: HttpStatusCode.InternalServerError);

        var exception = await Should.ThrowAsync<ModelInstallException>(() => store.InstallAsync());

        exception.InnerException.ShouldBeOfType<HttpRequestException>();
        exception.Message.ShouldBe(SttConstants.ModelInstallFailedMessage);
    }

    [Test]
    public async Task InstallAsync_DownloadTimeout_ThrowsModelInstallException()
    {
        var (store, _) = CreateStore([], string.Empty, failure: new TaskCanceledException("timeout"));

        var exception = await Should.ThrowAsync<ModelInstallException>(() => store.InstallAsync());

        exception.InnerException.ShouldBeOfType<TaskCanceledException>();
    }

    [Test]
    public async Task InstallAsync_CallerCancelled_PropagatesCancellation()
    {
        var (store, _) = CreateStore([], string.Empty, failure: new TaskCanceledException("cancelled"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => store.InstallAsync(cts.Token));
    }

    private (ModelStore Store, CountingHttpMessageHandler Handler) CreateStore(
        byte[] payload,
        string sha256,
        long maxArchiveBytes = SttConstants.ModelArchiveBytes,
        HttpStatusCode status = HttpStatusCode.OK,
        Exception? failure = null)
    {
        var handler = new CountingHttpMessageHandler(payload, status, failure);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(SttConstants.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var options = Options.Create(new SttOptions { ModelDirectory = _directory });
        var store = new ModelStore(factory, options, NullLogger<ModelStore>.Instance, ArchiveUrl, sha256, maxArchiveBytes);
        return (store, handler);
    }

    private static void CreateModelFiles(string path, IEnumerable<string> files)
    {
        Directory.CreateDirectory(path);
        foreach (var file in files)
        {
            File.WriteAllText(Path.Combine(path, file), "data");
        }
    }

    private string[] DownloadFolderEntries()
    {
        var folder = Path.Combine(_directory, SttConstants.DownloadFolder);
        return Directory.Exists(folder) ? Directory.GetFileSystemEntries(folder) : [];
    }
}
