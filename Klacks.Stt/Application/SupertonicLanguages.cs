// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The 24 languages the Supertonic 3 model accepts (probed against the model; Maltese is rejected by it). A region
/// suffix (de-CH) is ignored. The language is mandatory: the model cannot guess it.
/// </summary>
namespace Klacks.Stt.Application;

public static class SupertonicLanguages
{
    private const char RegionSeparator = '-';

    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "bg", "cs", "da", "de", "el", "en", "es", "et", "fi", "fr", "hr", "hu",
        "it", "lt", "lv", "nl", "pl", "pt", "ro", "ru", "sk", "sl", "sv", "uk",
    };

    public static int Count => Supported.Count;

    public static bool TryNormalize(string? language, out string code)
    {
        code = string.Empty;
        if (string.IsNullOrWhiteSpace(language))
        {
            return false;
        }

        var baseLanguage = language.Trim().Split(RegionSeparator)[0].ToLowerInvariant();
        if (!Supported.Contains(baseLanguage))
        {
            return false;
        }

        code = baseLanguage;
        return true;
    }
}
