// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
[Category("Model")]
[Explicit("Needs the extracted Supertonic model; set KLACKS_STT_TTS_MODEL_DIR to the folder that contains the model folder")]
public class SherpaSupertonicEngineSmokeTests
{
    private const string ModelDirectoryVariable = "KLACKS_STT_TTS_MODEL_DIR";
    private const string DefaultModelDirectory = @"C:\Users\hgasp\AppData\Local\Temp\claude\3e108ac279257c59\cea320f2-1012-45af-bbf0-1ebd12f32721\scratchpad\tts\models";
    private const double BytesPerMegabyte = 1024d * 1024d;
    private const int MinPlausibleSeconds = 5;
    private const int SamplesPerByte = 2;
    private const int WavHeaderSize = 44;
    private const int MinPeakAmplitude = 1000;
    private const string GermanSentence =
        "Guten Morgen, der Dienstplan für nächste Woche ist fertig. Bitte prüfe die Nachtdienste von Frau Meier und melde dich, falls Änderungen nötig sind. Am Freitag fehlt noch eine Person im Frühdienst der Station.";

    [Test]
    public async Task Synthesize_GermanSentence_ProducesPlausibleSpeechAndReportsMemory()
    {
        var modelDirectory = Environment.GetEnvironmentVariable(ModelDirectoryVariable) ?? DefaultModelDirectory;
        var modelPath = Path.Combine(modelDirectory, ModelDefinitions.Supertonic.RootFolder);
        if (!Directory.Exists(modelPath))
        {
            Assert.Ignore($"Supertonic model folder not found: {modelPath}");
        }

        var modelStore = Substitute.For<ISpeechModelStore>();
        modelStore.ModelPath.Returns(modelPath);
        modelStore.IsInstalled.Returns(true);
        var options = Options.Create(new SttOptions { ModelDirectory = modelDirectory });
        using var engine = new SherpaSupertonicEngine(modelStore, options, NullLogger<SherpaSupertonicEngine>.Instance);
        var service = new SpeechService(engine, modelStore);
        var process = Process.GetCurrentProcess();
        var before = process.WorkingSet64 / BytesPerMegabyte;
        var request = new SpeechRequest { Input = GermanSentence, Voice = "supertonic:F1", Language = "de", Speed = 1.0 };

        var first = Stopwatch.StartNew();
        var outcome = await service.SynthesizeAsync(request, CancellationToken.None);
        first.Stop();
        var second = Stopwatch.StartNew();
        await service.SynthesizeAsync(request, CancellationToken.None);
        second.Stop();

        process.Refresh();
        var peak = process.PeakWorkingSet64 / BytesPerMegabyte;
        var sampleRate = BinaryPrimitives.ReadInt32LittleEndian(outcome.Wav.AsSpan(24));
        var seconds = (outcome.Wav.Length - WavHeaderSize) / (double)SamplesPerByte / sampleRate;
        TestContext.Out.WriteLine($"chars={GermanSentence.Length} audio={seconds:F1}s rate={sampleRate} first(load+synth)={first.Elapsed.TotalSeconds:F1}s second(synth)={second.Elapsed.TotalSeconds:F1}s");
        TestContext.Out.WriteLine($"workingSetBefore={before:F0}MB peakWorkingSet={peak:F0}MB");
        outcome.Status.ShouldBe(SpeechStatus.Ok);
        sampleRate.ShouldBe(44100);
        PeakAmplitude(outcome.Wav).ShouldBeGreaterThan(MinPeakAmplitude);
        seconds.ShouldBeGreaterThan(MinPlausibleSeconds);
    }

    private static int PeakAmplitude(byte[] wav)
    {
        var peak = 0;
        for (var offset = WavHeaderSize; offset + 1 < wav.Length; offset += SamplesPerByte)
        {
            peak = Math.Max(peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(offset))));
        }

        return peak;
    }
}
