// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SupertonicModelStoreTests
{
    private const string SpeechUrl = "https://example.invalid/speech.tar.bz2";
    private const string TranscriptionUrl = "https://example.invalid/transcription.tar.bz2";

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
    public void Definition_MatchesThePinnedContract()
    {
        var definition = ModelDefinitions.Supertonic;

        definition.ArchiveUrl.ShouldBe("https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/sherpa-onnx-supertonic-3-tts-int8-2026-05-11.tar.bz2");
        definition.ArchiveBytes.ShouldBe(128_774_318L);
        definition.ArchiveSha256.ShouldBe("82fa96f91c4ef8abaae3a14a3f4153facf88bed821d1f7331cec2700f432c427");
        definition.RootFolder.ShouldBe("sherpa-onnx-supertonic-3-tts-int8-2026-05-11");
        definition.RequiredFiles.ShouldBe(
        [
            "duration_predictor.int8.onnx",
            "text_encoder.int8.onnx",
            "vector_estimator.int8.onnx",
            "vocoder.int8.onnx",
            "tts.json",
            "unicode_indexer.bin",
            "voice.bin",
        ]);
        definition.WorkFolder.ShouldNotBe(ModelDefinitions.Parakeet.WorkFolder);
    }

    [Test]
    public void Definitions_HaveTheirOwnFolders()
    {
        ModelDefinition[] all = [ModelDefinitions.Parakeet, ModelDefinitions.Ribbon, ModelDefinitions.Supertonic];

        all.Select(definition => definition.RootFolder).ShouldBeUnique();
        all.Select(definition => definition.WorkFolder).ShouldBeUnique();
    }

    [Test]
    public async Task InstallAsync_ValidArchive_InstallsIntoTheSupertonicFolder()
    {
        var archive = ValidSupertonicArchive();
        var store = CreateStore(archive, TestModelArchive.Sha256Hex(archive));

        await store.InstallAsync();

        store.IsInstalled.ShouldBeTrue();
        store.ModelPath.ShouldBe(Path.Combine(_directory, ModelDefinitions.Supertonic.RootFolder));
        foreach (var file in ModelDefinitions.Supertonic.RequiredFiles)
        {
            File.Exists(Path.Combine(store.ModelPath, file)).ShouldBeTrue(file);
        }
    }

    [Test]
    public async Task InstallAsync_ChecksumMismatch_ThrowsAndLeavesNothingBehind()
    {
        var archive = ValidSupertonicArchive();
        var store = CreateStore(archive, new string('0', 64));

        var exception = await Should.ThrowAsync<ModelInstallException>(() => store.InstallAsync());

        exception.InnerException.ShouldBeOfType<InvalidDataException>().Message.ShouldContain("checksum mismatch");
        Directory.Exists(store.ModelPath).ShouldBeFalse();
        Directory.Exists(Path.Combine(_directory, ModelDefinitions.Supertonic.WorkFolder)).ShouldBeTrue();
        Directory.GetFileSystemEntries(Path.Combine(_directory, ModelDefinitions.Supertonic.WorkFolder)).ShouldBeEmpty();
    }

    [Test]
    public async Task IsInstalled_ParakeetFilesOnly_IsFalseForTheSupertonicStore()
    {
        var store = CreateStore([], string.Empty);
        var parakeetFolder = Path.Combine(_directory, ModelDefinitions.Parakeet.RootFolder);
        Directory.CreateDirectory(parakeetFolder);
        foreach (var file in ModelDefinitions.Parakeet.RequiredFiles)
        {
            await File.WriteAllTextAsync(Path.Combine(parakeetFolder, file), "data");
        }

        store.IsInstalled.ShouldBeFalse();
    }

    [Test]
    public async Task InstallAsync_OlderParakeetWithoutVocabulary_StaysUsableAndIsReplaced()
    {
        var archive = TestModelArchive.BuildValid();
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(SttConstants.HttpClientName).Returns(_ => new HttpClient(new CountingHttpMessageHandler(archive)));
        var store = new ModelStore(
            factory,
            Options.Create(new SttOptions { ModelDirectory = _directory }),
            NullLogger<ModelStore>.Instance,
            TranscriptionUrl,
            TestModelArchive.Sha256Hex(archive),
            archive.Length);
        Directory.CreateDirectory(store.ModelPath);
        foreach (var file in ModelDefinitions.Parakeet.RequiredFiles)
        {
            await File.WriteAllTextAsync(Path.Combine(store.ModelPath, file), "old");
        }

        store.IsInstalled.ShouldBeTrue();
        store.IsCurrent.ShouldBeFalse();
        await store.InstallAsync();

        store.IsCurrent.ShouldBeTrue();
        (await File.ReadAllTextAsync(Path.Combine(store.ModelPath, SttConstants.EncoderFile))).ShouldBe("data");
    }

    [Test]
    public async Task InstallAsync_BothModelsConcurrently_DoNotWipeEachOther()
    {
        var parakeetArchive = TestModelArchive.BuildValid();
        var speechArchive = ValidSupertonicArchive();
        var handler = new RoutingHttpMessageHandler(url => url == SpeechUrl ? speechArchive : parakeetArchive);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(SttConstants.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var options = Options.Create(new SttOptions { ModelDirectory = _directory });
        var parakeet = new ModelStore(factory, options, NullLogger<ModelStore>.Instance, TranscriptionUrl, TestModelArchive.Sha256Hex(parakeetArchive), parakeetArchive.Length);
        var speech = new ModelStore(
            factory,
            options,
            NullLogger<ModelStore>.Instance,
            ModelDefinitions.Supertonic with
            {
                ArchiveUrl = SpeechUrl,
                ArchiveSha256 = TestModelArchive.Sha256Hex(speechArchive),
                ArchiveBytes = speechArchive.Length,
            });

        await Task.WhenAll(parakeet.InstallAsync(), speech.InstallAsync());

        parakeet.IsInstalled.ShouldBeTrue();
        speech.IsInstalled.ShouldBeTrue();
    }

    private static byte[] ValidSupertonicArchive() =>
        TestModelArchive.Build(ModelDefinitions.Supertonic.RequiredFiles.Select(f => $"{ModelDefinitions.Supertonic.RootFolder}/{f}"));

    private ModelStore CreateStore(byte[] payload, string sha256)
    {
        var handler = new CountingHttpMessageHandler(payload);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(SttConstants.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        var options = Options.Create(new SttOptions { ModelDirectory = _directory });
        return new ModelStore(
            factory,
            options,
            NullLogger<ModelStore>.Instance,
            ModelDefinitions.Supertonic with { ArchiveUrl = SpeechUrl, ArchiveSha256 = sha256, ArchiveBytes = Math.Max(payload.Length, 1024) });
    }
}
