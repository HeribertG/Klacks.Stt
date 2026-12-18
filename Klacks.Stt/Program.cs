// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Entry point of the local speech service (Parakeet or Ribbon speech to text, Supertonic text to speech): wires configuration,
/// the model stores, the sherpa-onnx engines and the HTTP endpoints. Runs as a console app, in a container or as a Windows service.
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
    .PostConfigure(AdminKeyFileReader.Apply)
    .Validate(options => options.IsValid(), SttConstants.InvalidOptionsMessage)
    .ValidateOnStart();
builder.Services.AddHttpClient(
    SttConstants.HttpClientName,
    client => client.Timeout = TimeSpan.FromMinutes(SttConstants.ModelDownloadTimeoutMinutes));
builder.Services.AddSingleton<IModelStore, ModelStore>();
builder.Services.AddSingleton<IRibbonModelStore>(services => new ModelStore(
    services.GetRequiredService<IHttpClientFactory>(),
    services.GetRequiredService<IOptions<SttOptions>>(),
    services.GetRequiredService<ILogger<ModelStore>>(),
    ModelDefinitions.Ribbon));
builder.Services.AddSingleton<ISpeechModelStore>(services => new ModelStore(
    services.GetRequiredService<IHttpClientFactory>(),
    services.GetRequiredService<IOptions<SttOptions>>(),
    services.GetRequiredService<ILogger<ModelStore>>(),
    ModelDefinitions.Supertonic));
builder.Services.AddSingleton(services => new ModelCatalogue(
[
    new ModelCatalogueEntry(SttConstants.ModelId, services.GetRequiredService<IModelStore>()),
    new ModelCatalogueEntry(RibbonConstants.ModelId, services.GetRequiredService<IRibbonModelStore>()),
    new ModelCatalogueEntry(TtsConstants.ModelId, services.GetRequiredService<ISpeechModelStore>()),
]));
builder.Services.AddSingleton<IRecognizerEngine, SherpaParakeetEngine>();
builder.Services.AddSingleton<ISpeechEngine, SherpaSupertonicEngine>();
builder.Services.AddSingleton<TranscriptionService>();
builder.Services.AddSingleton<SpeechService>();
builder.Services.AddSingleton<IClientKeyStore, ClientKeyStore>();
builder.Services.AddSingleton(services => new TranscriptionGate(
    services.GetRequiredService<IOptions<SttOptions>>().Value.MaxConcurrentTranscriptions, SttConstants.MaxQueuedTranscriptions));
builder.Services.AddSingleton(services => new SpeechGate(
    services.GetRequiredService<IOptions<SttOptions>>().Value.MaxConcurrentSpeeches, TtsConstants.MaxQueuedSpeeches));

var app = builder.Build();
var clientKeys = app.Services.GetRequiredService<IClientKeyStore>();
if (!app.Services.GetRequiredService<IOptions<SttOptions>>().Value.HasApiKey)
{
    app.Logger.LogWarning(clientKeys.IsConfigured ? SttConstants.ClientKeysWithoutAdminKeyWarning : SttConstants.ApiKeyMissingWarning);
}

app.UseMiddleware<RequestGuardMiddleware>();
app.MapSttEndpoints();
app.Run();

public partial class Program;
