// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class SupertonicLanguagesTests
{
    [TestCase("bg")]
    [TestCase("cs")]
    [TestCase("da")]
    [TestCase("de")]
    [TestCase("el")]
    [TestCase("en")]
    [TestCase("es")]
    [TestCase("et")]
    [TestCase("fi")]
    [TestCase("fr")]
    [TestCase("hr")]
    [TestCase("hu")]
    [TestCase("it")]
    [TestCase("lt")]
    [TestCase("lv")]
    [TestCase("nl")]
    [TestCase("pl")]
    [TestCase("pt")]
    [TestCase("ro")]
    [TestCase("ru")]
    [TestCase("sk")]
    [TestCase("sl")]
    [TestCase("sv")]
    [TestCase("uk")]
    public void TryNormalize_SupportedLanguage_ReturnsCode(string language)
    {
        SupertonicLanguages.TryNormalize(language, out var code).ShouldBeTrue();
        code.ShouldBe(language);
    }

    [TestCase("mt")]
    [TestCase("ja")]
    [TestCase("xx")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void TryNormalize_UnsupportedOrMissing_ReturnsFalse(string? language)
    {
        SupertonicLanguages.TryNormalize(language, out _).ShouldBeFalse();
    }

    [TestCase("de-CH", "de")]
    [TestCase("DE", "de")]
    [TestCase(" fr-FR ", "fr")]
    public void TryNormalize_RegionOrCase_IsNormalized(string language, string expected)
    {
        SupertonicLanguages.TryNormalize(language, out var code).ShouldBeTrue();
        code.ShouldBe(expected);
    }

    [Test]
    public void Count_IsTwentyFour()
    {
        SupertonicLanguages.Count.ShouldBe(24);
    }
}
