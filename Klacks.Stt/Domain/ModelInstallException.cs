// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Raised when the model archive cannot be downloaded, verified or extracted. The cause is kept as inner exception and
/// must not be exposed to API clients.
/// </summary>
/// <param name="message">Generic description without paths or system details</param>
/// <param name="innerException">The underlying network, integrity or file system failure</param>
namespace Klacks.Stt.Domain;

public class ModelInstallException(string message, Exception innerException) : Exception(message, innerException);
