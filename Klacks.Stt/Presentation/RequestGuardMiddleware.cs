// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// First line of defence for every request: rejects requests that carry an Origin header (browsers always send it, the
/// server-to-server clients of Klacks never do, so this blocks CSRF and DNS rebinding) and, when an admin key or a client key
/// file is configured, requires "Authorization: Bearer key" on every endpoint except GET /health. The admin key (Stt:ApiKey, or the
/// content of Stt:ApiKeyFile) opens every route; a client key (its SHA-256 listed in Stt:ClientKeyFile) opens only
/// GET /v1/models, POST /v1/audio/transcriptions, POST /v1/audio/speech and GET /version. Runs before any endpoint reads the request body.
/// </summary>
/// <param name="next">Next middleware in the pipeline</param>
/// <param name="options">Supplies the optional admin key</param>
/// <param name="clientKeys">The hashes of the client keys, read from the client key file</param>
namespace Klacks.Stt.Presentation;

using System.Security.Cryptography;
using System.Text;
using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using static Klacks.Stt.Presentation.ErrorResults;

public sealed class RequestGuardMiddleware(RequestDelegate next, IOptions<SttOptions> options, IClientKeyStore clientKeys)
{
    private static readonly (string Method, string Path)[] ClientRoutes =
    [
        (HttpMethods.Get, SttConstants.ModelsRoute),
        (HttpMethods.Post, SttConstants.TranscriptionsRoute),
        (HttpMethods.Post, TtsConstants.SpeechRoute),
        (HttpMethods.Get, SttConstants.VersionRoute),
    ];

    private readonly byte[]? _adminKeyHash = options.Value.HasApiKey ? Hash(options.Value.ApiKey) : null;
    private readonly bool _open = !options.Value.HasApiKey && !clientKeys.IsConfigured;

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Headers.ContainsKey(HeaderNames.Origin))
        {
            await Error(StatusCodes.Status403Forbidden, SttConstants.ErrorForbiddenOrigin, "Cross-origin requests are not allowed.")
                .ExecuteAsync(context);
            return;
        }

        if (IsHealthCheck(context.Request) || IsAllowed(context.Request))
        {
            await next(context);
            return;
        }

        context.Response.Headers.WWWAuthenticate = SttConstants.BearerScheme;
        await Error(StatusCodes.Status401Unauthorized, SttConstants.ErrorUnauthorized, "A valid bearer token is required.")
            .ExecuteAsync(context);
    }

    private bool IsAllowed(HttpRequest request)
    {
        if (_open)
        {
            return true;
        }

        var presented = PresentedKeyHash(request);
        if (presented is null)
        {
            return false;
        }

        if (_adminKeyHash is not null && CryptographicOperations.FixedTimeEquals(presented, _adminKeyHash))
        {
            return true;
        }

        return IsClientRoute(request) && clientKeys.Matches(presented);
    }

    private static bool IsClientRoute(HttpRequest request) =>
        ClientRoutes.Any(route => HttpMethods.Equals(request.Method, route.Method)
            && request.Path.Equals(route.Path, StringComparison.OrdinalIgnoreCase));

    private static bool IsHealthCheck(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) && request.Path.Equals(SttConstants.HealthRoute, StringComparison.OrdinalIgnoreCase);

    private static byte[]? PresentedKeyHash(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        var prefix = SttConstants.BearerScheme + SttConstants.BearerSchemeSeparator;
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? Hash(header[prefix.Length..]) : null;
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
