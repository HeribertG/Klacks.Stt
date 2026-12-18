// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Body of GET /version: { "version": "x.y.z" }.
/// </summary>
/// <param name="Version">The service version without build metadata</param>
namespace Klacks.Stt.Presentation;

public sealed record VersionResponse(string Version);
