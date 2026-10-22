// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Entry point of the local Parakeet STT service: wires configuration, the model store, the sherpa-onnx engine and the
/// HTTP endpoints. Runs as a console app, in a container or as a Windows service.
/// </summary>

using Klacks.Stt.Application;
using Klacks.Stt.Domain;
using Klacks.Stt.Infrastructure;
using Klacks.Stt.Presentation;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService(options => options.ServiceName = SttConstants.WindowsServiceName);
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

var app = builder.Build();
app.MapSttEndpoints();
app.Run();

public partial class Program;
