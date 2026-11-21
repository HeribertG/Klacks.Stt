// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class SentenceSplitterTests
{
    private const int MaxChars = TtsConstants.MaxChunkChars;

    [Test]
    public void Split_ShortText_ReturnsOneChunk()
    {
        var chunks = SentenceSplitter.Split("Guten Morgen. Der Plan ist fertig.");

        chunks.ShouldBe(["Guten Morgen. Der Plan ist fertig."]);
    }

    [Test]
    public void Split_ManySentences_PacksUpToLimitAtSentenceBoundaries()
    {
        var sentence = new string('a', 150) + ".";
        var text = string.Join(' ', Enumerable.Repeat(sentence, 5));

        var chunks = SentenceSplitter.Split(text);

        chunks.Count.ShouldBe(3);
        chunks.ShouldAllBe(c => c.Length <= MaxChars);
        chunks.ShouldAllBe(c => c.EndsWith('.'));
        chunks.Sum(c => c.Count(ch => ch == 'a')).ShouldBe(750);
    }

    [Test]
    public void Split_LongSentenceWithSpaces_BreaksAtWhitespaceWithoutLosingWords()
    {
        var words = Enumerable.Range(0, 200).Select(i => "wort" + i).ToArray();
        var text = string.Join(' ', words) + ".";

        var chunks = SentenceSplitter.Split(text);

        chunks.Count.ShouldBeGreaterThan(1);
        chunks.ShouldAllBe(c => c.Length <= MaxChars);
        string.Join(' ', chunks).ShouldBe(text);
    }

    [Test]
    public void Split_LongSentenceWithComma_PrefersClauseBoundary()
    {
        var first = new string('a', 300) + ",";
        var second = new string('b', 300) + ".";

        var chunks = SentenceSplitter.Split(first + " " + second);

        chunks.ShouldBe([first, second]);
    }

    [Test]
    public void Split_NoWhitespaceAtAll_HardCutsAtLimit()
    {
        var text = new string('x', MaxChars * 2 + 10);

        var chunks = SentenceSplitter.Split(text);

        chunks.Count.ShouldBe(3);
        chunks.ShouldAllBe(c => c.Length <= MaxChars);
        string.Concat(chunks).ShouldBe(text);
    }

    [Test]
    public void Split_HardCutNeverSplitsASurrogatePair()
    {
        var text = string.Concat(Enumerable.Repeat("\U0001D49C", MaxChars));

        var chunks = SentenceSplitter.Split(text);

        chunks.ShouldAllBe(c => c.Length <= MaxChars);
        chunks.All(c => !char.IsHighSurrogate(c[^1]) && !char.IsLowSurrogate(c[0])).ShouldBeTrue();
        string.Concat(chunks).ShouldBe(text);
    }

    [Test]
    public void Split_Newlines_AreSentenceBoundaries()
    {
        var chunks = SentenceSplitter.Split("Erste Zeile\nZweite Zeile");

        chunks.ShouldBe(["Erste Zeile Zweite Zeile"]);
    }

    [Test]
    public void Split_NewlineBetweenLongSentences_StartsANewChunk()
    {
        var first = new string('a', 300);
        var second = new string('b', 300);

        var chunks = SentenceSplitter.Split(first + "\n" + second);

        chunks.ShouldBe([first, second]);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("... !!! ???")]
    public void Split_NothingSpeakable_ReturnsEmpty(string text)
    {
        SentenceSplitter.Split(text).ShouldBeEmpty();
    }

    [Test]
    public void Split_PunctuationOnlySentenceBetweenWords_IsKeptInsideTheChunk()
    {
        var chunks = SentenceSplitter.Split("Hallo. ... Welt.");

        chunks.ShouldBe(["Hallo. ... Welt."]);
    }
}
