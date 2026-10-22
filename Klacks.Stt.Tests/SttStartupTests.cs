// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Klacks.Stt.Tests;

[TestFixture]
public class SttStartupTests
{
    private const string InvalidThreadsKey = "Stt:NumThreads";
    private const string InvalidThreadsValue = "0";

    [Test]
    public void InvalidOptions_FailFastWithOptionsValidationException()
    {
        using var factory = new SttApiFactory();

        Should.Throw<OptionsValidationException>(() => CreateInvalidClient(factory, new DisposalProbeOptionsValidator()));
    }

    [Test]
    public void InvalidOptions_DisposeTheBuiltHost()
    {
        using var factory = new SttApiFactory();
        var probe = new DisposalProbeOptionsValidator();

        Should.Throw<OptionsValidationException>(() => CreateInvalidClient(factory, probe));

        probe.IsDisposed.ShouldBeTrue();
    }

    private static HttpClient CreateInvalidClient(SttApiFactory factory, DisposalProbeOptionsValidator probe)
    {
        using var invalid = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting(InvalidThreadsKey, InvalidThreadsValue);
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IValidateOptions<SttOptions>>(_ => probe));
        });
        return invalid.CreateClient();
    }
}
