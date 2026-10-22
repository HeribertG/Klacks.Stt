// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
[Category("Model")]
[Explicit("Needs the extracted Parakeet model; set KLACKS_STT_MODEL_DIR to the folder that contains the model folder")]
public class SherpaParakeetEngineSmokeTests
{
    private const string ModelDirectoryVariable = "KLACKS_STT_MODEL_DIR";
    private const string DefaultModelDirectory = @"C:\Users\hgasp\AppData\Local\Temp\claude\C--SourceCode\2330893d-84f3-4354-b0f1-0cb8edbe69e0\scratchpad\parakeet-spike\extract";
    private const string SampleWavPath = @"C:\SourceCode\Klacks.E2ETest\TestAssets\voice-question-de.wav";
    private const string ExpectedWord = "Mitarbeiter";

    [Test]
    public async Task Transcribe_GermanQuestion_ContainsMitarbeiter()
    {
        var modelDirectory = Environment.GetEnvironmentVariable(ModelDirectoryVariable) ?? DefaultModelDirectory;
        var modelStore = Substitute.For<IModelStore>();
        modelStore.ModelPath.Returns(Path.Combine(modelDirectory, SttConstants.ModelArchiveRootFolder));
        modelStore.IsInstalled.Returns(true);
        var options = Options.Create(new SttOptions { ModelDirectory = modelDirectory });
        using var engine = new SherpaParakeetEngine(modelStore, options, NullLogger<SherpaParakeetEngine>.Instance);
        var service = new TranscriptionService(engine, modelStore);

        var outcome = await service.TranscribeAsync(File.ReadAllBytes(SampleWavPath), "de", CancellationToken.None);

        TestContext.Out.WriteLine(outcome.Text);
        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldContain(ExpectedWord, Case.Insensitive);
    }
}
