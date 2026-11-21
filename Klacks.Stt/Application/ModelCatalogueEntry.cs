// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// One model the service knows by id.
/// </summary>
/// <param name="Id">Model id used in the HTTP API</param>
/// <param name="Store">Store that installs the model and reports whether it is present</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public record ModelCatalogueEntry(string Id, IModelStore Store);
