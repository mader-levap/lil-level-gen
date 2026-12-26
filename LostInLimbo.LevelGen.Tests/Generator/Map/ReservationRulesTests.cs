using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Drawn;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of <see cref="ReservationRules"/>: the spill test of a drawn box against a kept box, on hand-made boxes, and
/// which entities keep a box (types of <see cref="Helpers.TestMaps.Drawn"/>).
/// </summary>
public sealed class ReservationRulesTests
{
  /// <summary>Cell (0, 0, 0): the own cells of the drawn boxes below.</summary>
  private static readonly LilBox Own = LilBox.FromCell(new LilPoint(0, 0, 0));

  /// <summary>A clearance in cell (1, 0, 0), inset 0.15 m on every side.</summary>
  private static readonly ReservationRules.Keep Clearance =
    ReservationRules.Of(LilBox.FromCell(new LilPoint(1, 0, 0)), new Vector3(1.15f, 0.15f, 0.15f), new Vector3(1.85f, 0.85f, 0.85f));

  /// <summary>A drawn box of cell (0, 0, 0) shifted along +X to a maximum X.</summary>
  private static (Vector3 Min, Vector3 Max) ShiftedTo(float maxX) => (new Vector3(maxX - 1f, 0.2f, 0.1f), new Vector3(maxX, 0.8f, 0.9f));

  /// <summary>The spill test of drawn boxes against volumes.</summary>
  public sealed class VolumeTests
  {
    [Theory]
    [InlineData(1.1f, false)]
    [InlineData(1.15f, false)]
    [InlineData(1.2f, true)]
    public void SpillHit_IntoTheInset_HitsOnlyPastIt(float maxX, bool hits)
    {
      // Arrange: A box spilling 0.1, 0.15 (touching) or 0.2 m into the clearance's cell.
      var (min, max) = ShiftedTo(maxX);

      // Act: Test the box against the clearance.
      var cell = ReservationRules.SpillHit(Clearance, Own, min, max);

      // Assert: The inset is the tolerance.
      Assert.True((cell is not null) == hits, $"Spill to x {maxX}: hit {cell}, expected {(hits ? "a hit" : "none")}.");
      if (hits) Assert.True(cell == new LilPoint(1, 0, 0), $"Hit cell {cell}.");
    }

    [Fact]
    public void SpillHit_OverlapInsideItsOwnCells_IsIgnored()
    {
      // Arrange: A box of cells (0..1, 0, 0) overlapping the clearance inside its own cells.
      var own = new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 1, 1));

      // Act: Test the box against the clearance.
      var cell = ReservationRules.SpillHit(Clearance, own, new Vector3(0.5f, 0.2f, 0.1f), new Vector3(1.5f, 0.8f, 0.9f));

