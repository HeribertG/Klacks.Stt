// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class AdminKeyFileContentTests
{
    private const string Key = "admin-file-key-0123456789";

    [TestCase(Key)]
    [TestCase(Key + "\n")]
    [TestCase(Key + "\r\n")]
    public void A_single_trailing_line_break_is_removed(string content)
    {
        AdminKeyFileContent.ToKey(content).ShouldBe(Key);
    }

    [TestCase("")]
    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("   ")]
    [TestCase("  \n")]
    public void Empty_content_is_refused(string content)
    {
        var exception = Should.Throw<AdminKeyFileException>(() => AdminKeyFileContent.ToKey(content));

        exception.Message.ShouldBe(SttConstants.AdminKeyFileEmptyProblem);
    }

    [TestCase(Key + "\n\n")]
    [TestCase(Key + "\r\n\r\n")]
    [TestCase(" " + Key)]
    [TestCase(Key + " ")]
    [TestCase(Key + "\t")]
    [TestCase("admin\nkey")]
    [TestCase("admin\u0000key")]
    public void Line_breaks_control_characters_and_surrounding_spaces_are_refused_without_echoing_the_key(string content)
    {
        var exception = Should.Throw<AdminKeyFileException>(() => AdminKeyFileContent.ToKey(content));

        exception.Message.ShouldBe(SttConstants.AdminKeyFileMalformedProblem);
        exception.Message.ShouldNotContain("admin-file-key");
    }
}
