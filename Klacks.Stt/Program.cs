// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Entry point of the local Parakeet STT service: wires configuration, the model store, the sherpa-onnx engine and the
/// HTTP endpoints. Runs as a console app, in a container or as a Windows service.
/// </summary>

using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Klacks.Stt.Infrastructure;
using Klacks.Stt.Presentation;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService(options => options.ServiceName = SttConstants.WindowsServiceName);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxConcurrentConnections = SttConstants.KestrelMaxConcurrentConnections;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(SttConstants.RequestHeadersTimeoutSeconds);
    options.Limits.MinRequestBodyDataRate = new MinDataRate(
        SttConstants.MinRequestBodyBytesPerSecond,
        TimeSpan.FromSeconds(SttConstants.MinRequestBodyGraceSeconds));
});
builder.Services.AddOptions<SttOptions>()
    .Bind(builder.Configuration.GetSection(SttOptions.SectionName))
    .Validate(options => options.IsValid(), SttConstants.InvalidOptionsMessage)
    .ValidateOnStart();
builder.Services.AddHttpClient(
    SttConstants.HttpClientName,
    client => client.Timeout = TimeSpan.FromMinutes(SttConstants.ModelDownloadTimeoutMinutes));
builder.Services.AddSingleton<IModelStore, ModelStore>();
builder.Services.AddSingleton<IRecognizerEngine, SherpaParakeetEngine>();
builder.Services.AddSingleton<TranscriptionService>();
builder.Services.AddSingleton(new TranscriptionGate(SttConstants.MaxConcurrentTranscriptions, SttConstants.MaxQueuedTranscriptions));

var app = builder.Build();
if (!app.Services.GetRequiredService<IOptions<SttOptions>>().Value.HasApiKey)
{
    app.Logger.LogWarning(SttConstants.ApiKeyMissingWarning);
}

app.UseMiddleware<RequestGuardMiddleware>();
app.MapSttEndpoints();
app.Run();

public partial class Program;
