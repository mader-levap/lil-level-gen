using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts;

/// <summary>Tests the reservations of the clearances of items and openings, with the real editor as the judge.</summary>
public sealed class ClearancesTests
{
  #region Helpers

  /// <summary>
  /// A space owning cells (0..7, 0..7, 0..3), with a slab floor on plane Z = 0. Everything outside is unowned.
  /// </summary>
  private sealed class Scene
  {
    /// <summary>The space.</summary>
    public const int Space = 1;

    /// <summary>The editor.</summary>
    public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

    /// <summary>A wall type that blocks movement, one that doesn't, and the slab.</summary>
    private readonly ushort _wall, _curtain, _slab;

    /// <summary>Create the scene.</summary>
    public Scene()
    {
      Editor.AddSpace();
      Editor.FillOwners(Space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(8, 8, 4)), Editor.AddArea(new LilAreaSpec { SpaceId = Space, Tags = ["s.room"] }));
      _wall = Type("wall", EnBoundaryKind.Wall, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable);
      _curtain = Type("curtain", EnBoundaryKind.Wall, EnBoundaryFlags.BlocksSight);
      _slab = Type("slab", EnBoundaryKind.Slab, EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable);
      Slab(new LilFaceRect(EnDimension.Z, 0, 0, 0, 8, 8));
    }

    /// <summary>Build a wall.</summary>
    public void Wall(LilFaceRect rect, bool blocks = true) => Editor.FillFaces(Space, rect, new LilFace(blocks ? _wall : _curtain, 0, 0, 0));

    /// <summary>Build a slab.</summary>
    public void Slab(LilFaceRect rect) => Editor.FillFaces(Space, rect, new LilFace(_slab, 0, 0, 0));

    /// <summary>Spec of an item of an asset, whose type is added.</summary>
    public LilEntitySpec Item(ThmCatalog catalog, string key, Vector3 position, LilPoint anchor, EnMount mount, Quaternion rotation) => new()
    {
      Kind = EnEntityKind.Prop, Type = CatalogEntries.AddEntityType(Editor, catalog, key), SpaceId = Space, Position = position, Anchor = anchor, Mount = mount,
      Rotation = rotation,
    };

    /// <summary>The cells a spec covers.</summary>
    public LilBox Cells(LilEntitySpec spec) => EntityFootprint.Cells(
      new LilEntity { Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor, Mount = spec.Mount }, Editor.Map.EntityTypes[spec.Type]);

    /// <summary>Key of a spec's type.</summary>
    public string Key(LilEntitySpec spec) => Editor.Map.Strings[Editor.Map.EntityTypes[spec.Type].Key];

