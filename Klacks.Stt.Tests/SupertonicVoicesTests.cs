// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class SupertonicVoicesTests
{
    [TestCase("supertonic:F1", 0)]
    [TestCase("supertonic:F2", 1)]
    [TestCase("supertonic:F3", 2)]
    [TestCase("supertonic:F4", 3)]
    [TestCase("supertonic:F5", 4)]
    [TestCase("supertonic:M1", 5)]
    [TestCase("supertonic:M2", 6)]
    [TestCase("supertonic:M3", 7)]
    [TestCase("supertonic:M4", 8)]
    [TestCase("supertonic:M5", 9)]
    public void TryGetSpeakerId_KnownVoice_ReturnsSid(string voice, int expected)
    {
        SupertonicVoices.TryGetSpeakerId(voice, out var sid).ShouldBeTrue();
        sid.ShouldBe(expected);
    }

    [TestCase("supertonic:F6")]
    [TestCase("supertonic:X1")]
    [TestCase("F1")]
    [TestCase("piper:de")]
    [TestCase("")]
    [TestCase(null)]
    public void TryGetSpeakerId_UnknownVoice_ReturnsFalse(string? voice)
    {
        SupertonicVoices.TryGetSpeakerId(voice, out _).ShouldBeFalse();
    }
}
