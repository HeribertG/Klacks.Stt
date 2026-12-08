// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Stt.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttSlotOptionsTests
{
    [Test]
    public void The_defaults_are_the_former_constants()
    {
        var options = new SttOptions();

        options.MaxConcurrentTranscriptions.ShouldBe(SttConstants.DefaultMaxConcurrentTranscriptions);
        options.MaxConcurrentSpeeches.ShouldBe(TtsConstants.DefaultMaxConcurrentSpeeches);
    }

    [TestCase(0, 2)]
    [TestCase(2, 0)]
    public void A_slot_count_below_one_is_invalid(int transcriptions, int speeches) =>
        new SttOptions { MaxConcurrentTranscriptions = transcriptions, MaxConcurrentSpeeches = speeches }.IsValid().ShouldBeFalse();

    [Test]
    public async Task The_configured_slot_counts_reach_the_gates()
    {
        using var factory = new SttApiFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Stt:MaxConcurrentTranscriptions", "1");
            builder.UseSetting("Stt:MaxConcurrentSpeeches", "1");
        });
        using var cancellation = new CancellationTokenSource();
        var transcriptions = factory.Services.GetRequiredService<TranscriptionGate>();
        var speeches = factory.Services.GetRequiredService<SpeechGate>();

        using var firstTranscription = await transcriptions.TryEnterAsync(cancellation.Token);
        using var firstSpeech = await speeches.TryEnterAsync(cancellation.Token);
        var secondTranscription = transcriptions.TryEnterAsync(cancellation.Token);
        var secondSpeech = speeches.TryEnterAsync(cancellation.Token);

        secondTranscription.IsCompleted.ShouldBeFalse();
        secondSpeech.IsCompleted.ShouldBeFalse();
        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(secondTranscription);
        await Should.ThrowAsync<OperationCanceledException>(secondSpeech);
    }
}
