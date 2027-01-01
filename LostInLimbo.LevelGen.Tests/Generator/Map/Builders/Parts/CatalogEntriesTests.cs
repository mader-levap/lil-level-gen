using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts;

/// <summary>Tests how catalog entries get into a map's tables.</summary>
public sealed class CatalogEntriesTests
{
  /// <summary>An editor over an empty map.</summary>
  private static LevelMapEditor CreateEditor() => new(new LilMap(), 1);

  /// <summary>A sound catalog.</summary>
  private static readonly ThmCatalog Catalog = new TestCatalogs.Valid().Create();

  /// <summary>Strings a map has gained since it had some.</summary>
  private static string[] StringsAfter(LilMap map, int count) => map.Strings.Skip(count).ToArray();

  [Fact]
  public void AddEntityType_CopiesEveryField()
  {
    // Arrange: A shelf with a box, an inner box, surfaces, holds and rest faces.
    var editor = CreateEditor();
    var parts = new TestCatalogs.Valid();
    parts.Asset("shelf", asset => asset with
    {
      Occupancy = EnOccupancy.Body | EnOccupancy.Surface, RestFaces = EnRestFaces.YPlus,
      Surfaces = [.. asset.Surfaces, new ThmSurface { Min = new Vector3(-0.5f, 0f, 0.1f), Max = new Vector3(-0.5f, 0.3f, 0.9f), Face = EnRestFaces.XPlus }],
      Holds = [new ThmHold { Position = new Vector3(0.1f, 0.2f, 0.3f), Takes = "t.vase" }, new ThmHold { Takes = "t.vase" }],
    });
    var asset = parts.Assets["shelf"];

    // Act: Add it.
    var type = editor.Map.EntityTypes[CatalogEntries.AddEntityType(editor, parts.Create(), "shelf")];

    // Assert: Field by field.
    Assert.Equal("shelf", editor.Map.Strings[type.Key]);
    Assert.Equal((asset.Box, asset.InnerBox), (type.Box, type.InnerBox));
    Assert.Equal(asset.MapCollisions, type.MapCollisions);
    Assert.Equal((asset.Occupancy, EnRestFaces.YPlus), (type.Occupancy, type.RestFaces));
    Assert.Equal(asset.Surfaces.Select(surface => new LilEntitySurface(surface.Min, surface.Max, surface.Face)), type.Surfaces);
    Assert.Equal([new Vector3(0.1f, 0.2f, 0.3f), Vector3.Zero], type.Holds);
  }

  [Theory]
  [InlineData("sofa", EnRestFaces.None)]
  [InlineData("vase", EnRestFaces.Bottom)]
  [InlineData("book", EnRestFaces.Bottom | EnRestFaces.XMinus)]
  public void AddEntityType_ResolvesTheRestFaces(string key, EnRestFaces expected)
  {
    // Act: Add an asset without rest faces, one tagged as a tabletop thing, and one with its own.
    var editor = CreateEditor();
    var type = editor.Map.EntityTypes[CatalogEntries.AddEntityType(editor, Catalog, key)];

    // Assert: Never the editor's own default by accident; without an inner box nothing clips.
    Assert.Equal(expected, type.RestFaces);
    Assert.Equal(type.Box, type.InnerBox);

    // Assert: Without a map collision box there is none, so others leave the box free.
    Assert.Empty(type.MapCollisions);
  }

  [Fact]
  public void AddAsset_AddsEverythingRealizedForIt_BreadthFirst()
  {
    // Arrange: A door joined from itself and two others.
    var parts = new TestCatalogs.Valid();
    parts.Asset("door", asset => asset with { Parts = new ThmOpeningParts { Left = "door.secret", Middle = "door", Right = "door.mirrored" }, Threshold = "threshold" });
    var editor = CreateEditor();
    var count = editor.Map.Strings.Count;

    // Act: Add it.
    var id = CatalogEntries.AddAsset(editor, ThmCatalog.CreateUnchecked(parts.Tables, parts.Degeneration, parts.Themes), "door");

    // Assert: The asset, its parts, its twin (a part already), its threshold and its components, each once.
    Assert.Equal("door", editor.Map.Strings[id]);
    Assert.Equal(["door", "door.secret", "door.mirrored", "threshold", "door.back", "door.lining", "door.leaf"], StringsAfter(editor.Map, count));
  }

