// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// First line of defence for every request: rejects requests that carry an Origin header (browsers always send it, the
/// server-to-server clients of Klacks never do, so this blocks CSRF and DNS rebinding) and, when an API key is
/// configured, requires "Authorization: Bearer key" on every endpoint except GET /health. Runs before any endpoint
/// reads the request body.
/// </summary>
/// <param name="next">Next middleware in the pipeline</param>
/// <param name="options">Supplies the optional shared API key</param>
namespace Klacks.Stt.Presentation;

using System.Security.Cryptography;
using System.Text;
using Klacks.Stt.Application;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using static Klacks.Stt.Presentation.ErrorResults;

public sealed class RequestGuardMiddleware(RequestDelegate next, IOptions<SttOptions> options)
{
    private readonly byte[]? _expectedKeyHash = options.Value.HasApiKey ? Hash(options.Value.ApiKey) : null;

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Headers.ContainsKey(HeaderNames.Origin))
        {
            await Error(StatusCodes.Status403Forbidden, SttConstants.ErrorForbiddenOrigin, "Cross-origin requests are not allowed.")
                .ExecuteAsync(context);
            return;
        }

        if (_expectedKeyHash is not null && !IsHealthCheck(context.Request) && !HasValidKey(context.Request, _expectedKeyHash))
        {
            context.Response.Headers.WWWAuthenticate = SttConstants.BearerScheme;
            await Error(StatusCodes.Status401Unauthorized, SttConstants.ErrorUnauthorized, "A valid bearer token is required.")
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    private static bool IsHealthCheck(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) && request.Path.Equals(SttConstants.HealthRoute, StringComparison.OrdinalIgnoreCase);

    private static bool HasValidKey(HttpRequest request, byte[] expectedHash)
    {
        var header = request.Headers.Authorization.ToString();
        var prefix = SttConstants.BearerScheme + SttConstants.BearerSchemeSeparator;
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Hash(header[prefix.Length..]), expectedHash);
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
