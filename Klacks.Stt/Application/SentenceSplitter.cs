// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Splits text into chunks of at most the maximum chunk length for synthesis: at sentence ends and line breaks first,
/// sentences are packed greedily into chunks, an over-long sentence is cut at a clause mark, then at whitespace, and as a
/// last resort at the limit (never inside a surrogate pair). Chunks without any letter or digit are dropped.
/// </summary>
namespace Klacks.Stt.Application;

using System.Text;

public static class SentenceSplitter
{
    private const string SentenceEnds = ".!?…";
    private static readonly char[] ClauseMarks = [',', ';', ':'];
    private const char ChunkJoin = ' ';

    public static IReadOnlyList<string> Split(string text)
    {
        var chunks = new List<string>();
        var current = new StringBuilder();
        foreach (var sentence in SplitSentences(text))
        {
            foreach (var piece in BreakLong(sentence))
            {
                if (current.Length > 0 && current.Length + 1 + piece.Length > TtsConstants.MaxChunkChars)
                {
                    AddIfSpeakable(chunks, current);
                }

                if (current.Length > 0)
                {
                    current.Append(ChunkJoin);
                }

                current.Append(piece);
            }
        }

        AddIfSpeakable(chunks, current);
        return chunks;
    }

    private static void AddIfSpeakable(List<string> chunks, StringBuilder current)
    {
        var chunk = current.ToString();
        current.Clear();
        if (chunk.EnumerateRunes().Any(Rune.IsLetterOrDigit))
        {
            chunks.Add(chunk);
        }
    }

    private static IEnumerable<string> SplitSentences(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (!EndsSentence(text, i))
            {
                continue;
            }

            var sentence = text[start..(i + 1)].Trim();
            if (sentence.Length > 0)
            {
                yield return sentence;
            }

            start = i + 1;
        }

        var rest = text[start..].Trim();
        if (rest.Length > 0)
        {
            yield return rest;
        }
    }

    private static bool EndsSentence(string text, int index)
    {
        var c = text[index];
        if (c is '\n' or '\r')
        {
            return true;
        }

        return SentenceEnds.Contains(c) && (index + 1 == text.Length || char.IsWhiteSpace(text[index + 1]));
    }

    private static IEnumerable<string> BreakLong(string sentence)
    {
        var rest = sentence;
        while (rest.Length > TtsConstants.MaxChunkChars)
        {
            var cut = FindCut(rest);
            yield return rest[..cut].TrimEnd();
            rest = rest[cut..].TrimStart();
        }

        if (rest.Length > 0)
        {
            yield return rest;
        }
    }

    private static int FindCut(string text)
    {
        var window = text[..TtsConstants.MaxChunkChars];
        var clause = window.LastIndexOfAny(ClauseMarks);
        if (clause >= TtsConstants.MaxChunkChars / 2)
        {
            return clause + 1;
        }

        for (var i = TtsConstants.MaxChunkChars; i > 0; i--)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                return i;
            }
        }

        return char.IsHighSurrogate(text[TtsConstants.MaxChunkChars - 1])
            ? TtsConstants.MaxChunkChars - 1
            : TtsConstants.MaxChunkChars;
    }
}
