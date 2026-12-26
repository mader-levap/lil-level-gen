using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static LostInLimbo.LevelGen.Internal.Generator.Map.DrawnFit;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of <see cref="DrawnFit"/>: the pure axis fit on hand-made limits, then whole fits on
/// <see cref="Helpers.TestMaps.Thickness"/> (0.25 m slabs, 0.15 m walls, the 1 m corridor at x = 3). The realizer's own
/// cases stay in <c>EntityPiecesTests</c>.
/// </summary>
public sealed class DrawnFitTests
{
  /// <summary>Tolerance of comparisons, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  /// <summary>Whether two numbers are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(float a, float b) => MathF.Abs(a - b) <= Tolerance;

  /// <summary>A face used where the limits' faces don't matter.</summary>
  private static readonly LilFaceRef AnyFace = new(new LilPoint(0, 0, 0), EnDimension.X);

  /// <summary>Limits of a side: walled with a wall of a thickness, hard at the plane.</summary>
  private static SideLimits WalledSide(float plane, float thickness, int sign) =>
    new(plane, plane - sign * thickness / 2, plane - sign * thickness / 2, AnyFace, true);

  /// <summary>Limits of a side that is not walled.</summary>
  private static SideLimits OpenSide(float hard, float soft) => new(hard, soft, soft, AnyFace, false);

  /// <summary>Fit tests of <see cref="DrawnFit.FitAxis"/> and <see cref="DrawnFit.CheckFixed"/> on hand-made limits.</summary>
  public sealed class AxisTests
  {
    [Fact]
    public void DependencyCells_ReachOneCellTowardMinusAndTwoTowardPlus()
    {
      // Arrange: A box reaching into negative cells, cells (-3..-2, -1..1, 0).
      var cells = new LilBox(new LilPoint(-3, -1, 0), new LilPoint(2, 3, 1));

      // Act: The cells a fit of the box depends on.
      var result = DependencyCells(cells);

      // Assert: Cells (-4..0, -2..3, -1..2).
      Assert.True(result == new LilBox(new LilPoint(-4, -2, -1), new LilPoint(5, 6, 4)), $"{result}.");
    }

    [Fact]
    public void FitAxis_BoxTouchingAWall_MovesTheMinimalDistance()
    {
      // Arrange: A 0.1 m wall on plane 0, nothing to plane 2; a 0.8 m box flush with the plane.
      var limits = new AxisLimits(WalledSide(0f, 0.1f, -1), OpenSide(2f, 2f));

      // Act: Fit the box.
      var fit = FitAxis(0f, 0.8f, 0f, 0.8f, limits);

      // Assert: Moved off the wall to its surface, no further.
      Assert.True(fit.Feasible, "A box that fits must be feasible.");
      Assert.True(Near(fit.Shift, 0.05f), $"Shift {fit.Shift}.");
    }

    [Fact]
    public void FitAxis_BoxNearButNotTouchingAWall_StillMovesOffIt()
    {
      // Arrange: A 0.3 m wall on plane 0 (surface at 0.15); a box 0.1 m off the plane.
      var limits = new AxisLimits(WalledSide(0f, 0.3f, -1), OpenSide(2f, 2f));

      // Act: Fit the box.
      var fit = FitAxis(0.1f, 0.9f, 0.1f, 0.9f, limits);

      // Assert: Moved to the surface: touching or not, the rule is the same.
      Assert.True(Near(fit.Shift, 0.05f), $"Shift {fit.Shift}.");
    }

    [Fact]
    public void FitAxis_BoxClearOfTheSoftLimits_StaysPut()
    {
      // Arrange: Walls of 0.1 m on planes 0 and 2; a box in the middle.
      var limits = new AxisLimits(WalledSide(0f, 0.1f, -1), WalledSide(2f, 0.1f, 1));

      // Act: Fit the box.
      var fit = FitAxis(0.5f, 1.3f, 0.5f, 1.3f, limits);

      // Assert: No shift.
      Assert.True(fit.Feasible && fit.Shift == 0f, $"Shift {fit.Shift}, feasible {fit.Feasible}.");
    }

    [Fact]
    public void FitAxis_WallOnOneSideFreeOnTheOther_ShiftsIntoTheNextCell()
    {
      // Arrange: A 0.15 m wall on plane 0; the next cell beyond plane 1 is free up to plane 2. A 1 m box fills its cell.
      var limits = new AxisLimits(WalledSide(0f, 0.15f, -1), OpenSide(2f, 2f));

      // Act: Fit the box.
      var fit = FitAxis(0f, 1f, 0f, 1f, limits);

      // Assert: Shifted by the whole half-wall, 0.075 m into the next cell.
      Assert.True(fit.Feasible && Near(fit.Shift, 0.075f), $"Shift {fit.Shift}, feasible {fit.Feasible}.");
    }

    [Fact]
    public void FitAxis_WallsOnBothSidesAndAnInnerBoxThatFits_ClipsEvenly()
    {
      // Arrange: 0.1 m walls on planes 0 and 1; a 1 m box with a 0.8 m inner box.
      var limits = new AxisLimits(WalledSide(0f, 0.1f, -1), WalledSide(1f, 0.1f, 1));

      // Act: Fit the box.
      var fit = FitAxis(0f, 1f, 0.1f, 0.9f, limits);

      // Assert: Centered, so it clips 0.05 m into each wall.
      Assert.True(fit.Feasible && Near(fit.Shift, 0f), $"Shift {fit.Shift}, feasible {fit.Feasible}.");
    }

    [Fact]
    public void FitAxis_WallsOnBothSidesAndAnInnerBoxTooWide_IsInfeasible()
    {
      // Arrange: 0.1 m walls on planes 0 and 1; a 1 m box with a 0.95 m inner box (soft limits leave 0.9 m).
      var limits = new AxisLimits(WalledSide(0f, 0.1f, -1), WalledSide(1f, 0.1f, 1));

      // Act: Fit the box.
      var fit = FitAxis(0f, 1f, 0.025f, 0.975f, limits);

      // Assert: Refused; the fallback stays within the hard limits.
      Assert.False(fit.Feasible, "An inner box wider than the soft limits must be infeasible.");
      Assert.True(Near(fit.Shift, 0f), $"Fallback shift {fit.Shift}.");
    }

    [Fact]
    public void FitAxis_ThickAndThinWall_ClampKeepsTheInnerBoxInside()
    {
      // Arrange: A 0.4 m wall on plane 0 (surface 0.2), a 0.1 m wall on plane 1 (surface 0.95); a 0.9 m box whose inner
      // box reaches its maximum edge. Centered, it would shift 0.125 m and push the inner box 0.075 m past 0.95.
      var limits = new AxisLimits(WalledSide(0f, 0.4f, -1), WalledSide(1f, 0.1f, 1));

      // Act: Fit the box.
      var fit = FitAxis(0f, 0.9f, 0.15f, 0.9f, limits);

      // Assert: Clamped back to 0.05 m, the inner box between the surfaces, the outer box clipping the thick wall.
      Assert.True(fit.Feasible && Near(fit.Shift, 0.05f), $"Shift {fit.Shift}, feasible {fit.Feasible}.");
    }

    [Fact]
    public void FitAxis_BoxExactlyAtTheHardLimits_Fits()
    {
      // Arrange: A 0.1 m wall on plane 0; an unusable cell beyond plane 1 (both limits there). A 1 m box, 0.8 m inside.
      var limits = new AxisLimits(WalledSide(0f, 0.1f, -1), OpenSide(1f, 1f));

      // Act: Fit the box.
      var fit = FitAxis(0f, 1f, 0.1f, 0.9f, limits);

      // Assert: Stays at both planes: never past either, and the inner box fits.
      Assert.True(fit.Feasible && Near(fit.Shift, 0f), $"Shift {fit.Shift}, feasible {fit.Feasible}.");
    }