      // Assert: Inside its own cells the slot rule decides.
      Assert.True(cell is null, $"Hit {cell} inside the box's own cells.");
    }

    [Fact]
    public void SpillHit_IntoACellTheKeepDoesNotCover_IsIgnored()
    {
      // Arrange/Act: A box spilling down the Y axis into cell (0, -1, 0), away from the clearance.
      var cell = ReservationRules.SpillHit(Clearance, Own, new Vector3(0.1f, -0.3f, 0.1f), new Vector3(0.9f, 0.7f, 0.9f));

      // Assert: No hit.
      Assert.True(cell is null, $"Hit {cell}.");
    }

    [Fact]
    public void SpillHit_SeveralCells_GivesTheFirstInZYXOrder()
    {
      // Arrange: A two-layer keep over cells (1, 0, 0..1), fully filled, and a box spilling into both layers.
      var keep = ReservationRules.Of(new LilBox(new LilPoint(1, 0, 0), new LilPoint(1, 1, 2)), new Vector3(1f, 0f, 0f), new Vector3(2f, 1f, 2f));
      var own = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 2));

      // Act: Test the box against the keep.
      var cell = ReservationRules.SpillHit(keep, own, new Vector3(0.3f, 0.2f, 0.1f), new Vector3(1.3f, 0.8f, 1.9f));

      // Assert: The lower layer first.
      Assert.True(cell == new LilPoint(1, 0, 0), $"Hit {cell}.");
    }
  }

  /// <summary>The spill test against a flat keep: a bare wall face.</summary>
  public sealed class FlatTests
  {
    /// <summary>A bare wall: the south face (plane Y = 0) of cell (1, 0, 0), the whole face.</summary>
    private static readonly ReservationRules.Keep BareWall =
      new(LilBox.FromCell(new LilPoint(1, 0, 0)), new Vector3(1f, 0f, 0f), new Vector3(2f, 0f, 1f), (EnDimension.Y, 0f));

    [Theory]
    [InlineData(0.075f, true)]
    [InlineData(0.1f, true)]
    [InlineData(0.2f, false)]
    public void SpillHit_AlongTheWall_HitsWithinTheContactDistance(float minY, bool hits)
    {
      // Arrange: A box spilling 0.3 m along the wall into the next cell, a distance from its plane.
      var (min, max) = (new Vector3(0.3f, minY, 0.1f), new Vector3(1.3f, minY + 0.6f, 0.9f));

      // Act: Test the box against the bare wall.
      var cell = ReservationRules.SpillHit(BareWall, Own, min, max);

      // Assert: As for an opening: within the contact distance it covers the bare wall.
      Assert.True((cell is not null) == hits, $"{minY} m off the wall: hit {cell}, expected {(hits ? "a hit" : "none")}.");
    }

    [Theory]
    [InlineData(true, 0.075f, true)]
    [InlineData(true, 0.2f, false)]
    [InlineData(false, 0.075f, true)]
    [InlineData(false, 0.2f, false)]
    public void SpillHit_WallAwayFromTheOrigin_HitsWithinTheContactDistance_FromBothSides(bool above, float gap, bool hits)
    {
      // Arrange: A bare wall on plane Y = 3, seen from the row above it or below it, and a box spilling along it.
      const float plane = 3f;
      var row = above ? 3 : 2;
      var keep = new ReservationRules.Keep(LilBox.FromCell(new LilPoint(1, row, 0)), new Vector3(1f, plane, 0f), new Vector3(2f, plane, 1f), (EnDimension.Y, plane));
      var minY = above ? plane + gap : plane - gap - 0.6f;

      // Act: Test the box against the wall.
      var cell = ReservationRules.SpillHit(keep, LilBox.FromCell(new LilPoint(0, row, 0)), new Vector3(0.3f, minY, 0.1f), new Vector3(1.3f, minY + 0.6f, 0.9f));

      // Assert: The distance from the plane decides, wherever the plane is.
      Assert.True((cell is not null) == hits, $"Above {above}, {gap} m off the wall: hit {cell}.");
    }

    [Fact]
    public void SpillHit_TouchingInThePlane_IsIgnored()
    {
      // Arrange/Act: A box flush with the wall that ends exactly at the face's edge (x = 1).
      var cell = ReservationRules.SpillHit(BareWall, Own, new Vector3(0f, 0.075f, 0.1f), new Vector3(1f, 0.675f, 0.9f));

      // Assert: Touching isn't covering.
      Assert.True(cell is null, $"Hit {cell}.");
    }
  }

  /// <summary>Which entities keep a box.</summary>
  public sealed class OfTests
  {
    [Fact]
    public void Of_Reservation_KeepsItsBoxUnshifted()
    {
      // Arrange: A cell-filling reservation in cell (0, 1, 0), by the thick west wall.
      var map = CreateEditor().Map;
      var entity = new LilEntity
      {
        Id = 1, Kind = EnEntityKind.Reserve, Type = CellReserve, SpaceId = Space, Position = new Vector3(0.5f, 1.5f, 0f),
        Anchor = new LilPoint(0, 1, 0), Rotation = Quaternion.Identity,
      };

      // Act: The box the reservation keeps.
      var keep = ReservationRules.Of(entity, map.EntityTypes[CellReserve]);

      // Assert: Its logical box and cell; a volume.
      Assert.True(keep is { Flat: null } k && k.Min == new Vector3(0f, 1f, 0f) && k.Max == new Vector3(1f, 2f, 1f)
        && k.Cells == LilBox.FromCell(new LilPoint(0, 1, 0)), $"Keep {keep}.");
    }

    [Fact]
    public void Of_FlatSurfaceReservation_IsFlat()
    {
      // Arrange: A flat picture type as a reservation on the south wall of (1, 0, 1): a bare wall.
      var map = CreateEditor().Map;
      var entity = new LilEntity
      {
        Id = 1, Kind = EnEntityKind.Reserve, Type = FlatPicture, SpaceId = Space, Position = new Vector3(1.5f, 0f, 1.5f),
        Anchor = new LilPoint(1, 0, 1), Mount = EnMount.YMinus, Rotation = Quaternion.Identity,
      };

      // Act: The box the reservation keeps.
      var keep = ReservationRules.Of(entity, map.EntityTypes[FlatPicture]);

      // Assert: Flat on plane Y = 0.
      Assert.True(keep?.Flat == (EnDimension.Y, 0f), $"Keep {keep}.");
    }

    [Fact]
    public void Of_NonReservation_TypeClaimingNothing_OrOutOfLimits_IsNull()
    {
      // Arrange: A prop, a reservation whose type claims nothing, and a reservation past the coordinate limits.
      var editor = CreateEditor();
      var nothing = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.reserve.nothing", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 1f), Occupancy = EnOccupancy.None,
      });
      var map = editor.Map;
      var reserve = new LilEntity
      {
        Id = 1, Kind = EnEntityKind.Reserve, Type = CellReserve, SpaceId = Space, Position = new Vector3(0.5f, 1.5f, 0f),
        Anchor = new LilPoint(0, 1, 0), Rotation = Quaternion.Identity,
      };
      var far = CoordinateLimits.MaxCell + 10;

      // Act: Ask for the box each of them keeps.
      var prop = ReservationRules.Of(reserve with { Kind = EnEntityKind.Prop }, map.EntityTypes[CellReserve]);
      var claimsNothing = ReservationRules.Of(reserve with { Type = nothing }, map.EntityTypes[nothing]);
      var outside = ReservationRules.Of(reserve with { Position = new Vector3(far + 0.5f, 0.5f, 0f), Anchor = new LilPoint(far, 0, 0) },
        map.EntityTypes[CellReserve]);

      // Assert: None of them keeps a box.
      Assert.True(prop is null, "A prop keeps no box.");
      Assert.True(claimsNothing is null, "A type claiming nothing keeps no box.");
      Assert.True(outside is null, "A footprint past the limits keeps no box.");

      // Act/Assert: Neither does a footprint of which only a part lies past them.
      var last = CoordinateLimits.MaxCell;
      var partly = ReservationRules.Of(reserve with { Position = new Vector3(last + 1f, 0.5f, 0f), Anchor = new LilPoint(last, 0, 0) },
        map.EntityTypes[CellReserve]);
      Assert.True(partly is null, "A footprint partly past the limits keeps no box.");
    }
  }
}