  [Fact]
  public void AddAsset_OfADoorWithoutAThreshold_AddsNoStringForIt()
  {
    // Arrange: A door that says it has none.
    var parts = new TestCatalogs.Valid();
    parts.Asset("door", asset => asset with { Threshold = ThmSeamDefaults.NoThreshold });
    var editor = CreateEditor();

    // Act: Add it.
    CatalogEntries.AddAsset(editor, parts.Create(), "door");

    // Assert: The word names no asset.
    Assert.DoesNotContain(ThmSeamDefaults.NoThreshold, editor.Map.Strings);
  }

  [Fact]
  public void AddAsset_FollowsAChainOfNames()
  {
    // Arrange: A chain of twins, which a checked catalog would refuse.
    var parts = new TestCatalogs.Valid();
    parts.Asset("sign", asset => asset with { Mirror = "curtain" });
    parts.Asset("curtain", asset => asset with { Mirror = "curtain.far" });
    var editor = CreateEditor();
    var count = editor.Map.Strings.Count;

    // Act: Add the first of the chain.
    parts.Assets["curtain.far"] = parts.Assets["curtain"] with { Mirror = null };
    CatalogEntries.AddAsset(editor, ThmCatalog.CreateUnchecked(parts.Tables, parts.Degeneration, parts.Themes), "sign");

    // Assert: The whole chain.
    Assert.Equal(["sign", "curtain", "curtain.far"], StringsAfter(editor.Map, count));
  }

  [Fact]
  public void AddBoundaryTypeAndFinish_CopyTheEntry()
  {
    // Act: Add a glass wall and a material.
    var editor = CreateEditor();
    var wall = editor.Map.BoundaryTypes[CatalogEntries.AddBoundaryType(editor, Catalog, "wall.glass")];
    var finish = CatalogEntries.AddFinish(editor, Catalog, "wood");

    // Assert: Structure from the catalog, the finish under its key.
    var expected = Catalog.Assets.BoundaryTypes["wall.glass"];
    Assert.Equal(("wall.glass", expected.Kind, expected.Flags, expected.Thickness), (editor.Map.Strings[wall.Key], wall.Kind, wall.Flags, wall.Thickness));
    Assert.Equal("wood", editor.Map.Strings[editor.Map.Finishes[finish].Key]);
  }

  [Fact]
  public void Adding_Twice_GivesTheSameEntry()
  {
    // Act/Assert: Each kind of entry.
    var editor = CreateEditor();
    Assert.Equal(CatalogEntries.AddEntityType(editor, Catalog, "shelf"), CatalogEntries.AddEntityType(editor, Catalog, "shelf"));
    Assert.Equal(CatalogEntries.AddAsset(editor, Catalog, "window"), CatalogEntries.AddAsset(editor, Catalog, "window"));
    Assert.Equal(CatalogEntries.AddBoundaryType(editor, Catalog, "railing"), CatalogEntries.AddBoundaryType(editor, Catalog, "railing"));
    Assert.Equal(CatalogEntries.AddFinish(editor, Catalog, "wood"), CatalogEntries.AddFinish(editor, Catalog, "wood"));
  }

  [Theory]
  [InlineData("gone")]
  [InlineData("panel")]
  [InlineData(null)]
  public void Adding_AnUnknownOrUnsuitableKey_Throws(string? key)
  {
    // Act/Assert: No method accepts a missing asset or a panel, and nothing is added.
    var editor = CreateEditor();
    var count = editor.Map.Strings.Count;
    Assert.Throws<ArgumentException>("key", () => CatalogEntries.AddEntityType(editor, Catalog, key!));
    Assert.Throws<ArgumentException>("key", () => CatalogEntries.AddAsset(editor, Catalog, key!));
    Assert.Throws<ArgumentException>("key", () => CatalogEntries.AddBoundaryType(editor, Catalog, key!));
    Assert.Throws<ArgumentException>("key", () => CatalogEntries.AddFinish(editor, Catalog, key!));
    Assert.Throws<ArgumentException>("key", () => CatalogEntries.AddEntityType(editor, Catalog, "door"));
    Assert.Throws<ArgumentException>("key", () => CatalogEntries.AddAsset(editor, Catalog, "sofa"));
    Assert.Equal(count, editor.Map.Strings.Count);
  }
}
