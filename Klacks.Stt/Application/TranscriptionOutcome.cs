// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Application;

public record TranscriptionOutcome(TranscriptionStatus Status, string Text);
