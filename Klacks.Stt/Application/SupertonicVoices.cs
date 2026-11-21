// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Maps the public voice ids supertonic:F1 to supertonic:F5 and supertonic:M1 to supertonic:M5 to the ten speaker ids of
/// the model (female 0 to 4, male 5 to 9).
/// </summary>
namespace Klacks.Stt.Application;

public static class SupertonicVoices
{
    private static readonly Dictionary<string, int> SpeakerIds = Build();

    public static bool TryGetSpeakerId(string? voice, out int speakerId)
    {
        speakerId = 0;
        return voice is not null && SpeakerIds.TryGetValue(voice, out speakerId);
    }

    private static Dictionary<string, int> Build()
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < TtsConstants.VoicesPerGender; index++)
        {
            var number = index + 1;
            map[$"{TtsConstants.VoiceIdPrefix}{TtsConstants.FemaleVoiceCode}{number}"] = index;
            map[$"{TtsConstants.VoiceIdPrefix}{TtsConstants.MaleVoiceCode}{number}"] = TtsConstants.VoicesPerGender + index;
        }

        return map;
    }
}
