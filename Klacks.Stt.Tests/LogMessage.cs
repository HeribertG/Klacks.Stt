// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Stt.Tests;

public record LogMessage(LogLevel Level, string Text);
