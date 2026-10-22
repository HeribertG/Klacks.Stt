// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Builds the JSON error responses of the STT service in the shape { "error": { "code", "message" } }.
/// </summary>
namespace Klacks.Stt.Presentation;

public static class ErrorResults
{
    public static IResult Error(int statusCode, string code, string message) =>
        Results.Json(new ErrorResponse(new ErrorBody(code, message)), statusCode: statusCode);
}
