// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Maps the Speaches/OpenAI-compatible HTTP surface of the service: health, version, model listing and installation, audio
/// transcription and speech synthesis. Errors are returned as { "error": { "code", "message" } }.
/// </summary>
namespace Klacks.Stt.Presentation;

using System.Globalization;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.AspNetCore.Mvc;
using static Klacks.Stt.Presentation.ErrorResults;

public static class SttEndpoints
{
    public static void MapSttEndpoints(this WebApplication app)
    {
        app.MapGet(SttConstants.HealthRoute, () => Results.Ok(new { }));
        app.MapGet(SttConstants.VersionRoute, () => Results.Ok(new VersionResponse(ServiceVersion.Current)));
        app.MapGet(SttConstants.ModelsRoute, ListModels);
        app.MapPost(SttConstants.ModelInstallRoute, InstallModelAsync);
        app.MapPost(SttConstants.TranscriptionsRoute, TranscribeAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(SttConstants.MaxRequestBodyBytes));
        app.MapSpeechEndpoints();
    }

    private static IResult ListModels(ModelCatalogue catalogue)
    {
        IReadOnlyList<ModelInfo> models = catalogue.InstalledIds().Select(id => new ModelInfo(id)).ToList();
        return Results.Ok(new ModelListResponse(models));
    }

    private static async Task<IResult> InstallModelAsync(
        string id,
        ModelCatalogue catalogue,
        CancellationToken cancellationToken)
    {
        var modelStore = catalogue.Find(Uri.UnescapeDataString(id));
        if (modelStore is null)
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
        TranscriptionGate gate,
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

        var language = form[SttConstants.FormFieldLanguage].ToString();
        var model = form[SttConstants.FormFieldModel].ToString();

        using var lease = await gate.TryEnterAsync(cancellationToken);
        if (lease is null)
        {
            request.HttpContext.Response.Headers.RetryAfter = SttConstants.BusyRetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
            return Error(StatusCodes.Status429TooManyRequests, SttConstants.ErrorBusy, "The service is busy. Retry later.");
        }

        var wav = new byte[file.Length];
        await using (var upload = file.OpenReadStream())
        {
            await upload.ReadExactlyAsync(wav, cancellationToken);
        }

        TranscriptionOutcome outcome;
        try
        {
            outcome = await transcriptionService.TranscribeAsync(wav, language, model, cancellationToken);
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
            TranscriptionStatus.AudioTooLong => Error(
                StatusCodes.Status413PayloadTooLarge,
                SttConstants.ErrorAudioTooLong,
                $"The audio is longer than {SttConstants.MaxAudioSeconds} seconds."),
            TranscriptionStatus.ModelNotInstalled => Error(
                StatusCodes.Status503ServiceUnavailable,
                SttConstants.ErrorModelNotInstalled,
                "The speech model is not installed."),
            _ => Error(StatusCodes.Status400BadRequest, SttConstants.ErrorInvalidAudio, "The audio could not be decoded."),
        };
    }

    private static IResult MissingFile() =>
        Error(StatusCodes.Status400BadRequest, SttConstants.ErrorInvalidAudio, $"Multipart field '{SttConstants.FormFieldFile}' is required.");
}
