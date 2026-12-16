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

    [TestCase(SttConstants.ModelId)]
    [TestCase(RibbonConstants.ModelId)]
    public async Task Transcribe_GermanQuestion_ContainsMitarbeiter(string model)
    {
        var modelDirectory = Environment.GetEnvironmentVariable(ModelDirectoryVariable) ?? DefaultModelDirectory;
        var modelStore = Substitute.For<IModelStore>();
        modelStore.ModelPath.Returns(Path.Combine(modelDirectory, SttConstants.ModelArchiveRootFolder));
        modelStore.IsInstalled.Returns(true);
        var ribbonStore = Substitute.For<IRibbonModelStore>();
        ribbonStore.ModelPath.Returns(Path.Combine(modelDirectory, RibbonConstants.ModelArchiveRootFolder));
        ribbonStore.IsInstalled.Returns(Directory.Exists(ribbonStore.ModelPath));
        if (model == RibbonConstants.ModelId && !ribbonStore.IsInstalled)
        {
            Assert.Ignore("The Ribbon model folder is absent.");
        }

        var options = Options.Create(new SttOptions { ModelDirectory = modelDirectory });
        using var engine = new SherpaParakeetEngine(options, NullLogger<SherpaParakeetEngine>.Instance);
        var service = new TranscriptionService(engine, modelStore, ribbonStore);

        var outcome = await service.TranscribeAsync(File.ReadAllBytes(SampleWavPath), "de", model, CancellationToken.None);

        TestContext.Out.WriteLine(outcome.Text);
        outcome.Status.ShouldBe(TranscriptionStatus.Ok);
        outcome.Text.ShouldContain(ExpectedWord, Case.Insensitive);
    }
}