    [Fact]
    public void FitAxis_BoxWiderThanTheHardLimits_IsInfeasibleAndCentered()
    {
      // Arrange: Planes 0 and 1 are both hard limits (unusable cells beyond); a 1.2 m box, 0.2 m off center.
      var limits = new AxisLimits(OpenSide(0f, 0f), OpenSide(1f, 1f));

      // Act: Fit the box.
      var fit = FitAxis(0.1f, 1.3f, 0.1f, 1.3f, limits);

      // Assert: Refused; the fallback centers it, since no shift keeps it within both planes.
      Assert.False(fit.Feasible, "A box wider than the hard limits must be infeasible.");
      Assert.True(Near(fit.Shift, -0.2f), $"Fallback shift {fit.Shift}.");
    }

    [Theory]
    [InlineData(0.8f, 0.1f, 0f, 0.9f, 0.1f)] // centered, it would shift 0.225 m, past plane 1
    [InlineData(0.1f, 0.8f, 0.1f, 1f, -0.1f)] // centered, it would shift −0.225 m, past plane 0
    [InlineData(0.8f, 0.1f, 0f, 1f, 0f)] // fills both cells' width: no room to move
    public void FitAxis_InfeasibleBoxThatFitsBetweenThePlanes_StaysBetweenThem(float thicknessAtZero, float thicknessAtOne, float min, float max, float shift)
    {
      // Arrange: Walls of different thickness on planes 0 and 1, too little between their surfaces.
      var limits = new AxisLimits(WalledSide(0f, thicknessAtZero, -1), WalledSide(1f, thicknessAtOne, 1));

      // Act: Fit the box.
      var fit = FitAxis(min, max, min, max, limits);

      // Assert: Refused; the fallback is as near to centered as the hard limits allow.
      Assert.False(fit.Feasible, "A box wider than the soft limits must be infeasible.");
      Assert.True(Near(fit.Shift, shift), $"Fallback shift {fit.Shift}, expected {shift}.");
    }

    [Fact]
    public void CheckFixed_MountAxis_ChecksOnlyTheFarSide()
    {
      // Arrange: Floor slab 0.25 m on plane 0, ceiling slab 0.25 m on plane 1; a 0.8 m body flush on the floor
      // (shift 0.125), with an inner box 0.6 m or 0.8 m high.
      var limits = new AxisLimits(WalledSide(0f, 0.25f, -1), WalledSide(1f, 0.25f, 1));

      // Act: Check both inner boxes at the fixed shift.
      var clipping = CheckFixed(0.125f, 0f, 0.8f, 0f, 0.6f, limits);
      var tooTall = CheckFixed(0.125f, 0f, 0.8f, 0f, 0.8f, limits);

      // Assert: Allowed with the inner box under the ceiling's surface (0.875), refused without; the shift is never changed.
      Assert.True(clipping.Feasible && clipping.Shift == 0.125f, $"Clipping: shift {clipping.Shift}, feasible {clipping.Feasible}.");
      Assert.False(tooTall.Feasible, "An inner box into the ceiling must be refused.");
      Assert.Equal(0.125f, tooTall.Shift);
    }
  }

  /// <summary>Whole fits of entities on <see cref="Helpers.TestMaps.Thickness"/>.</summary>
  public sealed class EntityTests
  {
    [Fact]
    public void Of_NarrowBodyInTheCorridor_FitsCentered()
    {
      // Arrange: A 0.7 m crate in the corridor between the walls on planes X = 3 and X = 4.
      var editor = CreateEditor(3);
      var crate = Detached(NarrowCrate, new Vector3(3.5f, 1.5f, 0f), new LilPoint(3, 1, 0), EnMount.Floor);

      // Act: Fit the crate.
      var fit = Of(editor.Map, crate);

      // Assert: Between the wall surfaces with room to spare; only lifted off the floor.
      Assert.True(fit.Feasible, "The narrow crate must fit.");
      Assert.True(Near(fit.Shift, new Vector3(0f, 0f, SlabThickness / 2)), $"Shift {fit.Shift}.");
    }

    [Fact]
    public void Of_FullWidthBodyInTheCorridor_IsInfeasibleAtTheMinimumWall()
    {
      // Arrange: A 1 m crate (inner box = box) in the 1 m corridor, 0.85 m between the wall surfaces.
      var editor = CreateEditor(3);
      var crate = Detached(Crate, new Vector3(3.5f, 1.5f, 0f), new LilPoint(3, 1, 0), EnMount.Floor);

      // Act: Fit the crate.
      var fit = Of(editor.Map, crate);

      // Assert: Refused, named by the wall on plane X = 3.
      Assert.False(fit.Feasible, "A 1 m body can't fit between two walls 1 m apart without an inner box.");
      Assert.Equal(new LilFaceRef(new LilPoint(3, 1, 0), EnDimension.X), fit.LimitingFace);
    }

    [Fact]
    public void Of_FullWidthBodyHungFromTheCeilingInTheCorridor_IsInfeasibleAtTheMinimumWall()
    {
      // Arrange: The 1 m crate under the ceiling of the 1 m corridor.
      var editor = CreateEditor(3);
      var crate = Detached(Crate, new Vector3(3.5f, 1.5f, 2.5f), new LilPoint(3, 1, 2), EnMount.Ceiling);

      // Act: Fit the crate.
      var fit = Of(editor.Map, crate);

      // Assert: Its mount doesn't matter beside it: named by the wall on plane X = 3, as on the floor.
      Assert.False(fit.Feasible, "A 1 m body can't fit between two walls 1 m apart without an inner box.");
      Assert.Equal(new LilFaceRef(new LilPoint(3, 1, 2), EnDimension.X), fit.LimitingFace);
    }

    [Theory]
    [InlineData(EnMount.Floor, 1)]
    [InlineData(EnMount.Ceiling, 0)]
    public void Of_BodyTooTallForItsStorey_IsInfeasibleAtTheFarSideOfItsMount(EnMount mount, int limitingPlane)
    {
      // Arrange: A 0.9 m high body on the floor or under the ceiling of a storey with 0.75 m between its slabs.
      var editor = CreateEditor(1);
      var tall = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.tall", BoxMin = new Vector3(-0.3f, -0.3f, 0f), BoxMax = new Vector3(0.3f, 0.3f, 0.9f), Occupancy = EnOccupancy.Body,
      });
      var body = Detached(tall, new Vector3(1.5f, 1.5f, mount == EnMount.Floor ? 0f : 0.1f), new LilPoint(1, 1, 0), mount);

      // Act: Fit the body.
      var fit = Of(editor.Map, body);

