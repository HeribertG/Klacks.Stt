// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Tests;

[TestFixture]
public class SherpaTtsHandleTests
{
    [Test]
    public void Constructor_ModelFilesMissing_ThrowsFileNotFound()
    {
        var missing = Path.Combine(Path.GetTempPath(), "klacks-stt-tests", Guid.NewGuid().ToString("N"));

        Should.Throw<FileNotFoundException>(() => new SherpaTtsHandle(missing, 1));
    }
}
