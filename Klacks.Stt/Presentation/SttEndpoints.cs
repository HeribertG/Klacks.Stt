// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Maps the Speaches/OpenAI-compatible HTTP surface of the STT service: health, model listing and installation, and
/// audio transcription. Errors are returned as { "error": { "code", "message" } }.
/// </summary>
namespace Klacks.Stt.Presentation;

using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.AspNetCore.Mvc;

public static class SttEndpoints
{
    public static void MapSttEndpoints(this WebApplication app)
    {
        app.MapGet(SttConstants.HealthRoute, () => Results.Ok(new { }));
        app.MapGet(SttConstants.ModelsRoute, ListModels);
        app.MapPost(SttConstants.ModelInstallRoute, InstallModelAsync);
        app.MapPost(SttConstants.TranscriptionsRoute, TranscribeAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(SttConstants.MaxRequestBodyBytes));
    }

    private static IResult ListModels(IModelStore modelStore)
    {
        IReadOnlyList<ModelInfo> models = modelStore.IsInstalled ? [new ModelInfo(SttConstants.ModelId)] : [];
        return Results.Ok(new ModelListResponse(models));
    }

    private static async Task<IResult> InstallModelAsync(
        string id,
        IModelStore modelStore,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(Uri.UnescapeDataString(id), SttConstants.ModelId, StringComparison.Ordinal))
        {
            return Error(StatusCodes.Status404NotFound, SttConstants.ErrorUnknownModel, $"Unknown model '{id}'.");
        }

        if (modelStore.IsInstalled)
        {
            return Results.Ok();
        }

        try
        {
            await modelStore.InstallAsync(cancellationToken);
            return Results.StatusCode(StatusCodes.Status201Created);
        }
        catch (ModelInstallException)
        {
            return Error(StatusCodes.Status502BadGateway, SttConstants.ErrorDownloadFailed, "The model could not be installed. See the service log for details.");
        }
    }

    private static async Task<IResult> TranscribeAsync(
        HttpRequest request,
        TranscriptionService transcriptionService,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return MissingFile();
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Error(StatusCodes.Status413PayloadTooLarge, SttConstants.ErrorPayloadTooLarge, "The request body is too large.");
        }
        catch (Exception exception) when (exception is InvalidDataException or BadHttpRequestException)
        {
            return Error(StatusCodes.Status400BadRequest, SttConstants.ErrorInvalidAudio, "The multipart body could not be read.");
        }

        var file = form.Files.GetFile(SttConstants.FormFieldFile);
        if (file is null)
        {
            return MissingFile();
        }

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        var language = form[SttConstants.FormFieldLanguage].ToString();

        TranscriptionOutcome outcome;
        try
        {
            outcome = await transcriptionService.TranscribeAsync(buffer.ToArray(), language, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            loggerFactory.CreateLogger(typeof(SttEndpoints).FullName!).LogError(exception, "Transcription failed");
            return Error(StatusCodes.Status500InternalServerError, SttConstants.ErrorTranscriptionFailed, "The audio could not be transcribed.");
        }

        return outcome.Status switch
        {
            TranscriptionStatus.Ok => Results.Ok(new TranscriptionResponse(outcome.Text)),
            TranscriptionStatus.UnsupportedLanguage => Error(
                StatusCodes.Status400BadRequest,
                SttConstants.ErrorUnsupportedLanguage,
                $"Language '{language}' is not supported by Parakeet."),
            TranscriptionStatus.ModelNotInstalled => Error(
                StatusCodes.Status503ServiceUnavailable,
                SttConstants.ErrorModelNotInstalled,
                "The speech model is not installed."),
            _ => Error(StatusCodes.Status400BadRequest, SttConstants.ErrorInvalidAudio, "The audio could not be decoded."),
        };
    }

    private static IResult MissingFile() =>
        Error(StatusCodes.Status400BadRequest, SttConstants.ErrorInvalidAudio, $"Multipart field '{SttConstants.FormFieldFile}' is required.");

    private static IResult Error(int statusCode, string code, string message) =>
        Results.Json(new ErrorResponse(new ErrorBody(code, message)), statusCode: statusCode);
}
