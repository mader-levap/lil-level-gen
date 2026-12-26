using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests what assets fit and how their unset fields resolve.</summary>
public sealed class AssetRulesTests
{
  [Theory]
  [InlineData(null, false, EnRestFaces.None)]
  [InlineData(null, true, EnRestFaces.Bottom)]
  [InlineData(EnRestFaces.XMinus, true, EnRestFaces.XMinus)]
  [InlineData(EnRestFaces.None, true, EnRestFaces.None)]
  public void RestFacesOf_TakesOwnFacesThenTheTabletopTag(EnRestFaces? own, bool isTabletop, EnRestFaces expected)
  {
    // Arrange: An asset with or without faces of its own and the tag.
    var asset = new ThmAsset { RestFaces = own, Tags = isTabletop ? ["t.tabletop"] : [] };

    // Act/Assert: Own faces win, even none.
    Assert.Equal(expected, AssetRules.RestFacesOf(asset));
  }

  [Theory]
  [InlineData(EnThmMaterialSource.Piece, 0, EnThmMaterialSource.Piece, 1, true)]
  [InlineData(EnThmMaterialSource.Piece, 1, EnThmMaterialSource.Piece, 0, true)]
  [InlineData(EnThmMaterialSource.Piece, 0, EnThmMaterialSource.Piece, 0, false)]
  [InlineData(EnThmMaterialSource.Piece, 0, EnThmMaterialSource.Fixed, 1, false)]
  [InlineData(EnThmMaterialSource.Fixed, 0, EnThmMaterialSource.Fixed, 1, false)]
  public void ContinuesFloors_TakesTheMaterialsOfBoth(EnThmMaterialSource first, int firstIndex, EnThmMaterialSource second, int secondIndex, bool expected)
  {
    // Arrange: A threshold with two slots.
    var threshold = new ThmAsset
    {
      MaterialSlots = [new ThmMaterialSlot { Slot = "a", From = first, Index = firstIndex }, new ThmMaterialSlot { Slot = "b", From = second, Index = secondIndex }],
    };

    // Act/Assert: Only one that shows both floors continues them; one without slots doesn't.
    Assert.Equal(expected, AssetRules.ContinuesFloors(threshold));
    Assert.False(AssetRules.ContinuesFloors(new ThmAsset()));
  }

  [Theory]
  [InlineData(new[] { 0, 0, 1, 1 }, true)] // several slots of one floor change nothing
  [InlineData(new[] { 0, 1, 0, 1 }, true)]
  [InlineData(new[] { 1, 1 }, false)]
  [InlineData(new[] { 1 }, false)]
  [InlineData(new[] { 0 }, false)]
  public void ContinuesFloors_WithAnyNumberOfSlots_NeedsBothFloors(int[] indices, bool expected)
  {
    // Arrange: A threshold whose slots read the materials of these floors.
    var threshold = new ThmAsset
    {
      MaterialSlots = indices.Select((index, slot) => new ThmMaterialSlot { Slot = $"slot{slot}", From = EnThmMaterialSource.Piece, Index = index }).ToArray(),
    };

    // Act/Assert: Each floor counts, however often it is read.
    Assert.Equal(expected, AssetRules.ContinuesFloors(threshold));
  }

  [Fact]
  public void KindOf_GivesEveryRoleAKind()
  {
    // Act: Ask for every role.
    var kinds = Enum.GetValues<EnBoundaryRole>().ToDictionary(role => role, AssetRules.KindOf);

    // Assert: None is forgotten, and the pairs are right.
    Assert.DoesNotContain(EnBoundaryKind.None, kinds.Values);
    Assert.Equal(EnBoundaryKind.Wall, kinds[EnBoundaryRole.InteriorWall]);
    Assert.Equal(EnBoundaryKind.Wall, kinds[EnBoundaryRole.ExteriorWall]);
    Assert.Equal(EnBoundaryKind.Slab, kinds[EnBoundaryRole.FloorSlab]);
    Assert.Equal(EnBoundaryKind.Slab, kinds[EnBoundaryRole.RoofSlab]);
    Assert.Equal(EnBoundaryKind.Railing, kinds[EnBoundaryRole.Railing]);
  }

  [Fact]
  public void IsSeeThrough_DependsOnSightOnly()
  {
    // Arrange: Glass blocks movement, a curtain wall only sight.
    var glass = new ThmBoundaryType { Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement };
    var cloth = new ThmBoundaryType { Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksSight };

    // Act/Assert: Only the glass is seen through.
    Assert.True(AssetRules.IsSeeThrough(glass), "Glass should be see-through.");
    Assert.False(AssetRules.IsSeeThrough(cloth), "Cloth should not be see-through.");
  }