    /// <summary>Add a boundary type 0.2 m thick.</summary>
    private ushort Type(string key, EnBoundaryKind kind, EnBoundaryFlags flags) =>
      Editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = key, Kind = kind, Flags = flags, Thickness = 0.2f });
  }

  /// <summary>
  /// A catalog with a wardrobe that keeps the next cell in front clear, a painting that keeps the wall beside it bare, and one
  /// opening asset per given clearance.
  /// </summary>
  private static ThmCatalog Catalog(ThmOpeningClearance? clearance = null) => ThmCatalog.CreateUnchecked(new ThmAssets
  {
    Assets = new Dictionary<string, ThmAsset>
    {
      // 1 x 0.6 m, pivot at the middle of its bottom.
      ["wardrobe"] = new()
      {
        Kind = EnThmAssetKind.Entity, Occupancy = EnOccupancy.Body, BoxMin = new Vector3(-0.45f, -0.3f, 0f), BoxMax = new Vector3(0.45f, 0.3f, 1.8f),
        Clearance = [new ThmClearance { BoxMin = new Vector3(-0.35f, 0.85f, 0.15f), BoxMax = new Vector3(0.35f, 1.55f, 1.85f) }],
      },
      // Pivot on the wall, front +Y; keeps the wall in the next cell at its +X side bare, and the volume before it free.
      ["painting"] = new()
      {
        Kind = EnThmAssetKind.Entity, Occupancy = EnOccupancy.Surface, BoxMin = new Vector3(-0.3f, 0f, -0.3f), BoxMax = new Vector3(0.3f, 0.05f, 0.3f),
        Clearance =
        [
          new ThmClearance { BoxMin = new Vector3(0.7f, 0f, -0.2f), BoxMax = new Vector3(1.3f, 0.02f, 0.2f), Occupancy = EnOccupancy.Surface },
          new ThmClearance { BoxMin = new Vector3(-0.3f, 0.2f, -0.3f), BoxMax = new Vector3(0.3f, 0.8f, 0.3f) },
        ],
      },
      // Pivot on the wall, front +X; keeps the wall in the next cell at its +Y side bare.
      ["plaque"] = new()
      {
        Kind = EnThmAssetKind.Entity, Occupancy = EnOccupancy.Surface, BoxMin = new Vector3(0f, -0.3f, -0.3f), BoxMax = new Vector3(0.05f, 0.3f, 0.3f),
        Clearance = [new ThmClearance { BoxMin = new Vector3(0f, 0.7f, -0.2f), BoxMax = new Vector3(0.02f, 1.3f, 0.2f), Occupancy = EnOccupancy.Surface }],
      },
      ["door"] = new() { Kind = EnThmAssetKind.Opening, OpeningClearance = clearance },
    },
  }, new ThmDegeneration(), []);

  /// <summary>Spec of an opening without margins at its edges.</summary>
  private static LilOpeningSpec Opening(LilFaceRect rect, LilInset inset = default) =>
    new() { SpaceId = Scene.Space, Rect = rect, Kind = EnOpeningKind.Doorway, Inset = inset, PassableFrom = EnOpeningPass.Both };

  /// <summary>A doorway 1 × 2 on plane X = 4, between cells (3, 3) and (4, 3).</summary>
  private static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 3, 0, 1, 2);

  /// <summary>The cells kept clear for the door, as text: <c>min size</c> per reservation.</summary>
  private static string Kept(Scene scene, LilOpeningSpec opening, ThmOpeningClearance clearance, EnFaceSide front = EnFaceSide.A) =>
    string.Join(" | ", Clearances.Of(scene.Editor, Catalog(clearance), opening, "door", front).Select(scene.Cells)
      .Select(cells => $"{cells.Min.X},{cells.Min.Y},{cells.Min.Z} {cells.Size.X}x{cells.Size.Y}x{cells.Size.Z}"));

  #endregion

  #region Items

  [Theory]
  [InlineData(EnDir.N, 0, 1)]
  [InlineData(EnDir.E, 1, 0)]
  [InlineData(EnDir.S, 0, -1)]
  [InlineData(EnDir.W, -1, 0)]
  public void Of_AnItem_KeepsTheCellsInFrontClear_InEveryDirection(EnDir direction, int x, int y)
  {
    // Arrange: A wardrobe in the middle of the room, its back at the edge of its cell.
    var (scene, catalog) = (new Scene(), Catalog());
    var item = scene.Item(catalog, "wardrobe", new Vector3(3.5f - 0.2f * x, 3.5f - 0.2f * y, 0f), new LilPoint(3, 3, 0), EnMount.Floor, MapRules.YawToward(direction));

    // Act: Get its reservation.
    var reservation = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<LilEntitySpec>>(Clearances.Of(scene.Editor, catalog, item, "wardrobe")));

    // Assert: Two cells high before its front, accepted by the editor together with the item.
    Assert.Equal("reserve.clearance.wardrobe.0", scene.Key(reservation));
    Assert.Equal(new LilBox(new LilPoint(3 + x, 3 + y, 0), new LilPoint(1, 1, 2)), scene.Cells(reservation));
    Assert.True(reservation is { Kind: EnEntityKind.Reserve, Mount: EnMount.None }, "A body reservation has no mount.");
    AssertFitsTogether(scene, item, reservation);
  }

  [Fact]
  public void Of_AnItem_LeavesTheBoxWhereTheAssetPutsIt()
  {
    // Arrange: A turned wardrobe.
    var (scene, catalog) = (new Scene(), Catalog());
    var item = scene.Item(catalog, "wardrobe", new Vector3(3.3f, 3.5f, 0f), new LilPoint(3, 3, 0), EnMount.Floor, MapRules.YawToward(EnDir.E));

    // Act: Get the reservation's box in the world.
    var reservation = Clearances.Of(scene.Editor, catalog, item, "wardrobe")![0];
    var (min, max) = EntityFootprint.WorldBox(new LilEntity { Position = reservation.Position, Rotation = reservation.Rotation }, scene.Editor.Map.EntityTypes[reservation.Type]);

    // Assert: The asset's box turned about the item's pivot, not about its own.
    Assert.True(Vector3.Distance(min, new Vector3(4.15f, 3.15f, 0.15f)) < 1e-4f && Vector3.Distance(max, new Vector3(4.85f, 3.85f, 1.85f)) < 1e-4f, $"Box {min} to {max}.");
  }

  [Theory]
  [InlineData(EnDir.N, 0, 1, EnDimension.Y, 4)]
  [InlineData(EnDir.E, 1, 0, EnDimension.X, 4)]
  [InlineData(EnDir.S, 0, -1, EnDimension.Y, 3)]
  [InlineData(EnDir.W, -1, 0, EnDimension.X, 3)]
  public void Of_AnItemFacingAWall_IsNull(EnDir direction, int x, int y, EnDimension axis, int plane)
  {
    // Arrange: A wall right before the wardrobe's front, with an owned cell behind it that could be reserved.
    var (scene, catalog) = (new Scene(), Catalog());
    var wall = new LilFaceRect(axis, plane, 3, 0, 1, 2);
    scene.Wall(wall);
    var item = scene.Item(catalog, "wardrobe", new Vector3(3.5f - 0.2f * x, 3.5f - 0.2f * y, 0f), new LilPoint(3, 3, 0), EnMount.Floor, MapRules.YawToward(direction));

    // Act/Assert: The space behind the wall isn't in front of the wardrobe; a boundary one can walk through is no wall.
    Assert.Null(Clearances.Of(scene.Editor, catalog, item, "wardrobe"));
    scene.Wall(wall, blocks: false);
    Assert.NotNull(Clearances.Of(scene.Editor, catalog, item, "wardrobe"));
  }

  [Fact]
  public void Of_AnItemFacingTheVoid_IsRefusedByTheEditor()
  {
    // Arrange: A wardrobe in the last row, facing out.
    var (scene, catalog) = (new Scene(), Catalog());
    var item = scene.Item(catalog, "wardrobe", new Vector3(3.5f, 7.3f, 0f), new LilPoint(3, 7, 0), EnMount.Floor, Quaternion.Identity);

    // Act/Assert: The reservation is offered, but can't be added.
    var reservation = Assert.Single(Clearances.Of(scene.Editor, catalog, item, "wardrobe")!);
    Assert.NotEmpty(scene.Editor.FindEntityConflicts(reservation));
  }

  [Theory]
  [InlineData(EnMount.YMinus, EnDir.N, 1, 0, ".y")] // on the wall Y = 3, looking north: +X is east
  [InlineData(EnMount.YPlus, EnDir.S, -1, 0, ".y")]
  [InlineData(EnMount.XMinus, EnDir.E, 0, -1, ".y")]
  [InlineData(EnMount.XPlus, EnDir.W, 0, 1, ".y")]
  public void Of_AMountedItem_PutsSurfaceBoxesOnItsMount(EnMount mount, EnDir facing, int x, int y, string suffix)
  {
    // Arrange: A painting in cell (3, 3, 1) on one of four walls around the cell, each long enough for the bare part beside it.
    var (scene, catalog) = (new Scene(), Catalog());
    var (face, side) = FaceAddressing.FaceOf(new LilPoint(3, 3, 1), mount);
    scene.Wall(new LilFaceRect(face.Axis, FaceAddressing.FromPoint(face.Axis, face.Cell).Plane, 2, 0, 3, 3));
    var position = new Vector3(3.5f, 3.5f, 1.5f) + DrawnFit.Outward(mount) / 2;
    var item = scene.Item(catalog, "painting", position, new LilPoint(3, 3, 1), mount, MapRules.YawToward(facing));

    // Act: Get both reservations.
    var reservations = Clearances.Of(scene.Editor, catalog, item, "painting")!;

    // Assert: The first hangs on the same wall in the next cell; the second stands free before the painting.
    Assert.Equal(["reserve.clearance.painting.0" + suffix, "reserve.clearance.painting.1"], reservations.Select(scene.Key));
    Assert.Equal((mount, new LilPoint(3 + x, 3 + y, 1)), (reservations[0].Mount, reservations[0].Anchor));
    Assert.Equal(DrawnFit.Get(position, face.Axis), DrawnFit.Get(reservations[0].Position, face.Axis));
    Assert.Equal((EnMount.None, new LilPoint(3, 3, 1)), (reservations[1].Mount, reservations[1].Anchor));
    Assert.True(side == (DrawnFit.IsPositive(mount) ? EnFaceSide.A : EnFaceSide.B), "The painting hangs on the side facing its cell.");
    Assert.Empty(scene.Editor.FindEntityConflicts(reservations[0]));
    Assert.Empty(scene.Editor.FindEntityConflicts(reservations[1]));
  }

  [Fact]
  public void Of_AnItemLyingOnTheFloor_NamesAnotherAxis()
  {
    // Arrange: The painting on its back: its +Y points up.
    var (scene, catalog) = (new Scene(), Catalog());
    var item = scene.Item(catalog, "painting", new Vector3(3.5f, 3.5f, 0f), new LilPoint(3, 3, 0), EnMount.Floor,
      Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2));

    // Act: Get the reservation of the bare part.
    var reservation = Clearances.Of(scene.Editor, catalog, item, "painting")![0];

    // Assert: The local axis across the floor is still Y, and the reservation lies on the floor.
    Assert.Equal("reserve.clearance.painting.0.y", scene.Key(reservation));
    Assert.Equal((EnMount.Floor, 0f, new LilPoint(4, 3, 0)), (reservation.Mount, reservation.Position.Z, reservation.Anchor));
    Assert.Empty(scene.Editor.FindEntityConflicts(reservation));

    // Assert: Standing upright on the floor, the axis is Z, so the type must be another one.
    var upright = item with { Rotation = Quaternion.Identity };
    Assert.Equal("reserve.clearance.painting.0.z", scene.Key(Clearances.Of(scene.Editor, catalog, upright, "painting")![0]));
  }

  [Fact]
  public void Of_AMountedItemWhoseFrontIsLocalX_NamesThatAxis()
  {
    // Arrange: A plaque in cell (3, 3, 1), unturned, on the wall on plane X = 3.
    var (scene, catalog) = (new Scene(), Catalog());
    scene.Wall(new LilFaceRect(EnDimension.X, 3, 2, 0, 3, 3));
    var item = scene.Item(catalog, "plaque", new Vector3(3f, 3.5f, 1.5f), new LilPoint(3, 3, 1), EnMount.XMinus, Quaternion.Identity);

    // Act: Get its reservation.
    var reservation = Assert.Single(Clearances.Of(scene.Editor, catalog, item, "plaque")!);

    // Assert: The reservation hangs on the same wall in the next cell north.
    Assert.Equal("reserve.clearance.plaque.0.x", scene.Key(reservation));
    Assert.Equal((EnMount.XMinus, 3f, new LilPoint(3, 4, 1)), (reservation.Mount, reservation.Position.X, reservation.Anchor));
    Assert.Empty(scene.Editor.FindEntityConflicts(reservation));
  }

  [Fact]
  public void Of_AnAssetWithoutClearance_IsEmpty()
  {
    // Arrange: An asset without boxes, and an opening asset without depths.
    var scene = new Scene();
    var catalog = ThmCatalog.CreateUnchecked(new ThmAssets
    {
      Assets = new Dictionary<string, ThmAsset>
      {
        ["box"] = new() { Kind = EnThmAssetKind.Entity, Occupancy = EnOccupancy.Body, BoxMin = Vector3.Zero, BoxMax = Vector3.One },
        ["door"] = new() { Kind = EnThmAssetKind.Opening },
      },
    }, new ThmDegeneration(), []);
    var item = scene.Item(catalog, "box", new Vector3(3, 3, 0), new LilPoint(3, 3, 0), EnMount.Floor, Quaternion.Identity);

    // Act/Assert: Nothing to keep clear, which isn't the same as not fitting. A wrong kind of asset is refused.
    Assert.Empty(Clearances.Of(scene.Editor, catalog, item, "box")!);
    Assert.Empty(Clearances.Of(scene.Editor, catalog, Opening(DoorRect), "door"));
    Assert.Throws<ArgumentException>("key", () => Clearances.Of(scene.Editor, catalog, item, "door"));
    Assert.Throws<ArgumentException>("key", () => Clearances.Of(scene.Editor, catalog, Opening(DoorRect), "box"));
  }

  /// <summary>Check that the editor accepts an item with its reservation, in the order builders add them.</summary>
  private static void AssertFitsTogether(Scene scene, LilEntitySpec item, LilEntitySpec reservation)
  {
    Assert.Empty(scene.Editor.FindEntityConflicts(reservation));
    scene.Editor.AddEntity(reservation);
    Assert.Empty(scene.Editor.FindEntityConflicts(item));
    scene.Editor.AddEntity(item);
  }

  #endregion

  #region Openings

  [Theory]
  [InlineData(0.9f, 0f, EnFaceSide.A, "3,3,0 1x1x2")]
  [InlineData(0.9f, 0f, EnFaceSide.B, "4,3,0 1x1x2")]
  [InlineData(0f, 0.9f, EnFaceSide.A, "4,3,0 1x1x2")]
  [InlineData(1f, 1.2f, EnFaceSide.A, "3,3,0 1x1x2 | 4,3,0 2x1x2")] // front first; rounded up to whole cells
  [InlineData(1.2f, 1f, EnFaceSide.B, "4,3,0 2x1x2 | 3,3,0 1x1x2")]
  [InlineData(2.1f, 0f, EnFaceSide.A, "1,3,0 3x1x2")]
  [InlineData(100f, 100f, EnFaceSide.A, "0,3,0 4x1x2 | 4,3,0 4x1x2")] // up to the end of the owned space
  [InlineData(0f, 0f, EnFaceSide.A, "")]
  public void Of_AnOpening_KeepsWholeLayersClear_OnTheSideOfEachDepth(float front, float back, EnFaceSide frontSide, string expected)
  {
    // Act/Assert: Side A is toward minus.
    Assert.Equal(expected, Kept(new Scene(), Opening(DoorRect), new ThmOpeningClearance { Front = front, Back = back }, frontSide));
  }

  [Theory]
  [InlineData(0f, 0f, 0f, 0f, "1,2,0 1x3x3")]
  [InlineData(1f, 0f, 0f, 1.2f, "1,3,0 1x2x2")] // the clear area starts at the second column and ends in the second row
  [InlineData(0.9f, 0.5f, 1.1f, 0f, "1,2,0 1x2x3")]
  public void Of_AnOpening_CoversTheCellsOfItsOutline(float minU, float minV, float maxU, float maxV, string expected)
  {
    // Arrange: A hole 3 × 3 on plane X = 2 with a clear area somewhere in it.
    var opening = Opening(new LilFaceRect(EnDimension.X, 2, 2, 0, 3, 3), new LilInset(minU, minV, maxU, maxV)) with { Kind = EnOpeningKind.Hole };

    // Act/Assert: Only columns and rows the clear area overlaps.
    Assert.Equal(expected, Kept(new Scene(), opening, new ThmOpeningClearance { Front = 0.5f }));
  }

  [Theory]
  [InlineData("wall before the second layer", "3,3,0 1x1x2")]
  [InlineData("curtain between the layers", "2,3,0 2x1x2")]
  [InlineData("solid cell in the second layer", "3,3,0 1x1x2")]
  [InlineData("unowned cell in the second layer", "3,3,0 1x1x2")]
  [InlineData("slab inside the first layer", "")]
  [InlineData("solid cell in the first layer", "")]
  public void Of_AnOpening_StopsBeforeTheFirstLayerItCannotHold(string obstacle, string expected)
  {
    // Arrange: Something in the way of two layers on side A.
    var scene = new Scene();
    switch (obstacle)
    {
      case "wall before the second layer": scene.Wall(new LilFaceRect(EnDimension.X, 3, 3, 1, 1, 1)); break;
      case "curtain between the layers": scene.Wall(new LilFaceRect(EnDimension.X, 3, 3, 0, 1, 2), blocks: false); break;
      case "solid cell in the second layer": scene.Editor.SetCell(Scene.Space, new LilPoint(2, 3, 1), default(LilCell) with { Fill = EnCellFill.Solid }); break;
      case "unowned cell in the second layer": scene.Editor.FillOwners(Scene.Space, new LilBox(new LilPoint(2, 3, 0), new LilPoint(1, 1, 1)), 0); break;
      case "slab inside the first layer": scene.Slab(new LilFaceRect(EnDimension.Z, 1, 3, 3, 1, 1)); break;
      case "solid cell in the first layer": scene.Editor.SetCell(Scene.Space, new LilPoint(3, 3, 0), default(LilCell) with { Fill = EnCellFill.Solid }); break;
      default: throw new InvalidOperationException("Unknown obstacle.");
    }

    // Act/Assert: It shrinks instead of failing, down to nothing.
    Assert.Equal(expected, Kept(scene, Opening(DoorRect), new ThmOpeningClearance { Front = 1.5f }));
  }

  [Fact]
  public void Of_AnOpening_IgnoresFacesAroundItsLayers()
  {
    // Arrange: Walls and slabs all around both layers on side B, and the wall the opening is cut in.
    var scene = new Scene();
    scene.Wall(new LilFaceRect(EnDimension.X, 4, 0, 0, 8, 4));
    scene.Wall(new LilFaceRect(EnDimension.X, 6, 0, 0, 8, 4));
    scene.Wall(new LilFaceRect(EnDimension.Y, 3, 4, 0, 2, 2));
    scene.Wall(new LilFaceRect(EnDimension.Y, 4, 4, 0, 2, 2));
    scene.Slab(new LilFaceRect(EnDimension.Z, 2, 4, 3, 2, 1));

    // Act/Assert: A corridor exactly as large as the clearance holds it.
    Assert.Equal("4,3,0 2x1x2", Kept(scene, Opening(DoorRect), new ThmOpeningClearance { Back = 2f }));
  }

  [Fact]
  public void Of_AnOpeningAboveTheFloor_CoversTheRowsOfItsOutline()
  {
    // Arrange: An opening 3 × 2 on plane X = 2 that starts one row up, its clear area another row higher.
    var opening = Opening(new LilFaceRect(EnDimension.X, 2, 2, 1, 3, 2), new LilInset(0f, 1f, 0f, 0f));

    // Act/Assert: Only the top row for a hole; a doorway takes everything below it too.
    Assert.Equal("1,2,2 1x3x1", Kept(new Scene(), opening with { Kind = EnOpeningKind.Hole }, new ThmOpeningClearance { Front = 0.5f }));
    Assert.Equal("1,2,1 1x3x2", Kept(new Scene(), opening, new ThmOpeningClearance { Front = 0.5f }));
  }

  [Fact]
  public void Of_AHatch_KeepsTheCellsAboveAndBelowClear()
  {
    // Arrange: A hatch 2 × 1 in a slab on plane Z = 2.
    var scene = new Scene();
    scene.Slab(new LilFaceRect(EnDimension.Z, 2, 0, 0, 8, 8));

    // Act/Assert: Side A is below.
    Assert.Equal("3,3,1 2x1x1 | 3,3,2 2x1x2",
      Kept(scene, Opening(new LilFaceRect(EnDimension.Z, 2, 3, 3, 2, 1)), new ThmOpeningClearance { Front = 0.5f, Back = 1.5f }));
  }

  [Fact]
  public void Of_AnOpening_GivesReservationsTheEditorTakes_OfSharedTypes()
  {
    // Arrange: A wall with a door, both sides kept clear equally deep.
    var scene = new Scene();
    scene.Wall(new LilFaceRect(EnDimension.X, 4, 0, 0, 8, 4));

    // Act: Get the reservations.
    var reservations = Clearances.Of(scene.Editor, Catalog(new ThmOpeningClearance { Front = 0.9f, Back = 0.9f }), Opening(DoorRect), "door");

    // Assert: One type for both, named by its size; the editor adds them, and they claim no surface.
    Assert.Equal(2, reservations.Count);
    Assert.All(reservations, reservation => Assert.Equal("reserve.clearance.opening.700x700x1700", scene.Key(reservation)));
    foreach (var reservation in reservations)
    {
      Assert.Empty(scene.Editor.FindEntityConflicts(reservation));
      var entity = scene.Editor.Map.Entities[scene.Editor.AddEntity(reservation) - 1];
      Assert.All(EntityFootprint.Slots(entity, scene.Editor.Map.EntityTypes[entity.Type]), slot => Assert.Equal(EnMount.None, slot.Slot));
    }
  }

  /// <summary>World box of a reservation, rounded to centimeters.</summary>
  private static string BoxText(Scene scene, LilEntitySpec spec)
  {
    var type = scene.Editor.Map.EntityTypes[spec.Type];
    return FormattableString.Invariant($"{Text(spec.Position + type.BoxMin)} to {Text(spec.Position + type.BoxMax)}");

    static string Text(Vector3 point) => FormattableString.Invariant($"{point.X:0.00},{point.Y:0.00},{point.Z:0.00}");
  }

  [Theory]
  [InlineData(EnDimension.X, 0.1f, "3.20,3.15,0.15 to 3.85,3.85,2.18", "4.15,3.15,0.15 to 4.60,3.85,2.18")] // all sides cut at 15 cm
  [InlineData(EnDimension.X, 0.3f, "3.20,3.25,0.15 to 3.85,3.75,2.18", "4.15,3.25,0.15 to 4.60,3.75,2.18")]
  [InlineData(EnDimension.Y, 0.3f, "3.25,3.20,0.15 to 3.75,3.85,2.18", "3.25,4.15,0.15 to 3.75,4.60,2.18")]
  public void Of_ADoor_KeepsItsOutlineClear_AsDeepAsTheAssetSays(EnDimension axis, float side, string front, string back)
  {
    // Arrange: A doorway in a rect 1 × 3 with a frame 5 cm wide.
    var scene = new Scene();
    var opening = Opening(new LilFaceRect(axis, 4, 3, 0, 1, 3), new LilInset(side, 0f, side, 0.87f)) with { Frame = new LilInset(0.05f, 0f, 0.05f, 0.05f) };

    // Act: Get the reservations.
    var reservations = Clearances.Of(scene.Editor, Catalog(new ThmOpeningClearance { Front = 0.8f, Back = 0.6f }), opening, "door");

    // Assert: 15 cm off the wall's plane, the floor and the sides of the cells.
    Assert.Equal([front, back], reservations.Select(reservation => BoxText(scene, reservation)));
    Assert.All(reservations, reservation => Assert.Equal(EnOccupancy.Body | EnOccupancy.Exact, scene.Editor.Map.EntityTypes[reservation.Type].Occupancy));
  }

  [Fact]
  public void Of_AnOpeningOffItsMiddle_KeepsOnlyWhereItIs()
  {
    // Arrange: A hatch near one corner of its 2 × 2 cells.
    var scene = new Scene();
    var opening = Opening(new LilFaceRect(EnDimension.Z, 2, 3, 3, 2, 2), new LilInset(1.2f, 0.3f, 0.2f, 1.3f)) with { Kind = EnOpeningKind.Hatch };

    // Act/Assert: The box above it, in one cell.
    var reservation = Assert.Single(Clearances.Of(scene.Editor, Catalog(new ThmOpeningClearance { Back = 0.7f }), opening, "door"));
    Assert.Equal("4.20,3.30,2.15 to 4.80,3.70,2.70", BoxText(scene, reservation));
    Assert.Equal(LilBox.FromCell(new LilPoint(4, 3, 2)), scene.Cells(reservation));
  }

  [Fact]
  public void Of_AnOpeningWhereNothingIsLeft_KeepsNothing()
  {
    // Arrange: No deeper than the 15 cm kept off the wall, or a gap within 15 cm of its cell's side.
    var deep = new ThmOpeningClearance { Front = 0.9f };
    var gap = Opening(DoorRect, new LilInset(0.02f, 0f, 0.88f, 0f));

    // Act/Assert: No reservation.
    Assert.Equal("", Kept(new Scene(), Opening(DoorRect), new ThmOpeningClearance { Front = 0.15f }));
    Assert.Equal("", Kept(new Scene(), gap, deep));
  }

  [Fact]
  public void Of_AnOpeningWithoutAClearArea_Throws()
  {
    // Act/Assert: A frame wider than its margin, and insets that meet.
    Assert.Throws<ArgumentException>("opening",
      () => Kept(new Scene(), Opening(DoorRect) with { Frame = new LilInset(0.1f, 0f, 0f, 0f) }, new ThmOpeningClearance { Front = 1f }));
    Assert.Throws<ArgumentException>("opening", () => Kept(new Scene(), Opening(DoorRect, new LilInset(0.5f, 0f, 0.5f, 0f)), new ThmOpeningClearance { Front = 1f }));
  }

  #endregion
}
