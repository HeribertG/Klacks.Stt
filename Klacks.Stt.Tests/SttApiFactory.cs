// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Klacks.Stt.Tests;

public class SttApiFactory : WebApplicationFactory<Program>
{
    public IModelStore ModelStore { get; } = Substitute.For<IModelStore>();

    public IRibbonModelStore RibbonModelStore { get; } = Substitute.For<IRibbonModelStore>();

    public IRecognizerEngine Engine { get; } = Substitute.For<IRecognizerEngine>();

    public ISpeechModelStore SpeechModelStore { get; } = Substitute.For<ISpeechModelStore>();

    public ISpeechEngine SpeechEngine { get; } = Substitute.For<ISpeechEngine>();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IModelStore>();
            services.RemoveAll<IRibbonModelStore>();
            services.RemoveAll<IRecognizerEngine>();
            services.RemoveAll<ISpeechModelStore>();
            services.RemoveAll<ISpeechEngine>();
            services.AddSingleton(ModelStore);
            services.AddSingleton(RibbonModelStore);
            services.AddSingleton(Engine);
            services.AddSingleton(SpeechModelStore);
            services.AddSingleton(SpeechEngine);
        });

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = builder.Build();
        try
        {
            host.Start();
        }
        catch
        {
            host.Dispose();
            throw;
        }

        return host;
    }
}