      // Assert: It doesn't move off its mount, so the other slab is in its way.
      Assert.False(fit.Feasible, "A body higher than the storey's clear height must be refused.");
      Assert.Equal(new LilFaceRef(new LilPoint(1, 1, limitingPlane), EnDimension.Z), fit.LimitingFace);
    }

    [Fact]
    public void Of_TurnedBody_IsFittedByItsAxisAlignedBox()
    {
      // Arrange: The 0.7 × 0.6 m crate turned 45° in the corridor: its axis-aligned box is about 0.92 m wide.
      var editor = CreateEditor(3);
      var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
      var crate = Detached(NarrowCrate, new Vector3(3.5f, 1.5f, 0f), new LilPoint(3, 1, 0), EnMount.Floor, turned);

      // Act: Fit the crate.
      var fit = Of(editor.Map, crate);

      // Assert: Too wide for the 0.85 m between the surfaces.
      Assert.False(fit.Feasible, "The turned crate's axis-aligned box must be too wide.");
    }

    [Fact]
    public void Of_BodyAgainstAWallWithAFreeCellBeside_ShiftsIntoIt()
    {
      // Arrange: A 1 m dresser in cell x = 2, against the wall on plane X = 3; cell x = 1 is free.
      var editor = CreateEditor(3);
      var dresser = Detached(Dresser, new Vector3(2.5f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor);

      // Act: Fit the dresser.
      var fit = Of(editor.Map, dresser);

      // Assert: Off the wall by half its thickness, spilling into cell x = 1.
      Assert.True(fit.Feasible, "The dresser must fit.");
      Assert.True(Near(fit.Shift, new Vector3(-WallThickness / 2, 0f, SlabThickness / 2)), $"Shift {fit.Shift}.");
    }

    [Fact]
    public void Of_BodyBetweenAWallAndAnUnownedCell_IsRefusedNotSpilled()
    {
      // Arrange: A wall on plane X = 1; the 1 m dresser in cell x = 0, whose neighbor x = −1 is unowned.
      var editor = CreateEditor(3);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 1, 0, 0, 3, 3), new LilFace(Wall, 0, 0, 0));
      var dresser = Detached(Dresser, new Vector3(0.5f, 1.5f, 0f), new LilPoint(0, 1, 0), EnMount.Floor);

      // Act: Fit the dresser.
      var fit = Of(editor.Map, dresser);

      // Assert: No room to move away from the wall; named by the wall, the only walled side.
      Assert.False(fit.Feasible, "The dresser can't spill into an unowned cell.");
      Assert.Equal(new LilFaceRef(new LilPoint(1, 1, 0), EnDimension.X), fit.LimitingFace);
    }

    [Fact]
    public void Of_BodyTallerThanTheClearHeight_IsRefusedUnlessItsInnerBoxAllowsTheClip()
    {
      // Arrange: A 1 m storey (0.25 m slabs: 0.75 m clear); 0.8 m tall bodies, one with a 0.6 m inner box.
      var editor = CreateEditor(1);
      var tall = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.tall", BoxMin = new Vector3(-0.3f, -0.3f, 0f), BoxMax = new Vector3(0.3f, 0.3f, 0.8f), Occupancy = EnOccupancy.Body,
      });
      var clipping = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.tall.clip", BoxMin = new Vector3(-0.3f, -0.3f, 0f), BoxMax = new Vector3(0.3f, 0.3f, 0.8f),
        InnerMin = new Vector3(-0.3f, -0.3f, 0f), InnerMax = new Vector3(0.3f, 0.3f, 0.6f), Occupancy = EnOccupancy.Body,
      });

      // Act: Fit both bodies.
      var refused = Of(editor.Map, Detached(tall, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));
      var allowed = Of(editor.Map, Detached(clipping, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor));

      // Assert: The mount axis isn't moved to make room: refused with inner = outer, allowed with the clip.
      Assert.False(refused.Feasible, "Inner = outer must not clip into the ceiling.");
      Assert.True(allowed.Feasible, "An inner box under the ceiling's surface must fit.");
      Assert.True(Near(allowed.Shift.Z, SlabThickness / 2), $"Shift {allowed.Shift}.");
    }

    [Fact]
    public void Of_PaintingClearOfEverything_OnlyMovesOffItsMount()
    {
      // Arrange: The painting (a surface, no body) on the south wall, clear of the other walls and the slabs.
      var editor = CreateEditor(3);
      var painting = Detached(Painting, new Vector3(1.5f, 0f, 1.5f), new LilPoint(1, 0, 1), EnMount.YMinus);

      // Act: Fit the painting.
      var fit = Of(editor.Map, painting);

      // Assert: Off the wall by half its thickness, nothing else, though it is fitted on every axis.
      Assert.True(fit.Feasible && Near(fit.Shift, new Vector3(0f, WallThickness / 2, 0f)), $"Shift {fit.Shift}.");
      Assert.True(fit.X is not null && fit.Y is not null && fit.Z is not null, "A mounted surface item is fitted.");
    }

    [Fact]
    public void Of_Reservation_IsNotShifted()
    {
      // Arrange: A body crate marked as a reservation, against the south wall.
      var editor = CreateEditor(3);
      var reserve = Detached(Crate, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0), EnMount.Floor) with { Kind = EnEntityKind.Reserve };

      // Act: Fit the reservation.
      var fit = Of(editor.Map, reserve);

      // Assert: Reservations keep their cell meaning.
      Assert.Equal(Vector3.Zero, fit.Shift);
    }

    [Fact]
    public void Of_ReservationWithAnInnerBox_IsNotShifted_WhereAPropOfItsTypeIs()
    {
      // Arrange: A 1 m crate type with a 0.6 m inner box, against the south wall; as a prop and as a reservation.
      var editor = CreateEditor(3);
      var clipping = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "test.crate.clip", BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 1f),
        InnerMin = new Vector3(-0.3f, -0.3f, 0f), InnerMax = new Vector3(0.3f, 0.3f, 1f), Occupancy = EnOccupancy.Body,
      });
      var prop = Detached(clipping, new Vector3(1.5f, 0.5f, 0f), new LilPoint(1, 0, 0), EnMount.Floor);

      // Act: Fit the crate as a prop, then as a reservation.
      var propFit = Of(editor.Map, prop);
      var reserveFit = Of(editor.Map, prop with { Kind = EnEntityKind.Reserve });

      // Assert: The prop moves off the wall and the floor; the reservation ignores its inner box and stays in its cell.
      Assert.True(propFit.Shift != Vector3.Zero, $"Prop shift {propFit.Shift}: the case must shift a prop.");
      Assert.True(reserveFit.Feasible && reserveFit.Shift == Vector3.Zero && reserveFit.X is null && reserveFit.Y is null && reserveFit.Z is null,
        $"Reservation shift {reserveFit.Shift}, feasible {reserveFit.Feasible}; a reservation is not fitted.");
    }

    [Fact]
    public void DrawnBox_GridEntity_IsItsBoxPlusItsShift()
    {
      // Arrange: The 3 m storey's table, clear of the walls, standing on the floor.
      var map = Create();
      var table = map.Entities[0];

      // Act: The table's drawn box.
      var (min, max) = DrawnBox(map, table, map.EntityTypes[table.Type], table);

      // Assert: Lifted by half the slab.
      Assert.True(Near(min, new Vector3(0.6f, 1.2f, SlabThickness / 2)), $"Min {min}.");
      Assert.True(Near(max, new Vector3(1.4f, 1.8f, TableTop + SlabThickness / 2)), $"Max {max}.");
    }

    [Fact]
    public void DrawnBox_CarriedEntity_TakesItsRootsShift()
    {
      // Arrange: Keys on the table flush with the south wall; the keys touch no boundary themselves.
      var editor = CreateEditor(3);
      var table = editor.AddEntity(Grid(Table, new Vector3(1.5f, 0.3f, 0f), new LilPoint(1, 0, 0), EnMount.Floor));
      var keys = editor.AddEntity(On(table, Keys, new Vector3(1.5f, 0.3f, TableTop), new LilPoint(1, 0, 0)));
      var map = editor.Map;

      // Act: The keys' drawn box, with the table as root.
      var (min, max) = DrawnBox(map, map.Entities[keys - 1], map.EntityTypes[Keys], map.Entities[table - 1]);

      // Assert: The keys' box moved off the wall and the floor as the table is.
      var shift = new Vector3(0f, WallThickness / 2, SlabThickness / 2);
      Assert.True(Near(min, new Vector3(1.45f, 0.27f, TableTop) + shift), $"Min {min}.");
      Assert.True(Near(max, new Vector3(1.55f, 0.33f, TableTop + 0.02f) + shift), $"Max {max}.");
    }

    /// <summary>An entity not added to the map (for fits only).</summary>
    private static LilEntity Detached(ushort type, Vector3 position, LilPoint anchor, EnMount mount, Quaternion? rotation = null) => new()
    {
      Id = 99, Kind = EnEntityKind.Prop, Type = type, SpaceId = Space, Position = position, Anchor = anchor, Mount = mount,
      Rotation = rotation ?? Quaternion.Identity,
    };
  }

  /// <summary>Fits of pictures, decals and carpets beside the walls and slabs of a small room.</summary>
  public sealed class SurfaceItemTests
  {
    /// <summary>Boundary and entity type indices of <see cref="Room"/>, in the order added.</summary>
    private const ushort RoomSlab = 1, RoomWall = 2, Picture = 1;

    /// <summary>Slab thickness of <see cref="Room"/>, meters.</summary>
    private const float RoomSlabThickness = 0.2f;

    /// <summary>Picture half width and half height, meters (0.25 × 0.3, 0.02 deep).</summary>
    private const float HalfWidth = 0.125f, HalfHeight = 0.15f;

    /// <summary>
    /// A room owning (0..sizeX − 1, 0..2, 0..2) with walls of a thickness on all four sides, slabs on planes Z = 0 and 3,
    /// and the picture type; nothing is owned outside it.
    /// </summary>
    private static LevelMapEditor Room(float thickness, int sizeX = 3)
    {
      var editor = new LevelMapEditor(new LilMap(), 1L);
      var space = editor.AddSpace();
      const EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = flags, Thickness = RoomSlabThickness });
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = thickness });
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space });
      editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(sizeX, 3, 3)), area);
      foreach (var plane in new[] { 0, 3 })
      {
        editor.FillFaces(space, new LilFaceRect(EnDimension.Z, plane, 0, 0, sizeX, 3), new LilFace(RoomSlab, 0, 0, 0));
        editor.FillFaces(space, new LilFaceRect(EnDimension.Y, plane, 0, 0, sizeX, 3), new LilFace(RoomWall, 0, 0, 0));
        editor.FillFaces(space, new LilFaceRect(EnDimension.X, plane == 0 ? 0 : sizeX, 0, 0, 3, 3), new LilFace(RoomWall, 0, 0, 0));
      }
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "picture", BoxMin = new Vector3(-HalfWidth, 0f, -HalfHeight), BoxMax = new Vector3(HalfWidth, 0.02f, HalfHeight), Occupancy = EnOccupancy.Surface,
      });
      return editor;
    }

    /// <summary>An entity not added to the map (for fits only), anchored in the room cell nearest to its position.</summary>
    private static LilEntity Item(ushort type, Vector3 position, EnMount mount, float turn = 0f, EnEntityKind kind = EnEntityKind.Prop) => new()
    {
      Id = 99, Kind = kind, Type = type, SpaceId = 1, Position = position, Mount = mount, Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turn),
      Anchor = new LilPoint(Cell(position.X), Cell(position.Y), Cell(position.Z)),
    };

    /// <summary>The cell (0..2) holding a coordinate; a coordinate on the far plane belongs to the last cell.</summary>
    private static int Cell(float value) => Math.Clamp((int)MathF.Floor(value), 0, 2);

    /// <summary>The picture on a wall of the 3 × 3 room, at a spot along it and a height.</summary>
    private static LilEntity OnWall(EnMount mount, float along, float z) => mount switch
    {
      EnMount.XMinus => Item(Picture, new Vector3(0f, along, z), mount, -MathF.PI / 2),
      EnMount.XPlus => Item(Picture, new Vector3(3f, along, z), mount, MathF.PI / 2),
      EnMount.YMinus => Item(Picture, new Vector3(along, 0f, z), mount),
      _ => Item(Picture, new Vector3(along, 3f, z), mount, MathF.PI),
    };

    /// <summary>Cut an opening whose frame stands out of its wall by a distance, meters.</summary>
    private static void AddOpening(LevelMapEditor editor, LilFaceRect rect, float protrusion, EnOpeningKind kind = EnOpeningKind.Window) =>
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = kind, FrameProtrusion = protrusion });

    /// <summary>Add a carpet type of a size, with an inner box smaller by a margin on every side.</summary>
    private static ushort AddCarpet(LevelMapEditor editor, float size, float margin)
    {
      var (half, inner) = (size / 2, size / 2 - margin);
      return editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = $"carpet.{size}.{margin}", BoxMin = new Vector3(-half, -half, 0f), BoxMax = new Vector3(half, half, 0.01f),
        InnerMin = new Vector3(-inner, -inner, 0f), InnerMax = new Vector3(inner, inner, 0.01f), Occupancy = EnOccupancy.Surface,
      });
    }

    [Theory]
    [InlineData(EnMount.XMinus, false)]
    [InlineData(EnMount.XMinus, true)]
    [InlineData(EnMount.XPlus, false)]
    [InlineData(EnMount.XPlus, true)]
    [InlineData(EnMount.YMinus, false)]
    [InlineData(EnMount.YMinus, true)]
    [InlineData(EnMount.YPlus, false)]
    [InlineData(EnMount.YPlus, true)]
    public void Of_PictureInACorner_EndsAtTheNextWallsSurface(EnMount mount, bool farEnd)
    {
      foreach (var thickness in new[] { 0.15f, 0.5f })
        foreach (var window in new[] { false, true })
        {
          // Arrange: A picture 0.011 m from a room corner; the wall beside it plain or with a window in the corner cell.
          var editor = Room(thickness);
          var besideAxis = mount is EnMount.XMinus or EnMount.XPlus ? EnDimension.Y : EnDimension.X;
          var column = mount is EnMount.XPlus or EnMount.YPlus ? 2 : 0;
          if (window)
            editor.AddOpening(new LilOpeningSpec
            {
              SpaceId = 1, Rect = new LilFaceRect(besideAxis, farEnd ? 3 : 0, column, 1, 1, 1), Kind = EnOpeningKind.Window,
            });
          var near = 0.011f + HalfWidth;
          var picture = OnWall(mount, farEnd ? 3 - near : near, 1.5f);

          // Act: Fit the picture and take its drawn box.
          var fit = Of(editor.Map, picture);
          var (min, max) = DrawnBox(editor.Map, picture, editor.Map.EntityTypes[Picture], picture);

          // Assert: It moved just clear of the wall beside it and kept its height.
          var what = $"{mount}, far end {farEnd}, wall {thickness}, window {window}";
          Assert.True(fit.Feasible, $"{what}: must fit.");
          var edge = farEnd ? 3 - Get(max, besideAxis) : Get(min, besideAxis);
          Assert.True(Near(edge, thickness / 2), $"{what}: {edge} m from the corner.");
          Assert.True(Near(fit.Shift.Z, 0f), $"{what}: height shift {fit.Shift.Z}.");
        }
    }

    [Theory]
    [InlineData(EnMount.XMinus, false)]
    [InlineData(EnMount.XMinus, true)]
    [InlineData(EnMount.XPlus, false)]
    [InlineData(EnMount.XPlus, true)]
    [InlineData(EnMount.YMinus, false)]
    [InlineData(EnMount.YMinus, true)]
    [InlineData(EnMount.YPlus, false)]
    [InlineData(EnMount.YPlus, true)]
    public void Of_PictureBesideAFramedOpening_EndsAtTheFrame(EnMount mount, bool farEnd)
    {
      foreach (var thickness in new[] { 0.15f, 0.5f })
        foreach (var (kind, protrusion) in new[] { (EnOpeningKind.Window, 0.02f), (EnOpeningKind.Window, 0.3f), (EnOpeningKind.Doorway, 0.02f) })
        {
          // Arrange: A picture 0.011 m from a room corner, beside a window or the upper half of a doorway.
          var editor = Room(thickness);
          var besideAxis = mount is EnMount.XMinus or EnMount.XPlus ? EnDimension.Y : EnDimension.X;
          var column = mount is EnMount.XPlus or EnMount.YPlus ? 2 : 0;
          var isDoor = kind == EnOpeningKind.Doorway;
          AddOpening(editor, new LilFaceRect(besideAxis, farEnd ? 3 : 0, column, isDoor ? 0 : 1, 1, isDoor ? 2 : 1), protrusion, kind);
          var near = 0.011f + HalfWidth;
          var picture = OnWall(mount, farEnd ? 3 - near : near, 1.5f);

          // Act: Fit the picture and take its drawn box.
          var fit = Of(editor.Map, picture);
          var (min, max) = DrawnBox(editor.Map, picture, editor.Map.EntityTypes[Picture], picture);

          // Assert: It moved just clear of the frame; off its own wall by that wall's half thickness only.
          var what = $"{mount}, far end {farEnd}, wall {thickness}, {kind}, frame {protrusion}";
          var edge = farEnd ? 3 - Get(max, besideAxis) : Get(min, besideAxis);
          Assert.True(fit.Feasible && Near(edge, thickness / 2 + protrusion), $"{what}: {edge} m from the corner, feasible {fit.Feasible}.");
          Assert.True(Near(MathF.Abs(Get(fit.Shift, MountAxis(mount))), thickness / 2), $"{what}: shift {fit.Shift}.");
        }
    }

    [Fact]
    public void Of_FrameBesideAThickerWall_TheFurthestSurfaceCounts()
    {
      // Arrange: A picture over rows 1 and 2, 0.011 m from plane X = 0: a window in row 1 of the 0.15 m wall; then row 2
      // of that wall made 0.5 m thick.
      var editor = Room(0.15f);
      AddOpening(editor, new LilFaceRect(EnDimension.X, 0, 0, 1, 1, 1), 0.02f);
      var picture = OnWall(EnMount.YMinus, 0.011f + HalfWidth, 2f);
      var besideFrame = DrawnBox(editor.Map, picture, editor.Map.EntityTypes[Picture], picture).Min.X;
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.thick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.5f,
      });
      editor.SetFace(1, new LilFaceRef(new LilPoint(0, 0, 2), EnDimension.X), new LilFace(thick, 0, 0, 0));

      // Act: The picture's drawn minimum X beside the thick wall.
      var besideThick = DrawnBox(editor.Map, picture, editor.Map.EntityTypes[Picture], picture).Min.X;

      // Assert: The frame beats the bare thin wall above it; the thick wall beats the frame.
      Assert.True(Near(besideFrame, 0.095f), $"Beside the frame and a bare wall: {besideFrame}.");
      Assert.True(Near(besideThick, 0.25f), $"Beside the frame and a thick wall: {besideThick}.");
    }

    [Theory]
    [InlineData(EnMount.YMinus)]
    [InlineData(EnMount.YPlus)]
    public void Of_PictureReachingOverAFramedWindowInItsOwnWall_IsRefusedAtThatWall(EnMount mount)
    {
      // Arrange: A picture across columns 1 and 2 of its wall; column 2 has a window.
      var editor = Room(0.15f);
      var plane = mount == EnMount.YPlus ? 3 : 0;
      AddOpening(editor, new LilFaceRect(EnDimension.Y, plane, 2, 1, 1, 1), 0f);
      var picture = OnWall(mount, 1.95f, 1.5f);
      var flush = Of(editor.Map, picture);

      // Act: Let the window's frame stand out.
      editor.Map.Openings[0].FrameProtrusion = 0.02f;
      var framed = Of(editor.Map, picture);

      // Assert: It never moves off its own wall, so a frame there is in its way.
      var off = new Vector3(0f, mount == EnMount.YPlus ? -0.075f : 0.075f, 0f);
      Assert.True(flush.Feasible && Near(flush.Shift, off), $"Flush: shift {flush.Shift}, feasible {flush.Feasible}.");
      Assert.True(!framed.Feasible && Near(framed.Shift, off), $"Framed: shift {framed.Shift}, feasible {framed.Feasible}.");
      Assert.True(framed.LimitingFace is { Axis: EnDimension.Y } face && face.Cell.Y == plane, $"Limiting face {framed.LimitingFace}.");
    }

    [Fact]
    public void Of_CarpetAndBodyBesideAFramedDoorway_EndAtTheFrame()
    {
      // Arrange: A doorway on plane X = 0 in row y = 0 with a 0.02 m frame; a 2 × 2 m carpet and a 0.6 m cube, flush with
      // the planes X = 0 and Y = 0.
      var editor = Room(0.15f);
      AddOpening(editor, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), 0.02f, EnOpeningKind.Doorway);
      var carpet = AddCarpet(editor, 2f, 0.25f);
      var body = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "body", BoxMin = new Vector3(-0.3f, -0.3f, 0f), BoxMax = new Vector3(0.3f, 0.3f, 0.6f), Occupancy = EnOccupancy.Body,
      });

      // Act: Fit the carpet and the cube.
      var carpetFit = Of(editor.Map, Item(carpet, new Vector3(1f, 1f, 0f), EnMount.Floor) with { Anchor = new LilPoint(0, 0, 0) });
      var bodyFit = Of(editor.Map, Item(body, new Vector3(0.3f, 0.3f, 0f), EnMount.Floor));

      // Assert: 0.095 m off the doorway's wall, 0.075 m off the plain one.
      var expected = new Vector3(0.095f, 0.075f, RoomSlabThickness / 2);
      Assert.True(carpetFit.Feasible && Near(carpetFit.Shift, expected), $"Carpet shift {carpetFit.Shift}.");
      Assert.True(bodyFit.Feasible && Near(bodyFit.Shift, expected), $"Body shift {bodyFit.Shift}.");
    }

    [Theory]
    [InlineData(0.21f, true)]
    [InlineData(0.19f, false)]
    public void Of_CarpetWithoutRoomBesideAFrame_ClipsOnlyByItsInnerBox(float margin, bool fits)
    {
      // Arrange: A 1.9 × 1.9 m carpet between 0.5 m walls 2 m apart, one with a window at floor level and a 0.02 m frame:
      // 1.48 m free.
      var editor = Room(0.5f, sizeX: 2);
      AddOpening(editor, new LilFaceRect(EnDimension.X, 0, 1, 0, 1, 1), 0.02f);
      var carpet = AddCarpet(editor, 1.9f, margin);

      // Act: Fit the carpet.
      var fit = Of(editor.Map, Item(carpet, new Vector3(1f, 2f, 0f), EnMount.Floor) with { Anchor = new LilPoint(0, 1, 0) });

      // Assert: Centered between the frame at 0.27 and the wall's surface at 1.75, up to its margin.
      Assert.True(fit.Feasible == fits, $"Margin {margin}: feasible {fit.Feasible}.");
      if (fits) Assert.True(Near(fit.Shift.X, 0.01f), $"Margin {margin}: shift {fit.Shift}.");
      else Assert.True(fit.LimitingFace is { Axis: EnDimension.X, Cell.X: 0 }, $"Limiting face {fit.LimitingFace}.");
    }

    [Fact]
    public void Limits_FrameOnTheFarWallOfAFreeSide_Counts()
    {
      // Arrange: Windows with 0.02 m frames on planes X = 0 and X = 3, in row y = 1, z = 1.
      var editor = Room(0.15f);
      foreach (var plane in new[] { 0, 3 }) AddOpening(editor, new LilFaceRect(EnDimension.X, plane, 1, 1, 1, 1), 0.02f);
      var faces = editor.Map.Spaces[0].CreateAccessor();

      // Act: The middle cell (a cell from both walls), and the same beside plain walls.
      var framed = Limits(editor.Map, faces, new LilBox(new LilPoint(1, 1, 1), new LilPoint(1, 1, 1)), EnDimension.X);
      var plain = Limits(editor.Map, faces, new LilBox(new LilPoint(1, 0, 1), new LilPoint(1, 1, 1)), EnDimension.X);

      // Assert: Both sides are free and end at the frame, or at the wall's surface.
      Assert.True(Near(framed.Min.Soft, 0.095f) && Near(framed.Max.Soft, 2.905f), $"Framed {framed.Min.Soft}..{framed.Max.Soft}.");
      Assert.True(Near(plain.Min.Soft, 0.075f) && Near(plain.Max.Soft, 2.925f), $"Plain {plain.Min.Soft}..{plain.Max.Soft}.");

      // Assert: The surface is the bare wall's in both.
      foreach (var limits in new[] { framed, plain })
        Assert.True(Near(limits.Min.Surface, 0.075f) && Near(limits.Max.Surface, 2.925f), $"Surfaces {limits.Min.Surface}..{limits.Max.Surface}.");
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(-0.05f)]
    [InlineData(5f)]
    public void Limits_InvalidFrame_CountsAsNone(float protrusion)
    {
      // Arrange: A window on plane X = 0 whose frame is broken.
      var editor = Room(0.15f);
      AddOpening(editor, new LilFaceRect(EnDimension.X, 0, 1, 1, 1, 1), 0f);
      editor.Map.Openings[0].FrameProtrusion = protrusion;

      // Act: The limits on X of the cell beside the window.
      var limits = Limits(editor.Map, editor.Map.Spaces[0].CreateAccessor(), new LilBox(new LilPoint(0, 1, 1), new LilPoint(1, 1, 1)), EnDimension.X);

      // Assert: The wall's surface; the validator reports the value itself.
      Assert.True(Near(limits.Min.Soft, 0.075f), $"Soft limit {limits.Min.Soft}.");
    }

    [Theory]
    [InlineData(0.16f, 0.1f)]
    [InlineData(2.84f, 2.6f)]
    public void Of_PictureNearASlab_MovesClearOfIt(float z, float drawnBottom)
    {
      // Arrange: A picture 0.01 m from the plane of the floor or the ceiling (0.2 m slabs).
      var editor = Room(0.15f);
      var picture = OnWall(EnMount.YMinus, 1.5f, z);

      // Act: The picture's drawn box.
      var (min, _) = DrawnBox(editor.Map, picture, editor.Map.EntityTypes[Picture], picture);

      // Assert: Its edge lies on the slab's surface; it didn't move along the wall.
      Assert.True(Near(min.Z, drawnBottom), $"Drawn bottom {min.Z}.");
      Assert.True(Near(min.X, 1.5f - HalfWidth), $"Drawn X {min.X}.");
    }

    [Fact]
    public void Of_FlatCeilingDecalInACorner_MovesClearOfBothWalls()
    {
      // Arrange: A flat 0.5 × 0.5 m decal on the ceiling, flush with the corner of two 0.5 m walls.
      var editor = Room(0.5f);
      var decal = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "decal", BoxMin = new Vector3(-0.25f, -0.25f, 0f), BoxMax = new Vector3(0.25f, 0.25f, 0f), Occupancy = EnOccupancy.Surface,
      });

      // Act: Fit the decal.
      var fit = Of(editor.Map, Item(decal, new Vector3(0.25f, 0.25f, 3f), EnMount.Ceiling));

      // Assert: Off both walls and the ceiling by half their thickness.
      Assert.True(fit.Feasible && Near(fit.Shift, new Vector3(0.25f, 0.25f, -RoomSlabThickness / 2)), $"Shift {fit.Shift}.");
    }

    [Fact]
    public void Of_CarpetWithRoom_MovesClearOfTheWalls_ThoughItMayClip()
    {
      // Arrange: A 2 × 2 m carpet that may clip 0.25 m, in the corner of a 3 × 3 m room with 0.5 m walls (2.5 m free).
      var editor = Room(0.5f);
      var carpet = AddCarpet(editor, 2f, 0.25f);

      // Act: Fit the carpet.
      var fit = Of(editor.Map, Item(carpet, new Vector3(1f, 1f, 0f), EnMount.Floor) with { Anchor = new LilPoint(0, 0, 0) });

      // Assert: Off both walls, not clipped.
      Assert.True(fit.Feasible && Near(fit.Shift, new Vector3(0.25f, 0.25f, RoomSlabThickness / 2)), $"Shift {fit.Shift}.");
    }

    [Theory]
    [InlineData(0.25f, true)]
    [InlineData(0.24f, false)]
    [InlineData(0f, false)]
    public void Of_CarpetBetweenTwoWalls_ClipsOnlyByItsInnerBox(float margin, bool fits)
    {
      // Arrange: A 2 × 2 m carpet in a room 2 m wide between 0.5 m walls: 1.5 m free, so it must go 0.25 m under each.
      var editor = Room(0.5f, sizeX: 2);
      var carpet = AddCarpet(editor, 2f, margin);

      // Act: Fit the carpet.
      var fit = Of(editor.Map, Item(carpet, new Vector3(1f, 2f, 0f), EnMount.Floor) with { Anchor = new LilPoint(0, 1, 0) });

      // Assert: Fits up to its margin, in the middle; past it, refused at the wall on plane X = 0.
      Assert.True(fit.Feasible == fits, $"Margin {margin}: feasible {fit.Feasible}.");
      Assert.True(Near(fit.Shift.X, 0f), $"Margin {margin}: shift {fit.Shift}.");
      if (!fits) Assert.True(fit.LimitingFace is { Axis: EnDimension.X, Cell.X: 0 }, $"Limiting face {fit.LimitingFace}.");
    }

    [Fact]
    public void Of_CarpetBetweenAThickAndAThinWall_IsCenteredBetweenTheirSurfaces()
    {
      // Arrange: A 1.8 m carpet in a 2 m wide room: a 0.5 m wall on plane X = 0, a 0.15 m wall on plane X = 2 (1.675 m free).
      var editor = Room(0.5f, sizeX: 2);
      var thin = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.thin", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable, Thickness = 0.15f,
      });
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 2, 0, 0, 3, 3), new LilFace(thin, 0, 0, 0));
      var carpet = AddCarpet(editor, 1.8f, 0.25f);

      // Act: Fit the carpet.
      var fit = Of(editor.Map, Item(carpet, new Vector3(1f, 1.5f, 0f), EnMount.Floor) with { Anchor = new LilPoint(0, 1, 0) });

      // Assert: Its middle lies halfway between the surfaces at 0.25 and 1.925.
      Assert.True(fit.Feasible && Near(fit.Shift.X, 0.0875f), $"Shift {fit.Shift}, feasible {fit.Feasible}.");
    }

    [Fact]
    public void Of_SurfaceReservationAndTypeClaimingNothing_AreNotFitted()
    {
      // Arrange: In the corner, a picture as a reservation, and a marker type of its size that claims nothing.
      var editor = Room(0.5f);
      var marker = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "marker", BoxMin = new Vector3(-HalfWidth, 0f, -HalfHeight), BoxMax = new Vector3(HalfWidth, 0.02f, HalfHeight),
      });
      var corner = new Vector3(HalfWidth, 0f, 1.5f);

      // Act: Fit both.
      var reserveFit = Of(editor.Map, Item(Picture, corner, EnMount.YMinus, kind: EnEntityKind.Reserve));
      var markerFit = Of(editor.Map, Item(marker, corner, EnMount.YMinus, kind: EnEntityKind.Marker));

      // Assert: The reservation stays; the marker moves off its mount only.
      Assert.True(reserveFit.Shift == Vector3.Zero && reserveFit.X is null, $"Reservation shift {reserveFit.Shift}.");
      Assert.True(Near(markerFit.Shift, new Vector3(0f, 0.25f, 0f)) && markerFit.X is null, $"Marker shift {markerFit.Shift}.");
    }
  }

  /// <summary>Fits of staircases and ladders, on <see cref="Helpers.TestMaps.Thickness"/> and on hand-made halls.</summary>
  public sealed class FeatureTests
  {
    [Theory]
    [InlineData(EnDir.N, 0.8f, true)]
    [InlineData(EnDir.N, 0.95f, false)]
    [InlineData(EnDir.E, 0.8f, true)]
    [InlineData(EnDir.E, 0.95f, false)]
    public void OfFeature_StairsInA1MeterCorridor_FitByTheirInnerWidth(EnDir direction, float innerWidth, bool feasible)
    {
      // Arrange: Heading N, stairs in the corridor x = 3 (walls on X = 3 and X = 4). Heading E, stairs in row y = 0 of
      // cells x 0..2, between the south wall and a wall added on plane Y = 1. Full width 1 m, the inner box centered.
      var editor = CreateEditor(3);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 1, 0, 0, 3, 3), new LilFace(Wall, 0, 0, 0));
      var north = direction == EnDir.N;
      var box = north ? new LilBox(new LilPoint(3, 0, 0), new LilPoint(1, 3, 2)) : new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 1, 2));
      var margin = (1f - innerWidth) / 2;
      var feature = new LilFeature
      {
        Id = 1, SpaceId = Space, Kind = EnFeatureKind.Stairs, Box = box, Direction = direction, Shape = EnFeatureShape.Straight,
        OuterMax = new Vector3(box.Size.X, box.Size.Y, box.Size.Z),
        InnerMin = north ? new Vector3(margin, 0f, 0f) : new Vector3(0f, margin, 0f),
        InnerMax = north ? new Vector3(1f - margin, 3f, 2f) : new Vector3(3f, 1f - margin, 2f),
      };

      // Act: Fit the stairs.
      var fit = OfFeature(editor.Map, feature);

      // Assert: Fitted across its direction only; 0.85 m between the surfaces takes 0.8 m, not 0.95 m.
      Assert.Equal(feasible, fit.Feasible);
      Assert.Equal(north ? EnDimension.X : EnDimension.Y, FittedAxis(feature));
      Assert.True(Near(fit.Shift, Vector3.Zero), $"Shift {fit.Shift}: equal walls leave it centered.");
    }

    [Fact]
    public void OfFeature_LadderFillingItsBox_IsNotShifted()
    {
      // Arrange: A ladder without a size of its own in the 1 m corridor, where no shift could fit.
      var editor = CreateEditor(3);
      var ladder = new LilFeature
      {
        Id = 1, SpaceId = Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(3, 1, 0), new LilPoint(1, 1, 2)),
        Mount = EnMount.XMinus, OuterMax = new Vector3(1f, 1f, 2f), InnerMax = new Vector3(1f, 1f, 2f),
      };

      // Act: Fit the ladder.
      var fit = OfFeature(editor.Map, ladder);

      // Assert: It stays in its box.
      Assert.True(fit.Feasible && fit.Shift == Vector3.Zero, $"Shift {fit.Shift}.");
      Assert.Null(FittedAxis(ladder));
    }

    /// <summary>Thicknesses of the walls of the hand-made halls, meters.</summary>
    private const float ThickWall = 0.5f, ThinWall = 0.1f;

    /// <summary>An open hall with movement-blocking walls of given thicknesses on the planes 0 and 1 of an axis; 0 = none.</summary>
    private static LevelMapEditor Hall(EnDimension axis, float atZero, float atOne)
    {
      var editor = Helpers.TestMaps.Stairs.CreateEditor(2);
      foreach (var (plane, thickness) in new[] { (0, atZero), (1, atOne) })
      {
        if (thickness == 0f) continue;
        var type = editor.AddBoundaryType(new LilBoundaryTypeSpec
        {
          Key = $"wall.{plane}", Kind = EnBoundaryKind.Wall, Thickness = thickness, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable,
        });
        editor.FillFaces(Helpers.TestMaps.Stairs.Space, new LilFaceRect(axis, plane, 0, 0, 4, 3), new LilFace(type, 0, 0, 0));
      }
      return editor;
    }

    [Theory]
    [InlineData(EnDir.N, 0f, 0f, 0f, 0.8f, 0f, 0.8f)] // no wall: as given
    [InlineData(EnDir.E, 0f, 0f, 0f, 0.8f, 0f, 0.8f)]
    [InlineData(EnDir.N, ThickWall, 0f, 0.25f, 1f, 0.25f, 1f)] // already clear of the wall
    [InlineData(EnDir.E, ThickWall, 0f, 0.25f, 1f, 0.25f, 1f)]
    [InlineData(EnDir.N, ThickWall, 0f, 0f, 0.6f, 0.25f, 0.85f)] // moved to the wall's surface
    [InlineData(EnDir.N, 0f, ThickWall, 0.4f, 1f, 0.15f, 0.75f)]
    [InlineData(EnDir.E, ThickWall, ThinWall, 0f, 0.7f, 0.25f, 0.95f)] // exactly between two
    public void DrawnBox_NarrowedStairs_AreClearOfTheWallsBesideThem(EnDir direction, float atZero, float atOne, float min, float max, float drawnMin,
      float drawnMax)
    {
      // Arrange: Straight stairs in the row or column at 0, with an outer box min..max across.
      var axis = direction == EnDir.N ? EnDimension.X : EnDimension.Y;
      var editor = Hall(axis, atZero, atOne);
      var box = direction == EnDir.N ? new LilBox(default, new LilPoint(1, 4, 3)) : new LilBox(default, new LilPoint(4, 1, 3));
      var id = editor.AddFeature(Helpers.TestMaps.Stairs.Spec(EnFeatureShape.Straight, box, direction) with
      {
        OuterMin = With(Vector3.Zero, axis, min), OuterMax = With(ToVector(box.Size), axis, max),
      });

      // Act: The stairs' drawn box.
      var (low, high) = DrawnBox(editor.Map, editor.Map.Features[id - 1]);

      // Assert: At its own width between the surfaces; full length and height.
      Assert.True(Near(low, With(Vector3.Zero, axis, drawnMin)) && Near(high, With(ToVector(box.Size), axis, drawnMax)), $"Drawn {low}..{high}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus, ThinWall, 0.05f, 0.2f)]
    [InlineData(EnMount.XMinus, ThickWall, 0.25f, 0.4f)]
    [InlineData(EnMount.XPlus, ThinWall, 0.8f, 0.95f)]
    [InlineData(EnMount.XPlus, ThickWall, 0.6f, 0.75f)]
    [InlineData(EnMount.YMinus, ThickWall, 0.25f, 0.4f)]
    [InlineData(EnMount.YPlus, ThickWall, 0.6f, 0.75f)]
    public void DrawnBox_SizedLadder_StandsOnItsWallsSurface(EnMount mount, float thickness, float drawnMin, float drawnMax)
    {
      // Arrange: A 0.4 m wide, 0.15 m deep ladder in cell (0, 0) on a wall.
      var axis = MountAxis(mount);
      var editor = IsPositive(mount) ? Hall(axis, 0f, thickness) : Hall(axis, thickness, 0f);
      var feature = SizedLadder(mount, 0.3f, 0.7f);

      // Act: Fit the ladder and take its drawn box.
      var fit = OfFeature(editor.Map, feature);
      var (low, high) = DrawnBox(feature, fit);

      // Assert: Flush on the surface, and not moved along the wall.
      Assert.True(fit.Feasible, "It must fit.");
      Assert.True(Near(Get(low, axis), drawnMin) && Near(Get(high, axis), drawnMax), $"Off the wall: {low}..{high}.");
      var along = axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
      Assert.True(Near(Get(low, along), 0.3f) && Near(Get(high, along), 0.7f), $"Along the wall: {low}..{high}.");
    }

    [Fact]
    public void DrawnBox_SizedLadderInACorner_MovesOffTheSideWall()
    {
      // Arrange: A ladder on the thin X wall whose outer box starts at the thick wall on plane Y = 0.
      var editor = Hall(EnDimension.X, ThinWall, 0f);
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "thick", Kind = EnBoundaryKind.Wall, Thickness = ThickWall, Flags = EnBoundaryFlags.BlocksMovement,
      });
      editor.FillFaces(Helpers.TestMaps.Stairs.Space, new LilFaceRect(EnDimension.Y, 0, 0, 0, 4, 3), new LilFace(thick, 0, 0, 0));

      // Act: Beside the plain wall, then beside a window in it with a 0.02 m frame.
      var ladder = SizedLadder(EnMount.XMinus, 0f, 0.4f);
      var (low, high) = DrawnBox(editor.Map, ladder);
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = Helpers.TestMaps.Stairs.Space, Rect = new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = 0.02f,
      });
      var (framedLow, framedHigh) = DrawnBox(editor.Map, ladder);

      // Assert: Off both walls, then off the frame.
      Assert.True(Near(low, new Vector3(0.05f, 0.25f, 0f)) && Near(high, new Vector3(0.2f, 0.65f, 2f)), $"Drawn {low}..{high}.");
      Assert.True(Near(framedLow, new Vector3(0.05f, 0.27f, 0f)) && Near(framedHigh, new Vector3(0.2f, 0.67f, 2f)), $"By the frame {framedLow}..{framedHigh}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus)]
    [InlineData(EnMount.XPlus)]
    public void OfFeature_SizedLadderOverAFramedWindowInItsWall_Fits(EnMount mount)
    {
      // Arrange: A window with a 0.02 m frame in the ladder's own wall.
      var editor = Hall(EnDimension.X, ThinWall, ThinWall);
      var plane = mount == EnMount.XPlus ? 1 : 0;
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = Helpers.TestMaps.Stairs.Space, Rect = new LilFaceRect(EnDimension.X, plane, 0, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = 0.02f,
      });

      // Act: Fit the ladder.
      var fit = OfFeature(editor.Map, SizedLadder(mount, 0.3f, 0.7f));

      // Assert: The frame lies in the gap behind the ladder, which still stands on the wall's surface.
      Assert.True(fit.Feasible && Near(fit.Shift, new Vector3(plane == 0 ? 0.05f : -0.05f, 0f, 0f)), $"Feasible {fit.Feasible}, shift {fit.Shift}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus)]
    [InlineData(EnMount.XPlus)]
    public void OfFeature_SizedLadderTooDeepForItsShaft_NamesTheFarSide(EnMount mount)
    {
      // Arrange: 0.5 m walls on planes X = 0 and X = 1 (0.5 m between their surfaces) and a 0.6 m deep ladder.
      var editor = Hall(EnDimension.X, ThickWall, ThickWall);
      var ladder = SizedLadder(mount, 0.3f, 0.7f, 0.6f);

      // Act: Fit the ladder.
      var fit = OfFeature(editor.Map, ladder);

      // Assert: Refused at the wall it doesn't hang on.
      var far = new LilFaceRef(new LilPoint(mount == EnMount.XMinus ? 1 : 0, 0, 0), EnDimension.X);
      Assert.True(!fit.Feasible && fit.LimitingFace == far, $"Feasible {fit.Feasible}, face {fit.LimitingFace}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus)]
    [InlineData(EnMount.YMinus)]
    public void DrawnBox_LadderAsWideAsItsCellButShallow_StandsOnItsWallsSurface(EnMount mount)
    {
      // Arrange: A 1 m wide, 0.15 m deep ladder on a 0.5 m wall: it fills its box along the wall only.
      var axis = MountAxis(mount);
      var editor = Hall(axis, ThickWall, 0f);

      // Act: Its drawn box.
      var (low, high) = DrawnBox(editor.Map, SizedLadder(mount, 0f, 1f));

      // Assert: Off the wall by half its thickness; one axis it doesn't fill is enough to move it there.
      Assert.True(Near(Get(low, axis), 0.25f) && Near(Get(high, axis), 0.4f), $"Drawn {low}..{high}.");
    }

    [Fact]
    public void OfFeature_SizedLadderFittingOnNeitherAxis_NamesTheFaceAcrossXFirst()
    {
      // Arrange: 0.5 m walls on planes 0 and 1 of both axes; a ladder too deep and too wide for the shaft.
      var editor = Hall(EnDimension.X, ThickWall, ThickWall);
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "thick.y", Kind = EnBoundaryKind.Wall, Thickness = ThickWall, Flags = EnBoundaryFlags.BlocksMovement,
      });
      foreach (var plane in new[] { 0, 1 })
        editor.FillFaces(Helpers.TestMaps.Stairs.Space, new LilFaceRect(EnDimension.Y, plane, 0, 0, 1, 3), new LilFace(thick, 0, 0, 0));

      // Act: Fit the ladder.
      var fit = OfFeature(editor.Map, SizedLadder(EnMount.XMinus, 0.1f, 0.9f, 0.6f));

      // Assert: The first axis that doesn't fit is named: the wall it doesn't hang on.
      Assert.True(!fit.Feasible && fit.LimitingFace == new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.X), $"Face {fit.LimitingFace}.");
    }

    /// <summary>A two-cell ladder in column (0, 0), from min to max along its wall.</summary>
    private static LilFeature SizedLadder(EnMount mount, float min, float max, float depth = 0.15f)
    {
      var axis = MountAxis(mount);
      var along = axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
      var (near, far) = IsPositive(mount) ? (1f - depth, 1f) : (0f, depth);
      var low = With(With(Vector3.Zero, axis, near), along, min);
      var high = With(With(new Vector3(0f, 0f, 2f), axis, far), along, max);
      return new LilFeature
      {
        Id = 1, SpaceId = Helpers.TestMaps.Stairs.Space, Kind = EnFeatureKind.Ladder, Box = new LilBox(default, new LilPoint(1, 1, 2)), Mount = mount,
        OuterMin = low, OuterMax = high, InnerMin = low, InnerMax = high,
      };
    }
  }
}
