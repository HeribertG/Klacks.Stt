// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Stt.Application;

public enum SpeechStatus
{
    Ok,
    InvalidRequest,
    TextTooLong,
    UnknownVoice,
    UnsupportedLanguage,
    ModelNotInstalled,
}
