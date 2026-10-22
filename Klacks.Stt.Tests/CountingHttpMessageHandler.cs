// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Stt.Tests;

public class CountingHttpMessageHandler(
    byte[] payload,
    HttpStatusCode status = HttpStatusCode.OK,
    Exception? failure = null) : HttpMessageHandler
{
    public int CallCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        if (failure is not null)
        {
            throw failure;
        }

        return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(payload) });
    }
}
