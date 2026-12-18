// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The version of the running service as reported by GET /version: the informational version of this assembly (the
/// &lt;Version&gt; of Klacks.Stt.csproj) without the "+commit" build metadata the SDK appends.
/// </summary>
namespace Klacks.Stt.Application;

using System.Reflection;

public static class ServiceVersion
{
    public static string Current { get; } = FromInformational(
        typeof(ServiceVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(ServiceVersion).Assembly.GetName().Version?.ToString()
        ?? string.Empty);

    public static string FromInformational(string informational)
    {
        var separator = informational.IndexOf(SttConstants.InformationalVersionMetadataSeparator);
        return separator < 0 ? informational : informational[..separator];
    }
}
