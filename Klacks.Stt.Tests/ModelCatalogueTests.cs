// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using NSubstitute;

namespace Klacks.Stt.Tests;

[TestFixture]
public class ModelCatalogueTests
{
    private IModelStore _parakeet = null!;
    private IModelStore _speech = null!;
    private ModelCatalogue _catalogue = null!;

    [SetUp]
    public void SetUp()
    {
        _parakeet = Substitute.For<IModelStore>();
        _speech = Substitute.For<IModelStore>();
        _catalogue = new ModelCatalogue(
        [
            new ModelCatalogueEntry(SttConstants.ModelId, _parakeet),
            new ModelCatalogueEntry(TtsConstants.ModelId, _speech),
        ]);
    }

    [Test]
    public void Find_KnownId_ReturnsTheStore()
    {
        _catalogue.Find(TtsConstants.ModelId).ShouldBeSameAs(_speech);
        _catalogue.Find(SttConstants.ModelId).ShouldBeSameAs(_parakeet);
    }

    [TestCase("unknown")]
    [TestCase("")]
    [TestCase("SUPERTONIC-3-INT8")]
    public void Find_UnknownId_ReturnsNull(string id)
    {
        _catalogue.Find(id).ShouldBeNull();
    }

    [Test]
    public void InstalledIds_ListsOnlyInstalledModelsInCatalogueOrder()
    {
        _parakeet.IsInstalled.Returns(true);
        _speech.IsInstalled.Returns(true);

        _catalogue.InstalledIds().ShouldBe([SttConstants.ModelId, TtsConstants.ModelId]);

        _parakeet.IsInstalled.Returns(false);
        _catalogue.InstalledIds().ShouldBe([TtsConstants.ModelId]);
    }
}
