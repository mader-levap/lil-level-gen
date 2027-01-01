using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Catalogs.Home;

/// <summary>Tests home's catalog the whole way: a small flat made by hand, realized with every era and validated.</summary>
public sealed class HomeRoomsTests
{
  #region The flat

  /// <summary>Ids of the openings, in the order they are cut. The first four take the default asset of their place.</summary>
  private const int LivingDoor = 1, BathDoor = 2, RowMin = 3, RowMax = 4, LargeWindow = 5, HighWindow = 6;

  /// <summary>Height of the storey and size of the rooms along Y, cells.</summary>
  private const int Height = 3, Depth = 4;

  /// <summary>Planes along X between which the living room, the hall and the bathroom lie.</summary>
  private const int LivingX = 0, HallX = 4, BathX = 6, EndX = 9;

  /// <summary>
  /// A storey with a living room, a hall and a bathroom side by side: outer walls around, partitions between them, a door in each partition
  /// (the bathroom's with a lock marker), two joined windows with curtains, a large window and one under the ceiling, and the start's marker.
  /// </summary>
  private static LevelMapEditor Flat()
  {
    var (editor, catalog) = (new LevelMapEditor(new LilMap(), 1), HomeCatalog.Shared);
    var space = editor.AddSpace();
    var flat = editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = HomeCatalog.ThemeKey, Subtheme = HomeCatalog.Block, Tags = ["s.flat"] });
    foreach (var (zone, min, max) in new[] { ("living", LivingX, HallX), ("hall", HallX, BathX), ("bathroom", BathX, EndX) })
      editor.FillOwners(space, new LilBox(new LilPoint(min, 0, 0), new LilPoint(max - min, Depth, Height)),
        editor.AddArea(new LilAreaSpec { SpaceId = space, ParentId = flat, Zone = zone, Tags = ["s.room"] }));

    // No finishes: realization takes the defaults of each place.
    void Fill(string type, EnDimension axis, int plane, int sizeU, int sizeV) =>
      editor.FillFaces(space, new LilFaceRect(axis, plane, 0, 0, sizeU, sizeV), new LilFace(CatalogEntries.AddBoundaryType(editor, catalog, type), 0, 0, 0));
    Fill("slab.floor", EnDimension.Z, 0, EndX, Depth);
    Fill("slab.roof", EnDimension.Z, Height, EndX, Depth);
    foreach (var plane in new[] { LivingX, EndX }) Fill("wall.exterior", EnDimension.X, plane, Depth, Height);
    foreach (var plane in new[] { 0, Depth }) Fill("wall.exterior", EnDimension.Y, plane, EndX, Height);
    foreach (var plane in new[] { HallX, BathX }) Fill("wall.partition", EnDimension.X, plane, Depth, Height);

    AddDoor(editor, new LilFaceRect(EnDimension.X, HallX, 1, 0, 1, Height), "home.door.interior");
    AddDoor(editor, new LilFaceRect(EnDimension.X, BathX, 2, 0, 1, Height), "home.door.bathroom", "shared.marker.lock");

    // Windows look outside, so on the plane Y = 0 their front is side A and they are turned round: a model's −X end is at +U.
    AddWindow(editor, 1, 1, 2, "home.window.1x2", new JoinedSides(Min: false, Max: true), "home.dress.curtains");
    AddWindow(editor, 2, 1, 2, "home.window.1x2", new JoinedSides(Min: true, Max: false), "home.dress.curtains");
    OpeningPlacing.Join(editor, RowMin, RowMax);
    AddWindow(editor, 4, 1, 2, "home.window.2x2", default, "home.dress.blinds", sizeU: 2);
    AddWindow(editor, 6, 2, 1, "home.window.high", default, null, sizeU: 3);

    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Poi, PoiId = new Guid(1, 0, 0, new byte[8]), Type = CatalogEntries.AddEntityType(editor, catalog, "debug.poi.start"), SpaceId = space,
      Position = new Vector3(1.5f, 2.5f, 0f), Anchor = new LilPoint(1, 2, 0), Mount = EnMount.Floor, Rotation = Quaternion.Identity,
    });
    return editor;
  }

  /// <summary>Cut a door with the space it needs on both sides, bound to it. It opens toward +X and is locked from its front.</summary>
  private static void AddDoor(LevelMapEditor editor, LilFaceRect rect, string key, string? marker = null)
  {
    var spec = Placed(editor, rect, EnOpeningKind.Doorway, key, default);
    if (marker is not null) spec = OpeningPlacing.Dress(HomeCatalog.Shared, spec, marker, isBack: false);
    var reservations = Clearances.Of(editor, HomeCatalog.Shared, spec, key, spec.Front);
    Assert.Equal(2, reservations.Count);
    var door = LilMapObjectRef.Opening(editor.AddOpening(spec));
    foreach (var reservation in reservations)
      editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = door, B = LilMapObjectRef.Entity(editor.AddEntity(reservation)) });
  }

  /// <summary>Cut a window in the outer wall on the plane Y = 0.</summary>
  private static void AddWindow(LevelMapEditor editor, int u, int z, int sizeV, string key, JoinedSides joined, string? dressing, int sizeU = 1)
  {
    var spec = Placed(editor, new LilFaceRect(EnDimension.Y, 0, u, z, sizeU, sizeV), EnOpeningKind.Window, key, joined);
    editor.AddOpening(dressing is null ? spec : OpeningPlacing.Dress(HomeCatalog.Shared, spec, dressing, isBack: true, joined));
  }

  /// <summary>An opening with its front toward side A, standing where its size and the walls around leave it; the first four name no asset.</summary>
  private static LilOpeningSpec Placed(LevelMapEditor editor, LilFaceRect rect, EnOpeningKind kind, string key, JoinedSides joined)
  {
    var map = editor.Map;
    var spec = OpeningPlacing.Fit(map, HomeCatalog.Shared, map.Spaces[0].Id, rect, kind, key, EnFaceSide.A, joined, OpeningPlacing.AlignToward(joined));
    Assert.True(spec is not null, $"{key} doesn't fit {rect}.");
    return map.Openings.Count < RowMax ? spec with { Asset = null } : spec;
  }

  #endregion

  /// <summary>Every era.</summary>
  public static TheoryData<string> Eras => new(HomeLooks.Eras);

  /// <summary>The flat, realized.</summary>
  private static LilMap Realized(string era)
  {
    var editor = Flat();
    Assert.True(MapRealizer.Realize(editor, HomeCatalog.Shared, HomeLooks.StyleOf(era)), "Nothing was realized.");
    return editor.Map;
  }

  [Theory]
  [MemberData(nameof(Eras))]
  public void Flat_IsRealizedWithoutGaps(string era)
  {
    // Act: Realize it.
    var map = Realized(era);

    // Assert: Every piece has an asset of the catalog, and nothing stands in for a missing one.
    var keys = map.Pieces.Select(piece => RealizerMaps.KeyOf(map, piece)).Distinct().ToList();
    Assert.DoesNotContain(DebugKeys.Missing, keys);
    Assert.All(keys, key => Assert.True(HomeCatalog.Shared.Assets.Assets.ContainsKey(key), $"\"{key}\" isn't in the catalog."));

    // Assert: All kinds of structure are there.
    Assert.All(new[] { "wall", "slab", "fill", "filler" }, key => Assert.Contains($"home.geo.{key}", keys));

    // Assert: No thresholds. The bathroom's floor meets the hall's under its door, with a strip right on them.
    Assert.DoesNotContain("home.geo.seam.threshold", keys);
    var strip = Assert.Single(map.Pieces, piece => RealizerMaps.KeyOf(map, piece) == "home.geo.seam.floor" && piece.Position.X == BathX);
    Assert.Equal(HomeCatalog.Shared.Assets.BoundaryTypes["slab.floor"].Thickness / 2, strip.Position.Z);
  }

  [Theory]
  [MemberData(nameof(Eras))]
  public void Flat_IsValid(string era)
  {
    // Act: Validate the realized map, also against the catalog.
    var result = new MapValidator(Realized(era), CnfValidMapOpt.Default with { MaxIssuesPerCode = 0 }, HomeCatalog.Shared).Validate();

    // Assert: Neither errors nor warnings.
    IssueAssert.Clean(result);
  }

  [Fact]
  public void Openings_TakeTheAssetsOfTheirPlace()
  {
    // Act: Realize the flat, whose doors and joined windows name no asset.
    var map = Realized("modern");
    void AssertHas(int id, params string[] keys)
    {
      // Which leaf a door has is drawn; one with glass counts as the plain one.
      const string glass = ".leaf.glass", plain = ".leaf";
      var found = RealizerMaps.PiecesOfOpening(map, id).Select(piece => RealizerMaps.KeyOf(map, piece))
        .Select(key => key.EndsWith(glass, StringComparison.Ordinal) ? key[..^glass.Length] + plain : key).ToHashSet();
      Assert.Superset(keys.ToHashSet(), found);
    }

    // Assert: The door between rooms and that of the bathroom, each with all its parts.
    AssertHas(LivingDoor, "home.door.interior", "home.door.interior.back", "home.door.interior.lining", "home.door.interior.leaf", "home.door.interior.handle");
    AssertHas(BathDoor, "home.door.bathroom", "home.door.interior.back", "home.door.interior.lining", "home.door.bathroom.leaf", "home.door.bathroom.handle",
      "shared.marker.lock");

    // Assert: The ends of a row, each with its sill and curtains, and the windows chosen by name.
    AssertHas(RowMin, "home.window.1x2.right", "home.window.1x2.sill", "home.dress.curtains");
    AssertHas(RowMax, "home.window.1x2.left", "home.window.1x2.sill", "home.dress.curtains");
    AssertHas(LargeWindow, "home.window.2x2", "home.window.2x2.sill", "home.window.2x2.casement.left", "home.window.2x2.handle.left",
      "home.window.2x2.casement.right", "home.window.2x2.handle.right", "home.dress.blinds");
    AssertHas(HighWindow, "home.window.high", "home.window.high.casement", "home.window.high.handle");
  }

  [Fact]
  public void Eras_LookDifferent()
  {
    // Act: Finishes used by the flat, by era.
    var looks = HomeLooks.Eras.ToDictionary(era => era, era =>
    {
      var map = Realized(era);
      return map.Pieces.SelectMany(piece => new[] { piece.Materials.M0, piece.Materials.M1, piece.Materials.M2 })
        .Select(finish => RealizerMaps.FinishKey(map, finish)).ToHashSet();
    });

    // Assert: Each has its own walls, and in every one the bathroom keeps its tiles.
    Assert.Contains("home.fin.wall.paint.white", looks["modern"]);
    Assert.Contains("home.fin.wall.wallpaper.soviet", looks["soviet"]);
    Assert.Contains("home.fin.wall.wallpaper.damask", looks["old"]);
    Assert.All(looks, look => Assert.True(look.Value.Contains("home.fin.wall.tile.white.small"), $"No tiles in the era {look.Key}."));
  }
}
