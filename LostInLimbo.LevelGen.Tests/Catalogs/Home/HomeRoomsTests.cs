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
  private const int LivingDoor = 1, BathDoor = 2, RowMin = 3, RowMax = 4, LargeWindow = 5, SmallWindow = 6;

  /// <summary>Height of the storey and size of the rooms along Y, cells.</summary>
  private const int Height = 3, Depth = 4;

  /// <summary>Planes along X between which the living room, the hall and the bathroom lie.</summary>
  private const int LivingX = 0, HallX = 4, BathX = 6, EndX = 9;

  /// <summary>
  /// A storey with a living room, a hall and a bathroom side by side: outer walls around, partitions between them, a door in each partition
  /// (the bathroom's with a lock marker), two joined windows with curtains, a large and a small window, and the start's marker.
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
    AddDoor(editor, new LilFaceRect(EnDimension.X, BathX, 2, 0, 1, Height), "home.door.bathroom", "home.marker.lock");

    // Windows look outside, so on the plane Y = 0 their front is side A and they are turned round: a model's −X end is at +U.
    AddWindow(editor, 1, 1, 2, "home.window.1x2", new JoinedSides(Min: false, Max: true), "home.dress.curtains");
    AddWindow(editor, 2, 1, 2, "home.window.1x2", new JoinedSides(Min: true, Max: false), "home.dress.curtains");
    editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(RowMin), B = LilMapObjectRef.Opening(RowMax) });
    AddWindow(editor, 4, 1, 2, "home.window.2x2", default, "home.dress.blinds", sizeU: 2);
    AddWindow(editor, 7, 2, 1, "home.window.small", default, null);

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
    var spec = Placed(editor, rect, EnOpeningKind.Doorway, key, EnFaceSide.A, default, EnOpeningAlign.Middle);
    if (marker is not null) spec = spec with { DressingFront = marker, DressingFrontDepth = DressingDepth(spec, marker, default, isBack: false) };
    var reservations = Clearances.Of(editor, HomeCatalog.Shared, spec, key, spec.Front);
    Assert.Equal(2, reservations.Count);
    var door = LilMapObjectRef.Opening(editor.AddOpening(spec));
    foreach (var reservation in reservations)
      editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = door, B = LilMapObjectRef.Entity(editor.AddEntity(reservation)) });
  }

  /// <summary>Cut a window in the outer wall on the plane Y = 0.</summary>
  private static void AddWindow(LevelMapEditor editor, int u, int z, int sizeV, string key, JoinedSides joined, string? dressing, int sizeU = 1)
  {
    var align = joined.Min == joined.Max ? EnOpeningAlign.Middle : joined.Min ? EnOpeningAlign.Min : EnOpeningAlign.Max;
    var spec = Placed(editor, new LilFaceRect(EnDimension.Y, 0, u, z, sizeU, sizeV), EnOpeningKind.Window, key, EnFaceSide.A, joined, align);
    editor.AddOpening(dressing is null ? spec : spec with { DressingBack = dressing, DressingBackDepth = DressingDepth(spec, dressing, joined, isBack: true) });
  }

  /// <summary>How far a dressing stands out of the wall.</summary>
  private static float DressingDepth(LilOpeningSpec spec, string key, JoinedSides joined, bool isBack) =>
    OpeningParts.DressingDepth(HomeCatalog.Shared.Assets.Assets, key, joined, PanelFrame.IsTurned(spec.Rect.Axis, spec.Front), isBack, spec.Mirrored);

  /// <summary>An opening standing where its size and the walls around leave it; the first four openings name no asset.</summary>
  private static LilOpeningSpec Placed(LevelMapEditor editor, LilFaceRect rect, EnOpeningKind kind, string key, EnFaceSide front,
    JoinedSides joined, EnOpeningAlign align)
  {
    var (map, assets) = (editor.Map, HomeCatalog.Shared.Assets.Assets);
    var space = map.Spaces[0];
    var isTurned = PanelFrame.IsTurned(rect.Axis, front);
    var asset = assets[OpeningParts.Standing(assets, key, joined, isTurned, isMirrored: false)];
    var wall = map.BoundaryTypes[space.GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType];
    var slot = new OpeningSlot(kind, wall.Kind, wall.Thickness, rect.SizeU, rect.SizeV, OpeningMargins.Of(map, space, rect, kind));
    var inset = OpeningFit.Place(assets, asset, slot, align, turned: isTurned);
    Assert.True(inset is not null, $"{key} doesn't fit {rect}.");
    return new LilOpeningSpec
    {
      SpaceId = space.Id, Rect = rect, Kind = kind, Inset = inset.Value, FrameProtrusion = asset.FrameProtrusion,
      PassableFrom = EnOpeningPass.Both, Front = front,
      Asset = map.Openings.Count < RowMax ? null : key,
    };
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
    Assert.All(new[] { "wall", "slab", "fill", "filler", "seam.threshold" }, key => Assert.Contains($"home.geo.{key}", keys));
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
    void AssertHas(int id, params string[] keys) =>
      Assert.Superset(keys.ToHashSet(), RealizerMaps.PiecesOfOpening(map, id).Select(piece => RealizerMaps.KeyOf(map, piece)).ToHashSet());

    // Assert: The door between rooms and that of the bathroom, each with all its parts.
    AssertHas(LivingDoor, "home.door.interior", "home.door.interior.back", "home.door.interior.lining", "home.door.interior.leaf", "home.door.interior.handle");
    AssertHas(BathDoor, "home.door.bathroom", "home.door.interior.back", "home.door.interior.lining", "home.door.bathroom.leaf", "home.door.bathroom.handle",
      "home.marker.lock");

    // Assert: The ends of a row, each with its sill and curtains, and the windows chosen by name.
    AssertHas(RowMin, "home.window.1x2.right", "home.window.1x2.sill", "home.dress.curtains");
    AssertHas(RowMax, "home.window.1x2.left", "home.window.1x2.sill", "home.dress.curtains");
    AssertHas(LargeWindow, "home.window.2x2", "home.window.2x2.sill", "home.dress.blinds");
    AssertHas(SmallWindow, "home.window.small");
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
