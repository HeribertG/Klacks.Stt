// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Maps POST /v1/audio/speech: reads the JSON body, takes a slot of the speech gate and returns one WAV file. Errors are
/// returned as { "error": { "code", "message" } }.
/// </summary>
namespace Klacks.Stt.Presentation;

using System.Globalization;
using System.Text.Json;
using Klacks.Stt.Application;
using Microsoft.AspNetCore.Mvc;
using static Klacks.Stt.Presentation.ErrorResults;

public static class SpeechEndpoints
{
    public static void MapSpeechEndpoints(this WebApplication app) =>
        app.MapPost(TtsConstants.SpeechRoute, SynthesizeAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(TtsConstants.MaxRequestBodyBytes));

    private static async Task<IResult> SynthesizeAsync(
        HttpRequest request,
        SpeechService speechService,
        SpeechGate gate,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return InvalidRequest("The body must be application/json.");
        }

        SpeechRequest? body;
        try
        {
            body = await request.ReadFromJsonAsync<SpeechRequest>(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Error(StatusCodes.Status413PayloadTooLarge, SttConstants.ErrorPayloadTooLarge, "The request body is too large.");
        }
        catch (Exception exception) when (exception is JsonException or BadHttpRequestException)
        {
            return InvalidRequest("The JSON body could not be read.");
        }

        if (body is null)
        {
            return InvalidRequest("The JSON body is required.");
        }

        using var lease = await gate.TryEnterAsync(cancellationToken);
        if (lease is null)
        {
            request.HttpContext.Response.Headers.RetryAfter = SttConstants.BusyRetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
            return Error(StatusCodes.Status429TooManyRequests, SttConstants.ErrorBusy, "The service is busy. Retry later.");
        }

        SpeechOutcome outcome;
        try
        {
            outcome = await speechService.SynthesizeAsync(body, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            loggerFactory.CreateLogger(typeof(SpeechEndpoints).FullName!).LogError(exception, "Speech synthesis failed");
            return Error(StatusCodes.Status500InternalServerError, TtsConstants.ErrorSynthesisFailed, "The text could not be synthesized.");
        }

        return outcome.Status switch
        {
            SpeechStatus.Ok => Results.File(outcome.Wav, TtsConstants.WavMediaType),
            SpeechStatus.TextTooLong => Error(
                StatusCodes.Status413PayloadTooLarge,
                TtsConstants.ErrorTextTooLong,
                $"The text is longer than {TtsConstants.MaxInputChars} characters."),
            SpeechStatus.UnknownVoice => Error(StatusCodes.Status400BadRequest, TtsConstants.ErrorUnknownVoice, "The voice is not known."),
            SpeechStatus.UnsupportedLanguage => Error(
                StatusCodes.Status400BadRequest,
                SttConstants.ErrorUnsupportedLanguage,
                $"Language '{body.Language}' is not supported by Supertonic."),
            SpeechStatus.ModelNotInstalled => Error(
                StatusCodes.Status503ServiceUnavailable,
                SttConstants.ErrorModelNotInstalled,
                "The speech model is not installed."),
            _ => InvalidRequest("Input, language and speed must be valid; input must contain speakable text."),
        };
    }

    private static IResult InvalidRequest(string message) =>
        Error(StatusCodes.Status400BadRequest, TtsConstants.ErrorInvalidRequest, message);
}
