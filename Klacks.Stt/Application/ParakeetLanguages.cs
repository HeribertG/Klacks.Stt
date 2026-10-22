// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The 25 languages Parakeet TDT 0.6B v3 was trained on (model card). Requests without a language pass, because the
/// model detects the language itself; a region suffix (de-CH) is ignored.
/// </summary>
namespace Klacks.Stt.Application;

public static class ParakeetLanguages
{
    private const char RegionSeparator = '-';

    private static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        "bg", "cs", "da", "de", "el", "en", "es", "et", "fi", "fr", "hr", "hu", "it",
        "lt", "lv", "mt", "nl", "pl", "pt", "ro", "ru", "sk", "sl", "sv", "uk",
    };

    public static bool IsSupported(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return true;
        }

        var baseLanguage = language.Trim().Split(RegionSeparator)[0];
        return Supported.Contains(baseLanguage);
    }
}
