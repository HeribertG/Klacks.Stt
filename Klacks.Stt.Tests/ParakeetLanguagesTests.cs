// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class ParakeetLanguagesTests
{
    [TestCase("de")] [TestCase("DE")] [TestCase("de-CH")] [TestCase("pt-BR")] [TestCase("uk")]
    public void IsSupported_CoveredLanguage_ReturnsTrue(string language) =>
        ParakeetLanguages.IsSupported(language).ShouldBeTrue();

    [TestCase("ja")] [TestCase("zh")] [TestCase("ar")] [TestCase("nb")] [TestCase("no")] [TestCase("he")]
    public void IsSupported_UncoveredLanguage_ReturnsFalse(string language) =>
        ParakeetLanguages.IsSupported(language).ShouldBeFalse();

    [TestCase(null)] [TestCase("")] [TestCase("  ")]
    public void IsSupported_NoLanguage_ReturnsTrue(string? language) =>
        ParakeetLanguages.IsSupported(language).ShouldBeTrue();
}
