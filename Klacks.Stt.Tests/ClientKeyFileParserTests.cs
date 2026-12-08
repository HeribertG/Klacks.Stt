// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Stt.Application;

namespace Klacks.Stt.Tests;

[TestFixture]
public class ClientKeyFileParserTests
{
    private static string HashHex(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    [Test]
    public void Lines_with_a_name_and_a_hash_are_read_comments_and_blank_lines_are_skipped()
    {
        var text = $"# clients\n\nanna {HashHex("a-key")}\nbob   {HashHex("b-key").ToUpperInvariant()}\n";

        var result = ClientKeyFileParser.Parse(text);

        result.IsValid.ShouldBeTrue();
        result.Hashes.Count.ShouldBe(2);
        result.Hashes[0].ShouldBe(SHA256.HashData(Encoding.UTF8.GetBytes("a-key")));
    }

    [Test]
    public void Windows_line_endings_are_accepted()
    {
        var result = ClientKeyFileParser.Parse($"anna {HashHex("a-key")}\r\nbob {HashHex("b-key")}\r\n");

        result.IsValid.ShouldBeTrue();
        result.Hashes.Count.ShouldBe(2);
    }

    [TestCase("anna")]
    [TestCase("anna 1234")]
    [TestCase("Anna 0000000000000000000000000000000000000000000000000000000000000000")]
    [TestCase("anna 000000000000000000000000000000000000000000000000000000000000000g")]
    [TestCase("anna 0000000000000000000000000000000000000000000000000000000000000000 extra")]
    [TestCase("anna plaintext-key-by-mistake")]
    public void A_bad_line_makes_the_whole_file_invalid_and_names_only_its_number(string badLine)
    {
        var result = ClientKeyFileParser.Parse($"bob {HashHex("b")}\n{badLine}\n");

        result.IsValid.ShouldBeFalse();
        result.Hashes.ShouldBeEmpty();
        result.Problem.ShouldBe(string.Format(SttConstants.ClientKeyLineProblem, 2));
        result.Problem!.ShouldNotContain(badLine);
    }

    [Test]
    public void A_name_twice_makes_the_file_invalid()
    {
        var result = ClientKeyFileParser.Parse($"anna {HashHex("a")}\nanna {HashHex("b")}\n");

        result.IsValid.ShouldBeFalse();
    }

    [Test]
    public void The_same_hash_under_two_names_makes_the_file_invalid_and_names_the_second_line()
    {
        var result = ClientKeyFileParser.Parse($"anna {HashHex("shared")}\nbob {HashHex("shared").ToUpperInvariant()}\n");

        result.IsValid.ShouldBeFalse();
        result.Hashes.ShouldBeEmpty();
        result.Problem.ShouldBe(string.Format(SttConstants.ClientKeyLineProblem, 2));
    }

    [Test]
    public void An_empty_file_is_valid_and_has_no_client()
    {
        var result = ClientKeyFileParser.Parse(string.Empty);

        result.IsValid.ShouldBeTrue();
        result.Hashes.ShouldBeEmpty();
    }
}
