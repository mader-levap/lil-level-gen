using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>Tests of <see cref="EntityFootprint"/>: world box, footprint cells and claimed slots.</summary>
public sealed class EntityFootprintTests
{
  #region Helpers

  /// <summary>Space of every test entity.</summary>
  private const int SpaceId = 1;

  /// <summary>A quarter turn counter-clockwise about Z (+Y becomes −X).</summary>
  private static readonly Quaternion QuarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);

  /// <summary>Entity in <see cref="SpaceId"/>.</summary>
  private static LilEntity Entity(Vector3 position, LilPoint anchor, EnMount mount = EnMount.None, Quaternion? rotation = null) =>
    new()
    {
      Id = 1, Kind = EnEntityKind.Prop, Type = 1, SpaceId = SpaceId, Position = position, Anchor = anchor, Mount = mount,
      Rotation = rotation ?? Quaternion.Identity,
    };

  /// <summary>Entity type with a local box.</summary>
  private static LilEntityType Type(Vector3 min, Vector3 max, EnOccupancy occupancy) =>
    new() { Id = 1, Key = 1, Box = new(min, max), Occupancy = occupancy };

  /// <summary>Cell box from min corner and size.</summary>
  private static LilBox Cells(int x, int y, int z, int sizeX = 1, int sizeY = 1, int sizeZ = 1) =>
    new(new LilPoint(x, y, z), new LilPoint(sizeX, sizeY, sizeZ));

  /// <summary>Slot in <see cref="SpaceId"/>.</summary>
  private static LilSlotRef Slot(int x, int y, int z, EnMount slot) => new(SpaceId, new LilPoint(x, y, z), slot);

  /// <summary>Asserts two vectors are equal within float rounding of a rotation.</summary>
  private static void AssertNear(Vector3 expected, Vector3 actual, string what)
  {
    Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"{what}: expected {expected}, got {actual}.");
  }

  /// <summary>A 2 × 2 m flat carpet, pivot at its center.</summary>
  private static readonly LilEntityType Carpet = Type(new Vector3(-1, -1, 0), new Vector3(1, 1, 0), EnOccupancy.Surface);

  /// <summary>A 0.4 × 0.4 × 1.7 m standing lamp, pivot at the bottom center.</summary>
  private static readonly LilEntityType Lamp = Type(new Vector3(-0.2f, -0.2f, 0), new Vector3(0.2f, 0.2f, 1.7f), EnOccupancy.Body);

  /// <summary>A 0.8 × 0.5 m flat painting, pivot at the bottom of its back; facing +Y.</summary>
  private static readonly LilEntityType Painting = Type(new Vector3(-0.4f, 0, 0), new Vector3(0.4f, 0, 0.5f), EnOccupancy.Surface);

  #endregion

  /// <summary>World box: rotation and translation of the local box.</summary>
  public sealed class WorldBoxTests
  {
    [Fact]
    public void WorldBox_IdentityRotation_IsLocalBoxMoved()
    {
      // Arrange: A lamp standing at (1.5, 1.5, 0).
      var entity = Entity(new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act: Get its world box.
      var (min, max) = EntityFootprint.WorldBox(entity, Lamp);

      // Assert: The local box moved to the position.
      AssertNear(new Vector3(1.3f, 1.3f, 0), min, "Min");
      AssertNear(new Vector3(1.7f, 1.7f, 1.7f), max, "Max");
    }

    [Fact]
    public void WorldBox_QuarterTurn_GrowsTowardMinusX()
    {
      // Arrange: A box growing toward +Y from its pivot, turned a quarter about Z.
      var type = Type(new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0.1f, 0.5f), EnOccupancy.Body);
      var entity = Entity(new Vector3(2, 1.5f, 0.5f), new LilPoint(1, 1, 0), EnMount.XPlus, QuarterTurn);

      // Act: Get its world box.
      var (min, max) = EntityFootprint.WorldBox(entity, type);

      // Assert: Depth now runs along −X, width along Y.
      AssertNear(new Vector3(1.9f, 1.0f, 0.5f), min, "Min");
      AssertNear(new Vector3(2.0f, 2.0f, 1.0f), max, "Max");
    }

    [Fact]
    public void WorldBox_OffQuarterRotation_IsLargerThanItem()
    {
      // Arrange: A 1 m cube turned 45° about Z.
      var type = Type(new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 1), EnOccupancy.Body);
      var entity = Entity(Vector3.Zero, default, rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4));

      // Act: Get its world box.
      var (min, max) = EntityFootprint.WorldBox(entity, type);

      // Assert: The diagonal spans the box (half extent √2 / 2); height unchanged.
      var half = MathF.Sqrt(2) / 2;
      AssertNear(new Vector3(-half, -half, 0), min, "Min");
      AssertNear(new Vector3(half, half, 1), max, "Max");
    }
  }

  /// <summary>Footprint cells, including the epsilon shrink and collapsed axes.</summary>
  public sealed class CellsTests
  {
    [Fact]
    public void Cells_SmallBoxInsideCell_CoversOneCell()
    {
      // Arrange: A 0.5 m cube standing in the middle of cell (1, 1, 0).
      var type = Type(new Vector3(-0.25f, -0.25f, 0), new Vector3(0.25f, 0.25f, 0.5f), EnOccupancy.Body);
      var entity = Entity(new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act/Assert: One cell.
      Assert.Equal(Cells(1, 1, 0), EntityFootprint.Cells(entity, type));
    }

    [Fact]
    public void Cells_BoxExactlyFillingCell_DoesNotLeak()
    {
      // Arrange: A box touching all six planes of cell (2, 3, 4).
      var type = Type(Vector3.Zero, Vector3.One, EnOccupancy.Body);
      var entity = Entity(new Vector3(2, 3, 4), new LilPoint(2, 3, 4));

      // Act/Assert: Only that cell.
      Assert.Equal(Cells(2, 3, 4), EntityFootprint.Cells(entity, type));
    }

    [Fact]
    public void Cells_BoxPastPlaneByMoreThanEpsilon_CoversNextCell()
    {
      // Arrange: A box reaching 0.02 m past the plane X = 3.
      var type = Type(Vector3.Zero, new Vector3(1.02f, 1, 1), EnOccupancy.Body);
      var entity = Entity(new Vector3(2, 3, 4), new LilPoint(2, 3, 4));

      // Act/Assert: Two cells along X.
      Assert.Equal(Cells(2, 3, 4, sizeX: 2), EntityFootprint.Cells(entity, type));
    }

    [Fact]
    public void Cells_FlatFloorCarpet_CoversAnchorLayer()
    {
      // Arrange: A 2 × 2 carpet on the floor plane Z = 0, centered on the corner (2, 2).
      var entity = Entity(new Vector3(2, 2, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act/Assert: Four cells in layer 0, not layer −1.
      Assert.Equal(Cells(1, 1, 0, 2, 2, 1), EntityFootprint.Cells(entity, Carpet));
    }

    [Fact]
    public void Cells_FlatCeilingCarpet_CoversAnchorLayerBelowPlane()
    {
      // Arrange: The carpet on the ceiling plane Z = 3 of layer 2.
      var entity = Entity(new Vector3(2, 2, 3), new LilPoint(1, 1, 2), EnMount.Ceiling);

      // Act/Assert: Layer 2, not layer 3.
      Assert.Equal(Cells(1, 1, 2, 2, 2, 1), EntityFootprint.Cells(entity, Carpet));
    }

    [Fact]
    public void Cells_FlatPaintingOnWallPlane_CoversAnchorCell()
    {
      // Arrange: A painting on the +X wall (plane X = 2) of cell (1, 1, 0), turned to face −X.
      var entity = Entity(new Vector3(2, 1.5f, 0.5f), new LilPoint(1, 1, 0), EnMount.XPlus, QuarterTurn);

      // Act/Assert: The anchor cell, not the cell behind the wall.
      Assert.Equal(Cells(1, 1, 0), EntityFootprint.Cells(entity, Painting));
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(0, 0, -1)]
    [InlineData(1, 0, 0)]
    public void Cells_PointOnCellCorner_CoversAnchorCell(int x, int y, int z)
    {
      // Arrange: A point marker on the corner (1, 1, 0), shared by eight cells.
      var marker = Type(Vector3.Zero, Vector3.Zero, EnOccupancy.None);
      var entity = Entity(new Vector3(1, 1, 0), new LilPoint(x, y, z));

      // Act/Assert: Whichever of the eight is the anchor.
      Assert.Equal(Cells(x, y, z), EntityFootprint.Cells(entity, marker));
    }

    [Fact]
    public void Cells_CollapsedAxisAnchorNotNeighbor_TakesCellAbovePlane()
    {
      // Arrange: A point marker on the corner (1, 1, 0) with a far-away anchor.
      var marker = Type(Vector3.Zero, Vector3.Zero, EnOccupancy.None);
      var entity = Entity(new Vector3(1, 1, 0), new LilPoint(5, 5, 5));

      // Act/Assert: The cell above each plane.
      Assert.Equal(Cells(1, 1, 0), EntityFootprint.Cells(entity, marker));
    }

    [Fact]
    public void Cells_WronglyRotatedWallItem_MissesItsAnchor()
    {
      // Arrange: A 0.1 m deep wall item on the +X wall, turned the wrong way (it grows through the wall).
      var type = Type(new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0.1f, 0.5f), EnOccupancy.Body);
      var anchor = new LilPoint(1, 1, 0);
      var entity = Entity(new Vector3(2, 1.5f, 0.5f), anchor, EnMount.XPlus, Quaternion.Conjugate(QuarterTurn));

      // Act: Get the footprint.
      var cells = EntityFootprint.Cells(entity, type);

      // Assert: It lies behind the wall, so the anchor is not covered (the validator reports this).
      Assert.Equal(Cells(2, 1, 0), cells);
      Assert.False(cells.Contains(anchor), "The footprint should not cover the anchor.");
    }
  }

  /// <summary>Claimed slots: surface, body, the contact rule and the mount exemption.</summary>
  public sealed class SlotsTests
  {
    [Fact]
    public void Slots_FloorCarpet_ClaimsFloorSurfacesInOrder()
    {
      // Arrange: The 2 × 2 carpet on the floor.
      var entity = Entity(new Vector3(2, 2, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act/Assert: Four floor surfaces, cells in (Z, Y, X) order.
      Assert.Equal(
        [Slot(1, 1, 0, EnMount.Floor), Slot(2, 1, 0, EnMount.Floor), Slot(1, 2, 0, EnMount.Floor), Slot(2, 2, 0, EnMount.Floor)],
        EntityFootprint.Slots(entity, Carpet));
    }

    [Fact]
    public void Slots_LampOnCarpet_ClaimsVolumesOnlyAndSharesNothingWithCarpet()
    {
      // Arrange: A lamp in mid-cell on the floor, and the carpet under it.
      var lamp = Entity(new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor);
      var carpet = Entity(new Vector3(2, 2, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act: Get both slot sets.
      var lampSlots = EntityFootprint.Slots(lamp, Lamp);
      var carpetSlots = EntityFootprint.Slots(carpet, Carpet);

      // Assert: The lamp claims two volumes (the floor is its mounted face); no common slot.
      Assert.Equal([Slot(1, 1, 0, EnMount.None), Slot(1, 1, 1, EnMount.None)], lampSlots);
      Assert.Empty(lampSlots.Intersect(carpetSlots));
    }

    [Fact]
    public void Slots_CeilingLampWithSurfaceAndBody_ClaimsVolumeAndCeiling()
    {
      // Arrange: A lamp hanging 0.4 m from the ceiling of cell (1, 1, 2).
      var type = Type(new Vector3(-0.2f, -0.2f, -0.4f), new Vector3(0.2f, 0.2f, 0), EnOccupancy.Surface | EnOccupancy.Body);
      var entity = Entity(new Vector3(1.5f, 1.5f, 3), new LilPoint(1, 1, 2), EnMount.Ceiling);

      // Act/Assert: Volume first, then the ceiling surface.
      Assert.Equal([Slot(1, 1, 2, EnMount.None), Slot(1, 1, 2, EnMount.Ceiling)], EntityFootprint.Slots(entity, type));
    }

    [Fact]
    public void Slots_WardrobeAgainstWall_ClaimsWallNotFloor()
    {
      // Arrange: A 0.6 × 0.6 × 1.8 m wardrobe on the floor, 0.05 m from the −Y wall.
      var type = Type(new Vector3(-0.3f, -0.3f, 0), new Vector3(0.3f, 0.3f, 1.8f), EnOccupancy.Body);
      var entity = Entity(new Vector3(1.5f, 1.35f, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act/Assert: Volumes and the −Y wall of both layers.
      Assert.Equal(
        [Slot(1, 1, 0, EnMount.None), Slot(1, 1, 0, EnMount.YMinus), Slot(1, 1, 1, EnMount.None), Slot(1, 1, 1, EnMount.YMinus)],
        EntityFootprint.Slots(entity, type));
    }

    [Fact]
    public void Slots_HungWardrobeReachingFloor_ClaimsFloorNotCeiling()
    {
      // Arrange: A 2 m wardrobe hung from the ceiling of cell (1, 1, 1), reaching the floor of layer 0.
      var type = Type(new Vector3(-0.3f, -0.3f, -2), new Vector3(0.3f, 0.3f, 0), EnOccupancy.Body);
      var entity = Entity(new Vector3(1.5f, 1.5f, 2), new LilPoint(1, 1, 1), EnMount.Ceiling);

      // Act/Assert: Volumes and the floor; the ceiling is its mounted face.
      Assert.Equal([Slot(1, 1, 0, EnMount.None), Slot(1, 1, 0, EnMount.Floor), Slot(1, 1, 1, EnMount.None)], EntityFootprint.Slots(entity, type));
    }

    [Fact]
    public void Slots_FreeBodyTouchingFloor_ClaimsFloor()
    {
      // Arrange: The lamp, not mounted.
      var entity = Entity(new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0));

      // Act/Assert: Nothing is exempt, so it claims the floor it touches.
      Assert.Equal([Slot(1, 1, 0, EnMount.None), Slot(1, 1, 0, EnMount.Floor), Slot(1, 1, 1, EnMount.None)], EntityFootprint.Slots(entity, Lamp));
    }

    [Fact]
    public void Slots_PaintingsOnOppositeCorridorWalls_ShareNothing()
    {
      // Arrange: A 1 m corridor along Y at x = 1; a painting on each wall of cell (1, 0, 1).
      var west = Entity(new Vector3(1, 0.5f, 1), new LilPoint(1, 0, 1), EnMount.XMinus, Quaternion.Conjugate(QuarterTurn));
      var east = Entity(new Vector3(2, 0.5f, 1), new LilPoint(1, 0, 1), EnMount.XPlus, QuarterTurn);

      // Act: Get both slot sets.
      var westSlots = EntityFootprint.Slots(west, Painting);
      var eastSlots = EntityFootprint.Slots(east, Painting);

      // Assert: Each claims its own wall of the same cell.
      Assert.Equal([Slot(1, 0, 1, EnMount.XMinus)], westSlots);
      Assert.Equal([Slot(1, 0, 1, EnMount.XPlus)], eastSlots);
    }

    [Fact]
    public void Slots_TwoCellWardrobe_DoesNotClaimItsMiddleFace()
    {
      // Arrange: A 1.7 m wide wardrobe over cells x 1..2, clear of every wall and the ceiling.
      var type = Type(new Vector3(-0.85f, -0.3f, 0), new Vector3(0.85f, 0.3f, 1.8f), EnOccupancy.Body);
      var entity = Entity(new Vector3(2, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act: Get its slots.
      var slots = EntityFootprint.Slots(entity, type);

      // Assert: Four volumes, no face (the plane X = 2 lies inside it).
      Assert.Equal(4, slots.Count);
      Assert.All(slots, slot => Assert.Equal(EnMount.None, slot.Slot));
    }

    [Theory]
    [InlineData(1.34f, true)]   // gap 0.09 m
    [InlineData(1.36f, false)]  // gap 0.11 m
    public void Slots_ContactDistance_DecidesWallClaim(float y, bool claimsWall)
    {
      // Arrange: A 0.5 m crate on the floor, a little away from the −Y wall.
      var type = Type(new Vector3(-0.25f, -0.25f, 0), new Vector3(0.25f, 0.25f, 0.5f), EnOccupancy.Body);
      var entity = Entity(new Vector3(1.5f, y, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act: Get its slots.
      var slots = EntityFootprint.Slots(entity, type);

      // Assert: The wall is claimed only within the contact distance.
      Assert.True(slots.Contains(Slot(1, 1, 0, EnMount.YMinus)) == claimsWall, $"Wall claim should be {claimsWall} at y = {y}.");
    }

    [Fact]
    public void Slots_ExactlyAtTheContactDistance_ClaimsBothWalls_InEveryCell()
    {
      // Arrange: A 0.8 m wide shelf in the middle of a 1 m cell, so 0.1 m from the planes beside it, but for float rounding.
      var type = Type(new Vector3(-0.4f, -0.15f, 0), new Vector3(0.4f, 0.15f, 1.8f), EnOccupancy.Body);
      foreach (var cell in Enumerable.Range(-6, 13).Concat([-8000, 8000]))
        foreach (var along in new[] { EnDimension.X, EnDimension.Y })
          foreach (var turns in new[] { 0, 2 })
          {
            // Act: Get its slots, its width along X or Y, facing either way.
            var isAlongX = along == EnDimension.X;
            var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (turns + (isAlongX ? 0 : 1)) * MathF.PI / 2);
            var (anchor, position) = isAlongX
              ? (new LilPoint(cell, 0, 0), new Vector3(cell + 0.5f, 0.5f, 0))
              : (new LilPoint(0, cell, 0), new Vector3(0.5f, cell + 0.5f, 0));
            var faces = EntityFootprint.Slots(Entity(position, anchor, EnMount.Floor, rotation), type)
              .Select(slot => slot.Slot).Where(slot => slot != EnMount.None).Distinct().ToList();

            // Assert: Both walls it is that near to, whatever the cell; not the ones 0.35 m away.
            EnMount[] expected = isAlongX ? [EnMount.XMinus, EnMount.XPlus] : [EnMount.YMinus, EnMount.YPlus];
            Assert.True(faces.SequenceEqual(expected), $"Cell {cell} along {along}, {turns} quarter turns: claims {string.Join(", ", faces)}.");
          }
    }

    [Fact]
    public void Slots_QuarterTurnedWardrobe_ClaimsRotatedWall()
    {
      // Arrange: A wardrobe growing +Y from its back, turned to stand with its back 0.05 m from the +X wall.
      var type = Type(new Vector3(-0.3f, 0, 0), new Vector3(0.3f, 0.6f, 1.8f), EnOccupancy.Body);
      var entity = Entity(new Vector3(1.95f, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor, QuarterTurn);

      // Act/Assert: The +X wall of both layers.
      Assert.Equal(
        [Slot(1, 1, 0, EnMount.None), Slot(1, 1, 0, EnMount.XPlus), Slot(1, 1, 1, EnMount.None), Slot(1, 1, 1, EnMount.XPlus)],
        EntityFootprint.Slots(entity, type));
    }

    [Fact]
    public void Slots_SurfaceWithoutMountOrNoOccupancy_ClaimsNothing()
    {
      // Arrange: The carpet unmounted; a marker.
      var carpet = Entity(new Vector3(2, 2, 0), new LilPoint(1, 1, 0));
      var marker = Entity(new Vector3(1.5f, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor);

      // Act/Assert: No slots.
      Assert.Empty(EntityFootprint.Slots(carpet, Carpet));
      Assert.Empty(EntityFootprint.Slots(marker, Type(Vector3.Zero, Vector3.Zero, EnOccupancy.None)));
    }

    [Fact]
    public void Slots_SameInput_ProducesIdenticalData()
    {
      // Arrange: A turned wardrobe.
      var type = Type(new Vector3(-0.3f, 0, 0), new Vector3(0.3f, 0.6f, 1.8f), EnOccupancy.Surface | EnOccupancy.Body);
      var entity = Entity(new Vector3(1.95f, 1.5f, 0), new LilPoint(1, 1, 0), EnMount.Floor, QuarterTurn);

      // Act: Compute twice.
      var first = EntityFootprint.Slots(entity, type);
      var second = EntityFootprint.Slots(entity with { }, type with { });

      // Assert: Identical.
      Assert.Equal(first, second);
    }
  }

  /// <summary>Slots of a carried entity: none in its root's cells; the overload without a root refuses it.</summary>
  public sealed class CarriedSlotsTests
  {
    /// <summary>A dresser in cell (1, 0, 0), 0.9 m high.</summary>
    private static readonly LilEntity Dresser = Entity(new Vector3(1.5f, 0.5f, 0f), new LilPoint(1, 0, 0));

    /// <summary>The dresser's type.</summary>
    private static readonly LilEntityType DresserType = Type(new Vector3(-0.4f, -0.3f, 0f), new Vector3(0.4f, 0.3f, 0.9f), EnOccupancy.Body);

    /// <summary>A 0.6 m TV type.</summary>
    private static readonly LilEntityType TvType = Type(new Vector3(-0.3f, -0.05f, 0f), new Vector3(0.3f, 0.05f, 0.6f), EnOccupancy.Body);

    /// <summary>A TV on the dresser, rising into cell (1, 0, 1).</summary>
    private static LilEntity Tv() => Entity(new Vector3(1.5f, 0.5f, 0.9f), new LilPoint(1, 0, 0)) with { Id = 2, Support = 1 };

    [Fact]
    public void Slots_CarriedTv_DropsRootCellsAndKeepsCellAbove()
    {
      // Act: The TV's slots with the dresser as root.
      var slots = EntityFootprint.Slots(Tv(), TvType, Dresser, DresserType);

      // Assert: Only the volume of the cell above; nothing in the dresser's cell.
      Assert.True(slots.SequenceEqual([Slot(1, 0, 1, EnMount.None)]), $"Slots: {string.Join(", ", slots)}.");
    }

    [Fact]
    public void Slots_WithoutRootOnCarriedEntity_ThrowsArgumentException()
    {
      // Act/Assert: A carried entity's slots need its root.
      Assert.Throws<ArgumentException>("entity", () => EntityFootprint.Slots(Tv(), TvType));
    }

    [Fact]
    public void Slots_RootOverloadWithBadArguments_ThrowsArgumentException()
    {
      // Arrange: A TV on the grid, a carried root and a root in another space.
      var onGrid = Tv() with { Support = 0 };
      var carriedRoot = Dresser with { Support = 5 };
      var otherSpace = Dresser with { SpaceId = 2 };

      // Act/Assert: Each is refused.
      Assert.Throws<ArgumentException>("entity", () => EntityFootprint.Slots(onGrid, TvType, Dresser, DresserType));
      Assert.Throws<ArgumentException>("root", () => EntityFootprint.Slots(Tv(), TvType, carriedRoot, DresserType));
      Assert.Throws<ArgumentException>("root", () => EntityFootprint.Slots(Tv(), TvType, otherSpace, DresserType));
      Assert.Throws<ArgumentNullException>("root", () => EntityFootprint.Slots(Tv(), TvType, null!, DresserType));
    }
  }

  /// <summary>Input validation shared by all three methods.</summary>
  public sealed class InputTests
  {
    /// <summary>A null entity, then a null type.</summary>
    public static TheoryData<LilEntity?, LilEntityType?> NullInputs => new()
    {
      { null, Lamp },
      { Entity(Vector3.Zero, default), null },
    };

    [Theory]
    [MemberData(nameof(NullInputs))]
    public void Methods_NullInput_ThrowArgumentNullException(LilEntity? entity, LilEntityType? type)
    {
      // Act/Assert: Every method rejects it.
      Assert.Throws<ArgumentNullException>(() => EntityFootprint.WorldBox(entity!, type!));
      Assert.Throws<ArgumentNullException>(() => EntityFootprint.Cells(entity!, type!));
      Assert.Throws<ArgumentNullException>(() => EntityFootprint.Slots(entity!, type!));
    }

    /// <summary>Half a quarter turn about Z.</summary>
    private static readonly Quaternion Eighth = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);

    /// <summary>
    /// A non-finite position, a non-finite rotation, one that would make the box 200 times as large, an inverted box, one that is too large,
    /// one that is only when turned like that, and an undefined occupancy.
    /// </summary>
    public static TheoryData<LilEntity, LilEntityType> InvalidInputs => new()
    {
      { Entity(new Vector3(float.NaN, 0, 0), default), Lamp },
      { Entity(Vector3.Zero, default, rotation: new Quaternion(float.NaN, 0, 0, 1)), Lamp },
      { Entity(Vector3.Zero, default, rotation: new Quaternion(0, 0, 10, 10)), Lamp },
      { Entity(Vector3.Zero, default), Type(Vector3.One, Vector3.Zero, EnOccupancy.Body) },
      { Entity(Vector3.Zero, default), Type(Vector3.Zero, new Vector3(100), EnOccupancy.Body) },
      { Entity(Vector3.Zero, default, rotation: Eighth), Type(Vector3.Zero, new Vector3(4000, 1, 1), EnOccupancy.Body) },
      { Entity(Vector3.Zero, default), Type(Vector3.Zero, Vector3.One, (EnOccupancy)0x80) },
    };

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void Methods_InvalidInput_ThrowArgumentException(LilEntity entity, LilEntityType type)
    {
      // Act/Assert: Every method rejects it.
      Assert.Throws<ArgumentException>(() => EntityFootprint.WorldBox(entity, type));
      Assert.Throws<ArgumentException>(() => EntityFootprint.Cells(entity, type));
      Assert.Throws<ArgumentException>(() => EntityFootprint.Slots(entity, type));
    }

    [Fact]
    public void Cells_OfALongBoxAlongAnAxis_AreAllThere()
    {
      // Act: The box that covers too much when it is turned, unturned.
      var type = Type(Vector3.Zero, new Vector3(4000, 1, 1), EnOccupancy.Body);
      var cells = EntityFootprint.Cells(Entity(Vector3.Zero, default), type);

      // Assert: A row of cells.
      Assert.Equal(new LilBox(default, new LilPoint(4000, 1, 1)), cells);
    }
  }
}
