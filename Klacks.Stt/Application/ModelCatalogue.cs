// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Lists the models the service knows and resolves a model id to its store.
/// </summary>
/// <param name="entries">All known models in the order they are listed</param>
namespace Klacks.Stt.Application;

using Klacks.Stt.Domain;

public sealed class ModelCatalogue(IReadOnlyList<ModelCatalogueEntry> entries)
{
    public IModelStore? Find(string id) =>
        entries.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.Ordinal))?.Store;

    public IReadOnlyList<string> InstalledIds() =>
        entries.Where(entry => entry.Store.IsInstalled).Select(entry => entry.Id).ToList();
}