  [Fact]
  public void FitsBoundary_TakesTypeKeyOrKind()
  {
    // Arrange: A panel for one type of wall and every railing.
    var pane = new ThmAsset { Fits = new ThmFits { BoundaryTypes = ["wall.glass"], BoundaryKinds = [EnBoundaryKind.Railing] } };

    // Act/Assert: Its own type, any railing, no other wall; a kind is fitted only when listed.
    Assert.True(AssetRules.FitsBoundaryType(pane, "wall.glass", EnBoundaryKind.Wall), "Should fit its type.");
    Assert.True(AssetRules.FitsBoundaryType(pane, "railing", EnBoundaryKind.Railing), "Should fit its kind.");
    Assert.False(AssetRules.FitsBoundaryType(pane, "wall.inner", EnBoundaryKind.Wall), "Should not fit another type.");
    Assert.True(AssetRules.FitsBoundaryKind(pane, EnBoundaryKind.Railing), "Should fit all railings.");
    Assert.False(AssetRules.FitsBoundaryKind(pane, EnBoundaryKind.Wall), "Should not fit all walls.");
    Assert.False(AssetRules.FitsBoundaryType(new ThmAsset(), "wall.glass", EnBoundaryKind.Wall), "Without fits nothing should fit.");
  }

  [Fact]
  public void FitsOpening_NeedsKindAndBoundaryTogether()
  {
    // Arrange: A doorway for walls that is also an arch for railings.
    var asset = new ThmAsset
    {
      Fits = new ThmFits
      {
        Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>>
        {
          [EnOpeningKind.Doorway] = [EnBoundaryKind.Wall], [EnOpeningKind.Arch] = [EnBoundaryKind.Railing],
        },
      },
    };

    // Act/Assert: Pairs count, not their parts.
    Assert.True(AssetRules.FitsOpening(asset, EnOpeningKind.Doorway, EnBoundaryKind.Wall), "Should fit as a doorway in a wall.");
    Assert.False(AssetRules.FitsOpening(asset, EnOpeningKind.Doorway, EnBoundaryKind.Railing), "Should not fit as a doorway in a railing.");
    Assert.False(AssetRules.FitsOpening(asset, EnOpeningKind.Window, EnBoundaryKind.Wall), "Should not fit as a window.");
    Assert.False(AssetRules.FitsOpening(new ThmAsset(), EnOpeningKind.Window, EnBoundaryKind.Wall), "Without fits nothing should fit.");
  }

  [Fact]
  public void FitsDressing_NeedsTheOpeningKind()
  {
    // Arrange: A curtain for windows.
    var curtain = new ThmAsset { Kind = EnThmAssetKind.Dressing, Fits = new ThmFits { Dresses = [EnOpeningKind.Window] } };

    // Act/Assert: Only those.
    Assert.True(AssetRules.FitsDressing(curtain, EnOpeningKind.Window), "Should dress a window.");
    Assert.False(AssetRules.FitsDressing(curtain, EnOpeningKind.Doorway), "Should not dress a doorway.");
    Assert.False(AssetRules.FitsDressing(new ThmAsset(), EnOpeningKind.Window), "Without fits nothing should be dressed.");
  }

  [Fact]
  public void FitsFeature_TakesEmptyListsAsAny()
  {
    // Arrange: Straight stairs, a ladder, and a feature that names nothing.
    var parts = new TestCatalogs.Valid();
    ThmAsset stairs = parts.Assets["stairs"], ladder = parts.Assets["ladder"], any = new() { Kind = EnThmAssetKind.Feature, Fits = new ThmFits() };

    // Act/Assert: Named kinds and shapes limit; nothing named does not.
    Assert.True(AssetRules.FitsStairShape(stairs, EnFeatureShape.Straight), "Straight stairs should fit their shape.");
    Assert.False(AssetRules.FitsStairShape(stairs, EnFeatureShape.Spiral), "Straight stairs should not fit a spiral.");
    Assert.False(AssetRules.FitsStairShape(ladder, EnFeatureShape.Straight), "A ladder should not fit stairs.");
    Assert.True(AssetRules.FitsFeatureKind(ladder, EnFeatureKind.Ladder), "A ladder should fit its kind.");
    Assert.False(AssetRules.FitsFeatureKind(ladder, EnFeatureKind.Rope), "A ladder should not fit a rope.");
    foreach (var feature in new[] { any, any with { Fits = null } })
    {
      Assert.True(AssetRules.FitsStairShape(feature, EnFeatureShape.Spiral), "A feature that names nothing should fit any shape.");
      Assert.True(AssetRules.FitsFeatureKind(feature, EnFeatureKind.Rope), "A feature that names nothing should fit any kind.");
    }
  }
}
