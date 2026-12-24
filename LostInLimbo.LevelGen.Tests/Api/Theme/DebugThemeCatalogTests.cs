using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Theme;

/// <summary>Tests <see cref="DebugThemeCatalog"/>: it is sound, always the same, and its openings fit where they are meant to.</summary>
public sealed class DebugThemeCatalogTests
{
  /// <summary>How far walls and slabs of the thin kinds reach into a cell, and a floor with its threshold.</summary>
  private const float WallMargin = DebugStructure.WallThickness / 2, SlabMargin = DebugStructure.SlabThickness / 2, FloorMargin = SlabMargin + 0.015f;

  /// <summary>The whole catalog as text.</summary>
  private static string Text(ThmCatalog catalog) => string.Join("\n",
    catalog.Themes.Values.Select(LevelGenSerializer.SerializeTheme)
      .Prepend(LevelGenSerializer.SerializeDegeneration(catalog.Degeneration)).Prepend(LevelGenSerializer.SerializeAssets(catalog.Assets)));

  /// <summary>Whether an opening fits a slot one cell wide.</summary>
  private static bool Fits(string key, EnOpeningKind kind, int height, float thickness, LilInset margins)
  {
    var assets = DebugThemeCatalog.Shared.Assets.Assets;
    return OpeningFit.Fits(assets, assets[key], new OpeningSlot(kind, EnBoundaryKind.Wall, thickness, 1, height, margins));
  }

  [Fact]
  public void Create_HasNoIssues()
  {
    // Act: Check the catalog.
    var catalog = DebugThemeCatalog.Create();
    var result = ThemeCatalogValidation.Validate(catalog);

    // Assert: Neither errors nor warnings.
    IssueAssert.Clean(result);
  }

  [Fact]
  public void Create_Twice_GivesEqualCatalogs()
  {
    // Act/Assert: The same text; the shared one too.
    Assert.Equal(Text(DebugThemeCatalog.Create()), Text(DebugThemeCatalog.Create()));
    Assert.Equal(Text(DebugThemeCatalog.Create()), Text(DebugThemeCatalog.Shared));
  }

  [Fact]
  public void Missing_IsNoAsset()
  {
    // Act/Assert: The key of a missing asset names nothing.
    Assert.False(DebugThemeCatalog.Shared.Assets.Assets.ContainsKey(DebugKeys.Missing), "An asset stands for missing ones.");
  }

  [Fact]
  public void Vase_GetsItsRestFaceFromItsTag()
  {
    // Arrange: The vase, which names no rest faces.
    var vase = DebugThemeCatalog.Shared.Assets.Assets[DebugKeys.Vase];

    // Act/Assert: Its tag gives it the bottom.
    Assert.Null(vase.RestFaces);
    Assert.Equal(EnRestFaces.Bottom, AssetRules.RestFacesOf(vase));
  }

  [Theory]
  [InlineData(DebugStructure.WallThickness)]
  [InlineData(DebugStructure.ThickWallThickness)]
  public void Door_FitsTwoCellsAboveAFloor(float thickness)
  {
    // Act/Assert: It takes all the space there, so neither a wall beside it nor a slab right above leaves it a place.
    Assert.True(Fits(DebugKeys.Door, EnOpeningKind.Doorway, 2, thickness, new LilInset(0f, FloorMargin, 0f, 0f)), "The door doesn't fit.");
    Assert.False(Fits(DebugKeys.Door, EnOpeningKind.Doorway, 2, thickness, new LilInset(WallMargin, FloorMargin, 0f, 0f)), "The door fits beside a corner.");
    Assert.False(Fits(DebugKeys.Door, EnOpeningKind.Doorway, 2, thickness, new LilInset(0f, FloorMargin, 0f, SlabMargin)), "The door fits under a slab.");
  }

  [Theory]
  [InlineData(DebugStructure.WallThickness)]
  [InlineData(DebugStructure.ThickWallThickness)]
  public void Windows_FitInTheOpenAndBesideACorner(float thickness)
  {
    // Arrange: A slot with a wall of that thickness beside it, on either side.
    var margin = thickness / 2;
    LilInset[] besideWall = [new(margin, 0f, 0f, 0f), new(0f, 0f, margin, 0f)];

    // Act/Assert: The ordinary window needs the whole cell, the narrow one fits beside the wall.
    Assert.True(Fits(DebugKeys.Window, EnOpeningKind.Window, 1, thickness, default), "The window doesn't fit in the open.");
    foreach (var margins in besideWall)
    {
      Assert.False(Fits(DebugKeys.Window, EnOpeningKind.Window, 1, thickness, margins), $"The window fits beside a corner ({margins}).");
      Assert.True(Fits(DebugKeys.NarrowWindow, EnOpeningKind.Window, 1, thickness, margins), $"The narrow window doesn't fit beside a corner ({margins}).");
    }
  }
}
