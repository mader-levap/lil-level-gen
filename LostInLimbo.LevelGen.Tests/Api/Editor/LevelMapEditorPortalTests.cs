using LostInLimbo.LevelGen.Api.Map;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Tests.Generator.Graph;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.TwoSpaceHouse;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddPortal"/>, <see cref="LevelMapQueries.GetPortalTransform"/>,
/// <see cref="LevelMapEditor.MarkPassageRealized"/> and <see cref="LevelMapEditor.RemovePortal"/>.
/// </summary>
public sealed class LevelMapEditorPortalTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.TwoSpaceHouse"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.TwoSpaceHouse.CreateEditor();

  /// <summary>An open-air end in the hall: plane X = 2, Y 1, Z 0..1, entered from side A (cells X = 1).</summary>
  private static readonly LilPortalEnd HallEnd = new(1, new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 2), EnFaceSide.A);

  /// <summary>An open-air end in the annex: plane Y = 2, X 1, Z 0..1, left on side B (cells Y = 2).</summary>
  private static readonly LilPortalEnd AnnexEnd = new(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B);

  /// <summary>A bidirectional open-air portal from the hall to the annex.</summary>
  private static readonly LilPortalSpec Portal = new() { From = HallEnd, To = AnnexEnd };

  #endregion

  /// <summary>Adding portals.</summary>
  public sealed class AddPortalTests
  {
    [Fact]
    public void AddPortal_InOpenAir_IsAddedAndIndexed()
    {
      // Arrange: Editor with hall and annex.
      var editor = NewEditor();

      // Act: Add the portal.
      var id = editor.AddPortal(Portal with { Turn = EnQuarterTurn.R180 });

      // Assert: Stored; the editor's index matches a fresh one and holds both ends.
      var portal = Assert.Single(editor.Map.Portals);
      Assert.Equal((1, HallEnd, AnnexEnd, EnQuarterTurn.R180), (portal.Id, portal.From, portal.To, portal.Turn));
      Assert.Equal(LevelMapQueries.GetPortalIndex(editor.Map).OrderBy(pair => pair.Key.ToString()), editor.PortalIndex.OrderBy(pair => pair.Key.ToString()));
      Assert.Equal(new LilPortalEndRef(id, EnPortalEnd.To),
        editor.PortalIndex[new LilFaceSideRef(2, new LilFaceRef(new LilPoint(1, 2, 1), EnDimension.Y), EnFaceSide.B)]);
      Assert.Equal(4, editor.PortalIndex.Count);
    }

    [Fact]
    public void AddPortal_InDoorwayPassableFromItsSide_IsAccepted()
    {
      // Arrange: A doorway in the wall, passable from the hall side (A).
      var editor = NewEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.FromSideA });

      // Act: A portal entered from the hall through the doorway.
      editor.AddPortal(Portal with { From = new LilPortalEnd(1, DoorRect, EnFaceSide.A) });

      // Assert: Added.
      Assert.Single(editor.Map.Portals);
    }

    [Fact]
    public void AddPortal_OnBlockingFacesWithoutMatchingOpening_Throws()
    {
      // Arrange: The wall; a 1×1 hole in it; a window; a doorway passable only from the garden side.
      var editor = NewEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 0, 0, 1, 1), Kind = EnOpeningKind.Hole });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 2, 0, 1, 2), Kind = EnOpeningKind.Window });
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.FromSideB });

      // Act/Assert: Plain wall; an end larger than the hole; a window; the doorway from the wrong side.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with
      {
        From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 2), EnFaceSide.A),
      }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with
      {
        From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 4, 0, 0, 1, 2), EnFaceSide.A),
      }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with
      {
        From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 4, 2, 0, 1, 2), EnFaceSide.A),
      }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with { From = new LilPortalEnd(1, DoorRect, EnFaceSide.A) }));
    }

    [Theory]
    [InlineData(EnFaceSide.A)]
    [InlineData(EnFaceSide.B)]
    public void AddPortal_InADoorwayNobodyCanPass_Throws(EnFaceSide side)
    {
      // Arrange: A doorway in the wall that nobody can pass.
      var editor = NewEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.None });

      // Act/Assert: Refused from either side.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with { From = new LilPortalEnd(1, DoorRect, side) }));
    }

    [Fact]
    public void AddPortal_SizesUnderTurn_MustMatch()
    {
      // Arrange: A 2×1 annex end (X 1..2, Z 0) against the 1×2 hall end.
      var editor = NewEditor();
      var wide = AnnexEnd with { Rect = new LilFaceRect(EnDimension.Y, 2, 1, 0, 2, 1) };

      // Act/Assert: Rejected with R0 and R180; accepted with R90.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { To = wide }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { To = wide, Turn = EnQuarterTurn.R180 }));
      editor.AddPortal(Portal with { To = wide, Turn = EnQuarterTurn.R90 });
      Assert.Single(editor.Map.Portals);
    }

    [Fact]
    public void AddPortal_SolidOrUnownedCellOnEndSide_Throws()
    {
      // Arrange: A solid cell on the hall end's side; a cell behind the annex end made solid (allowed).
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 1, 1), LilCell.Solid());
      var solidBehind = NewEditor();
      solidBehind.SetCell(2, new LilPoint(1, 1, 0), LilCell.Solid());

      // Act/Assert: Solid on the side, and an end standing in unowned cells (X = 8), are rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal));
      EditorAssert.Rejected<InvalidOperationException>(solidBehind, () => solidBehind.AddPortal(Portal with
      {
        From = HallEnd with { Rect = new LilFaceRect(EnDimension.X, 9, 1, 0, 1, 2) },
      }));

      // Act: Solid behind an end.
      solidBehind.AddPortal(Portal);

      // Assert: Accepted.
      Assert.Single(solidBehind.Map.Portals);
    }

    [Fact]
    public void AddPortal_FaceSideAlreadyUsed_Throws_OppositeSideAllowed()
    {
      // Arrange: One portal from the hall end.
      var editor = NewEditor();
      editor.AddPortal(Portal);
      var otherAnnexEnd = AnnexEnd with { Rect = new LilFaceRect(EnDimension.Y, 2, 2, 0, 1, 2) };

      // Act/Assert: Reusing the hall end's face side is rejected, also through a fresh editor.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with { To = otherAnnexEnd }));
      var fresh = new LevelMapEditor(editor.Map, WorldSeed);
      EditorAssert.Rejected<InvalidOperationException>(fresh, () => fresh.AddPortal(Portal with { To = otherAnnexEnd }));

      // Act: The same faces entered from the other side (cells X = 2, hall).
      fresh.AddPortal(Portal with { From = HallEnd with { Side = EnFaceSide.B }, To = otherAnnexEnd });

      // Assert: Accepted.
      Assert.Equal(2, editor.Map.Portals.Count);
    }

    [Fact]
    public void AddPortal_ToEndOnASolidBlockedOrUsedPlace_Throws()
    {
      // Arrange: A portal from the hall to the annex, and other places in the hall to start from.
      var editor = NewEditor();
      editor.AddPortal(Portal);
      editor.SetCell(2, new LilPoint(3, 2, 1), LilCell.Solid());
      var spec = Portal with { From = HallEnd with { Rect = new LilFaceRect(EnDimension.X, 2, 3, 0, 1, 2) } };

      // Act/Assert: The annex end used by the first portal, one before a solid cell, one on the wall between hall and garden.
      foreach (var to in new[]
        {
          AnnexEnd, AnnexEnd with { Rect = new LilFaceRect(EnDimension.Y, 2, 3, 0, 1, 2) }, new LilPortalEnd(1, DoorRect, EnFaceSide.B),
        })
      {
        var error = EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(spec with { To = to }));
        Assert.True(error.Message.StartsWith("To: ", StringComparison.Ordinal), $"{to}: {error.Message}");
      }
    }

    [Fact]
    public void AddPortal_EndsSharingLessThanAFaceSide_IsAccepted()
    {
      // Arrange: Ends that share space and side but no face; the same rect and side in both spaces; the same faces from both sides.
      LilPortalSpec[] specs =
      [
        Portal with { To = HallEnd with { Rect = new LilFaceRect(EnDimension.X, 2, 3, 0, 1, 2) } },
        Portal with { To = HallEnd with { SpaceId = 2 } },
        Portal with { To = HallEnd with { Side = EnFaceSide.B } },
      ];
      foreach (var spec in specs)
      {
        // Act: Add it to a fresh map.
        var editor = NewEditor();
        editor.AddPortal(spec);

        // Assert: Added.
        Assert.True(editor.Map.Portals.Count == 1, $"To {spec.To}.");
      }
    }

    [Fact]
    public void AddPortal_EndsSharingFaceSide_Throws()
    {
      // Arrange: Editor with the hall.
      var editor = NewEditor();

      // Act/Assert: Both ends on the same faces and side.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with { To = HallEnd }));
    }

    [Fact]
    public void AddPortal_WithPassage_DirectionAndSidesMustAgree()
    {
      // Arrange: A bidirectional portal passage and a one-way one from the hall to the annex.
      var editor = NewEditor();
      var both = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Annex, Kind = EnPassageKind.Portal });
      var oneWay = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Annex, Kind = EnPassageKind.Portal, Direction = EnPassageDirection.OneWay });

      // Arrange: A portal that ends where the one-way passage does, but starts in the garden.
      var fromGarden = Portal with
      {
        From = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 5, 1, 0, 1, 2), EnFaceSide.A), Direction = EnPassageDirection.OneWay, PassageId = oneWay,
      };

      // Act/Assert: From is to blame.
      Assert.Contains("From's side", EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(fromGarden)).Message);

      // Act/Assert: Direction mismatches, and a one-way portal entered from the annex, are rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with { Direction = EnPassageDirection.OneWay, PassageId = both }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(Portal with { PassageId = oneWay }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPortal(new LilPortalSpec
      {
        From = AnnexEnd, To = HallEnd, Direction = EnPassageDirection.OneWay, PassageId = oneWay,
      }));

      // Act: A matching one-way portal.
      var id = editor.AddPortal(Portal with { Direction = EnPassageDirection.OneWay, PassageId = oneWay });

      // Assert: Listed by the passage.
      Assert.Equal([id], editor.Map.Passages[oneWay - 1].PortalIds);
    }

    [Fact]
    public void AddPortal_OneWayPassage_ToEndOutsideAreaB_Throws()
    {
      // Arrange: A one-way passage from the hall to the garden, and a portal from the hall that leads to the annex.
      var editor = NewEditor();
      var toGarden = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Portal, Direction = EnPassageDirection.OneWay });

      // Act: Link them.
      var error = EditorAssert.Rejected<InvalidOperationException>(editor,
        () => editor.AddPortal(Portal with { Direction = EnPassageDirection.OneWay, PassageId = toGarden }));

      // Assert: From fits the passage; To is to blame.
      Assert.Contains("To's side", error.Message);
    }

    [Fact]
    public void AddPortal_InvalidInput_ThrowsArgumentException()
    {
      // Arrange: Editor with a removed space 3.
      var editor = NewEditor();
      var removed = editor.AddSpace();
      editor.Map.Spaces[removed - 1].Removed = true;

      // Act/Assert: Each bad spec is rejected.
      EditorAssert.Rejected<ArgumentNullException>(editor, () => editor.AddPortal(null!));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { To = AnnexEnd with { SpaceId = removed } }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { From = HallEnd with { SpaceId = 0 } }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with
      {
        From = HallEnd with { Rect = new LilFaceRect(EnDimension.X, 2, 1, 0, 0, 2) },
      }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { From = HallEnd with { Side = (EnFaceSide)4 } }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { Turn = (EnQuarterTurn)4 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { Direction = (EnPassageDirection)4 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPortal(Portal with { PassageId = 9 }));
    }
  }

  /// <summary>The portal transform.</summary>
  public sealed class TransformTests
  {
    /// <summary>Tolerance of float comparisons.</summary>
    private const float Tolerance = 1e-4f;

    /// <summary>A 1×2 wall end on plane X = 2 (Y 1, Z 0..1), entered from side A (moving +X).</summary>
    private static readonly LilPortalEnd WallFrom = new(1, new LilFaceRect(EnDimension.X, 2, 1, 0, 1, 2), EnFaceSide.A);

    /// <summary>To ends of every orientation, sized for each turn against <see cref="WallFrom"/>.</summary>
    public static TheoryData<EnQuarterTurn, EnDimension, EnFaceSide> Cases()
    {
      var data = new TheoryData<EnQuarterTurn, EnDimension, EnFaceSide>();
      foreach (var turn in Enum.GetValues<EnQuarterTurn>())
        foreach (var axis in Enum.GetValues<EnDimension>())
          foreach (var side in Enum.GetValues<EnFaceSide>())
            data.Add(turn, axis, side);
      return data;
    }

    /// <summary>A portal from <see cref="WallFrom"/> to a To end with the given axis and side, sized for the turn.</summary>
    private static LilPortal MakePortal(EnQuarterTurn turn, EnDimension axis, EnFaceSide side)
    {
      var swapped = turn is EnQuarterTurn.R90 or EnQuarterTurn.R270;
      var rect = new LilFaceRect(axis, -3, 5, -7, swapped ? 2 : 1, swapped ? 1 : 2);
      return new LilPortal { Id = 1, From = WallFrom, To = new LilPortalEnd(2, rect, side), Turn = turn };
    }

    /// <summary>Unit vector along an axis.</summary>
    private static Vector3 Unit(EnDimension axis) => axis switch { EnDimension.X => Vector3.UnitX, EnDimension.Y => Vector3.UnitY, _ => Vector3.UnitZ };

    /// <summary>The four corners of a rect, meters.</summary>
    private static Vector3[] Corners(LilFaceRect rect)
    {
      var u = Unit(rect.Axis.GetU());
      var v = Unit(rect.Axis.GetV());
      var origin = Unit(rect.Axis) * rect.Plane + u * rect.MinU + v * rect.MinV;
      return [origin, origin + u * rect.SizeU, origin + v * rect.SizeV, origin + u * rect.SizeU + v * rect.SizeV];
    }

    /// <summary>Asserts two vectors are equal within <see cref="Tolerance"/>.</summary>
    private static void AssertNear(Vector3 expected, Vector3 actual) =>
      Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");

    [Theory]
    [MemberData(nameof(Cases))]
    public void Transform_MapsCenterToCenter_AndCornersOntoCorners(EnQuarterTurn turn, EnDimension axis, EnFaceSide side)
    {
      // Arrange: The portal.
      var portal = MakePortal(turn, axis, side);

      // Act: Get the transform.
      var transform = LevelMapQueries.GetPortalTransform(portal);

      // Assert: Center to center; every From corner lands on some To corner.
      var fromCorners = Corners(portal.From.Rect);
      var toCorners = Corners(portal.To.Rect);
      AssertNear(toCorners.Aggregate(Vector3.Add) / 4, transform.TransformPoint(fromCorners.Aggregate(Vector3.Add) / 4));
      foreach (var corner in fromCorners)
      {
        var mapped = transform.TransformPoint(corner);
        Assert.Contains(toCorners, target => Vector3.Distance(target, mapped) < Tolerance);
      }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Transform_MapsIntoDirectionToOutDirection_AndNeverMirrors(EnQuarterTurn turn, EnDimension axis, EnFaceSide side)
    {
      // Arrange: The portal; out of To points toward its side.
      var portal = MakePortal(turn, axis, side);
      var outOfTo = side == EnFaceSide.B ? Unit(axis) : -Unit(axis);

      // Act: Get the transform.
      var transform = LevelMapQueries.GetPortalTransform(portal);

      // Assert: +X (into WallFrom) maps out of To; the image of Z (X × Y) is the image of X × the image of Y.
      AssertNear(outOfTo, transform.TransformDirection(Vector3.UnitX));
      AssertNear(transform.TransformDirection(Vector3.UnitZ),
        Vector3.Cross(transform.TransformDirection(Vector3.UnitX), transform.TransformDirection(Vector3.UnitY)));
      Assert.True(Math.Abs(transform.Rotation.Length() - 1) < Tolerance, $"Rotation {transform.Rotation} is not a unit quaternion.");
    }

    [Theory]
    [InlineData(EnQuarterTurn.R0, 0f, 0f, 1f)]
    [InlineData(EnQuarterTurn.R90, 1f, 0f, 0f)]
    [InlineData(EnQuarterTurn.R180, 0f, 0f, -1f)]
    [InlineData(EnQuarterTurn.R270, -1f, 0f, 0f)]
    public void Transform_MapsFromVAxisToTurnedToVAxis(EnQuarterTurn turn, float x, float y, float z)
    {
      // Arrange: From's V is +Z; To is a wall on plane Y with side B, so out of To is +Y and its V is +Z.
      // Turning +Z counter-clockwise seen from +Y gives +X after a quarter turn.
      var portal = MakePortal(turn, EnDimension.Y, EnFaceSide.B);

      // Act: Get the transform.
      var transform = LevelMapQueries.GetPortalTransform(portal);

      // Assert: From's +V maps to the turned +V.
      AssertNear(new Vector3(x, y, z), transform.TransformDirection(Vector3.UnitZ));
    }

    [Fact]
    public void Transform_WallToWallR0_KeepsUpUp()
    {
      // Arrange: Two walls facing opposite ways.
      var portal = new LilPortal { From = WallFrom, To = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 9, 4, 3, 1, 2), EnFaceSide.B) };

      // Act: Get the transform.
      var transform = LevelMapQueries.GetPortalTransform(portal);

      // Assert: Up stays up; moving +X continues +X; a pure translation.
      AssertNear(Vector3.UnitZ, transform.TransformDirection(Vector3.UnitZ));
      AssertNear(Vector3.UnitX, transform.TransformDirection(Vector3.UnitX));
      AssertNear(new Vector3(7, 3, 3), transform.Translation);
    }

    [Fact]
    public void GetPortalTransform_NullOrUndefined_Throws()
    {
      // Act/Assert: Null portal, undefined turn.
      Assert.Throws<ArgumentNullException>(() => LevelMapQueries.GetPortalTransform(null!));
      Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.GetPortalTransform(MakePortal(EnQuarterTurn.R0, EnDimension.X, EnFaceSide.A)
        with { Turn = (EnQuarterTurn)9 }));
    }
  }

  /// <summary>Marking passages realized.</summary>
  public sealed class RealizationTests
  {
    /// <summary>Add a passage of a kind between two areas.</summary>
    private static int Passage(LevelMapEditor editor, EnPassageKind kind, int areaA, int areaB, LilFaceRect? region = null) =>
      editor.AddPassage(new LilPassageSpec
      {
        AreaA = areaA,
        AreaB = areaB,
        Kind = kind,
        Region = region,
        Direction = kind == EnPassageKind.Drop ? EnPassageDirection.OneWay : EnPassageDirection.Bidirectional,
      });

    /// <summary>Add an opening, optionally linked.</summary>
    private static void Opening(LevelMapEditor editor, EnOpeningKind kind, LilFaceRect rect, int passage, EnOpeningPass passableFrom = EnOpeningPass.Both) =>
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = kind, PassageId = passage, PassableFrom = passableFrom });

    /// <summary>A 1×1 rect in the hall/cellar slab at (1, 1).</summary>
    private static readonly LilFaceRect SlabHole = new(EnDimension.Z, 0, 1, 1, 1, 1);

    /// <summary>Asserts the passage is realized after marking.</summary>
    private static void AssertRealizes(LevelMapEditor editor, int passage)
    {
      editor.MarkPassageRealized(passage);
      Assert.Equal(EnPassageState.Realized, editor.Map.Passages[passage - 1].State);
    }

    [Fact]
    public void Door_DoorwayRealizes_HatchOrNothingDoesNot()
    {
      // Arrange: A door passage with a doorway; one with a hatch; one with nothing.
      var editor = NewEditor();
      var good = Passage(editor, EnPassageKind.Door, Hall, Garden);
      Opening(editor, EnOpeningKind.Doorway, DoorRect, good);
      var hatch = Passage(editor, EnPassageKind.Door, Hall, Cellar);
      Opening(editor, EnOpeningKind.Hatch, SlabHole, hatch);
      var empty = Passage(editor, EnPassageKind.Door, Hall, Garden);

      // Act/Assert: Only the doorway realizes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(hatch));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(empty));
      AssertRealizes(editor, good);
    }

    [Fact]
    public void Door_WithOneUnfittingOpening_DoesNotRealize()
    {
      // Arrange: A door passage with a doorway and a window.
      var editor = NewEditor();
      var passage = Passage(editor, EnPassageKind.Door, Hall, Garden);
      Opening(editor, EnOpeningKind.Doorway, DoorRect, passage);
      Opening(editor, EnOpeningKind.Window, new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1), passage);

      // Act/Assert: Strict: the window spoils it.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
    }

    [Fact]
    public void Vent_VentRealizes_DoorwayDoesNot()
    {
      // Arrange: A vent passage with a vent; one with a doorway.
      var editor = NewEditor();
      var good = Passage(editor, EnPassageKind.Vent, Hall, Garden);
      Opening(editor, EnOpeningKind.Vent, new LilFaceRect(EnDimension.X, 4, 0, 0, 1, 1), good);
      var bad = Passage(editor, EnPassageKind.Vent, Hall, Garden);
      Opening(editor, EnOpeningKind.Doorway, DoorRect, bad);

      // Act/Assert: Only the vent realizes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(bad));
      AssertRealizes(editor, good);
    }

    [Fact]
    public void Open_AcrossWallFails_ThroughOpenFacePasses()
    {
      // Arrange: An open passage between hall and garden, with the whole wall standing.
      var editor = NewEditor();
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden);

      // Act/Assert: The wall blocks; after removing one wall face the passage realizes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
      editor.SetFace(1, new LilFaceRef(new LilPoint(4, 3, 1), EnDimension.X), default);
      AssertRealizes(editor, passage);
    }

    [Fact]
    public void Open_WithRegion_OnlyRegionFacesCount_AndOpeningsSpoilIt()
    {
      // Arrange: One open wall face at (4, 3, 1); passages with a region away from it, over it, and one with an opening.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(4, 3, 1), EnDimension.X), default);
      var away = Passage(editor, EnPassageKind.Open, Hall, Garden, new LilFaceRect(EnDimension.X, 4, 0, 0, 2, 2));
      var over = Passage(editor, EnPassageKind.Open, Garden, Hall, new LilFaceRect(EnDimension.X, 4, 2, 0, 2, 2));
      var withOpening = Passage(editor, EnPassageKind.Open, Hall, Garden);
      Opening(editor, EnOpeningKind.Hole, new LilFaceRect(EnDimension.X, 4, 2, 0, 1, 1), withOpening);

      // Act/Assert: Only the region over the open face realizes (either area order).
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(away));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(withOpening));
      AssertRealizes(editor, over);
    }

    /// <summary>The whole contact of hall and garden: plane X = 4, Y 0..3, Z 0..1.</summary>
    private static readonly LilFaceRect Contact = new(EnDimension.X, 4, 0, 0, 4, 2);

    /// <summary>An editor with the wall between hall and garden removed and the cells along it solid on the given sides.</summary>
    private static LevelMapEditor SolidContactEditor(bool solidHall, bool solidGarden)
    {
      var editor = NewEditor();
      editor.FillFaces(1, Contact, default);
      if (solidHall) editor.FillCells(1, Contact.GetCells(EnFaceSide.A), LilCell.Solid());
      if (solidGarden) editor.FillCells(1, Contact.GetCells(EnFaceSide.B), LilCell.Solid());
      return editor;
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void Open_ThroughSolidCells_IsRefused(bool solidHall, bool solidGarden, bool withRegion)
    {
      // Arrange: No wall between hall and garden, but solid cells along the whole contact.
      var editor = SolidContactEditor(solidHall, solidGarden);
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden, withRegion ? Contact : null);

      // Act/Assert: A face against a solid cell has no boundary, yet nobody gets through.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Open_WithOnePassableFaceBesideSolidCells_Realizes(bool withRegion)
    {
      // Arrange: The contact solid on both sides, except one pair of facing cells.
      var editor = SolidContactEditor(solidHall: true, solidGarden: true);
      editor.FillCells(1, Box(3, 2, 0, 4, 2, 0), default);
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden, withRegion ? Contact : null);

      // Act/Assert: One passable face is enough.
      AssertRealizes(editor, passage);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Open_WithSeveralOpenSidesOfOneCell_Realizes(int openSides)
    {
      // Arrange: Area A is one cell in free air; area B owns some of its neighbors.
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var inner = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var outer = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.SetOwner(1, new LilPoint(1, 1, 1), inner);
      foreach (var cell in new[] { new LilPoint(0, 1, 1), new LilPoint(1, 0, 1), new LilPoint(1, 1, 0), new LilPoint(2, 1, 1) }.Take(openSides))
        editor.SetOwner(1, cell, outer);

      // Act/Assert: However many of its faces are open, the passage is.
      AssertRealizes(editor, Passage(editor, EnPassageKind.Open, inner, outer));
    }

    [Fact]
    public void Open_FromAnAreaWithoutCells_IsRefused()
    {
      // Arrange: An area that owns nothing yet.
      var editor = NewEditor();
      var empty = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var passage = Passage(editor, EnPassageKind.Open, empty, Hall);

      // Act/Assert: No cell, no open face.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
    }

    [Fact]
    public void Open_AlongTheCoordinateLimits_IsJudgedByItsInnerFaces()
    {
      // Arrange: Two single-cell areas in the last corner of the coordinate range, side by side, first without a wall, then with one.
      const int last = CoordinateLimits.MaxCell;
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f });
      var inner = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var outer = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      editor.SetOwner(1, new LilPoint(last, last, last), inner);
      editor.SetOwner(1, new LilPoint(last - 1, last, last), outer);
      var open = Passage(editor, EnPassageKind.Open, inner, outer);
      var walled = Passage(editor, EnPassageKind.Open, inner, outer);

      // Act/Assert: The shared face decides; the faces at the limits have no cell beyond.
      AssertRealizes(editor, open);
      editor.SetFace(1, new LilFaceRef(new LilPoint(last, last, last), EnDimension.X), new LilFace(wall, 0, 0, 0));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(walled));
    }

    /// <summary>Openings that let movement through the wall, by name, each with and without a region.</summary>
    public static TheoryData<string, bool> PassableOpenings
    {
      get
      {
        var data = new TheoryData<string, bool>();
        foreach (var name in new[] { "door passage's doorway", "locked doorway", "one-way doorway", "doorway without a passage", "arch", "hole" })
        {
          data.Add(name, false);
          data.Add(name, true);
        }
        return data;
      }
    }

    /// <summary>Add the named opening of <see cref="PassableOpenings"/> to the wall between hall and garden.</summary>
    private static void AddPassableOpening(LevelMapEditor editor, string name)
    {
      var opening = new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway };
      editor.AddOpening(name switch
      {
        "door passage's doorway" => opening with { PassageId = Passage(editor, EnPassageKind.Door, Hall, Garden) },
        "locked doorway" => opening with { Locks = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = GraphTestCreate.Id(1) }] },
        "one-way doorway" => opening with { PassableFrom = EnOpeningPass.FromSideA },
        "doorway without a passage" => opening,
        "arch" => opening with { Kind = EnOpeningKind.Arch },
        "hole" => opening with { Kind = EnOpeningKind.Hole },
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case."),
      });
    }

    [Theory]
    [MemberData(nameof(PassableOpenings))]
    public void Open_WithOnlyAnOpeningInTheWall_IsRefused(string opening, bool withRegion)
    {
      // Arrange: The whole wall standing, with one opening that isn't the open passage's.
      var editor = NewEditor();
      AddPassableOpening(editor, opening);
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden, withRegion ? Contact : null);

      // Act/Assert: The opening lets movement through, but doesn't make the border open.
      var exception = EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
      Assert.Contains("without an opening", exception.Message);
    }

    [Theory]
    [MemberData(nameof(PassableOpenings))]
    public void Open_WithAGapBesideAnOpening_Realizes(string opening, bool withRegion)
    {
      // Arrange: The same wall and opening, with one wall face removed away from the opening.
      var editor = NewEditor();
      AddPassableOpening(editor, opening);
      editor.SetFace(1, new LilFaceRef(new LilPoint(4, 3, 1), EnDimension.X), default);
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden, withRegion ? Contact : null);

      // Act/Assert: The gap realizes the passage; the opening doesn't spoil it.
      AssertRealizes(editor, passage);
    }

    [Theory]
    [InlineData(EnOpeningKind.Arch)]
    [InlineData(EnOpeningKind.Hole)]
    public void Door_ArchOrHoleInAWall_Realizes(EnOpeningKind kind)
    {
      // Arrange: A door passage with an arch or a hole, which an open passage can't use.
      var editor = NewEditor();
      var passage = Passage(editor, EnPassageKind.Door, Hall, Garden);
      Opening(editor, kind, DoorRect, passage);

      // Act/Assert: Realized.
      AssertRealizes(editor, passage);
    }

    [Fact]
    public void Open_ThroughAFeatureCell_Realizes()
    {
      // Arrange: The garden's side solid except one cell, which faces a ladder in the hall.
      var editor = SolidContactEditor(solidHall: false, solidGarden: true);
      editor.SetCell(1, new LilPoint(4, 2, 0), default);
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 2, 0, 3, 2, 1) });
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden);

      // Act/Assert: Only solid cells block.
      AssertRealizes(editor, passage);
    }

    [Fact]
    public void Stairs_StairsRealize_LadderDoesNot()
    {
      // Arrange: A stairs passage with stairs; one with a ladder.
      var editor = NewEditor();
      var good = Passage(editor, EnPassageKind.Stairs, Cellar, Hall);
      editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(0, 0, -1, 0, 1, 0), Direction = EnDir.N, Shape = EnFeatureShape.Straight, PassageId = good,
      });
      var bad = Passage(editor, EnPassageKind.Stairs, Cellar, Hall);
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 3, -1, 3, 3, 0), PassageId = bad });

      // Act/Assert: Only the stairs realize.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(bad));
      AssertRealizes(editor, good);
    }

    [Fact]
    public void Climb_LadderAndHatchRealize_DoorwayOrStairsDoNot()
    {
      // Arrange: A climb with a ladder and a hatch; a climb whose ladder comes with a doorway; a climb with stairs.
      var editor = NewEditor();
      var good = Passage(editor, EnPassageKind.Climb, Cellar, Hall);
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1), PassageId = good });
      Opening(editor, EnOpeningKind.Hatch, SlabHole, good);
      var doorway = Passage(editor, EnPassageKind.Climb, Hall, Garden);
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 2, 0, 3, 2, 1), PassageId = doorway });
      Opening(editor, EnOpeningKind.Doorway, DoorRect, doorway);
      var stairs = Passage(editor, EnPassageKind.Climb, Cellar, Hall);
      editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(3, 0, -1, 3, 0, 0), Direction = EnDir.N, Shape = EnFeatureShape.Straight, PassageId = stairs,
      });

      // Act/Assert: Only the ladder with the hatch realizes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(doorway));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(stairs));
      AssertRealizes(editor, good);
    }

    [Fact]
    public void Drop_HoleFromAboveRealizes_WrongWayOrLadderDoesNot()
    {
      // Arrange: A drop from the hall into the cellar through a hole; one from the cellar up (wrong way);
      // one with a hole and a ladder. One-way drop openings are passable from the AreaA side only: side B
      // (above the slab) for the hall, side A (below) for the cellar.
      var editor = NewEditor();
      var good = Passage(editor, EnPassageKind.Drop, Hall, Cellar);
      Opening(editor, EnOpeningKind.Hole, SlabHole, good, EnOpeningPass.FromSideB);
      var upward = Passage(editor, EnPassageKind.Drop, Cellar, Hall);
      Opening(editor, EnOpeningKind.Hatch, new LilFaceRect(EnDimension.Z, 0, 2, 2, 1, 1), upward, EnOpeningPass.FromSideA);
      var ladder = Passage(editor, EnPassageKind.Drop, Hall, Cellar);
      Opening(editor, EnOpeningKind.Hole, new LilFaceRect(EnDimension.Z, 0, 3, 3, 1, 1), ladder, EnOpeningPass.FromSideB);
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 3, -1, 3, 3, -1), PassageId = ladder });

      // Act/Assert: Only the plain hole from above realizes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(upward));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(ladder));
      AssertRealizes(editor, good);
    }

    [Fact]
    public void Drop_HoleInAWall_DoesNotRealize()
    {
      // Arrange: A drop from the garden into the hall, with a hole in the wall between them: garden on the wall's side B as above a
      // floor, hall on its side A as below.
      var editor = NewEditor();
      var passage = Passage(editor, EnPassageKind.Drop, Garden, Hall);
      Opening(editor, EnOpeningKind.Hole, DoorRect, passage, EnOpeningPass.FromSideB);

      // Act/Assert: One drops through a floor only.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
    }

    [Fact]
    public void Open_AroundACornerOfOneCell_Realizes()
    {
      // Arrange: One hall cell given to the garden, away from the wall: the hall's cells touch it over four faces.
      var editor = NewEditor();
      editor.SetOwner(1, new LilPoint(1, 1, 1), Garden);
      var passage = Passage(editor, EnPassageKind.Open, Hall, Garden);

      // Act/Assert: Any number of open faces will do.
      AssertRealizes(editor, passage);
    }

    [Fact]
    public void Portal_WithPortalRealizes_WithoutDoesNot()
    {
      // Arrange: Two portal passages; one gets a portal in a doorway linked to it as well.
      var editor = NewEditor();
      var good = Passage(editor, EnPassageKind.Portal, Hall, Annex);
      var bad = Passage(editor, EnPassageKind.Portal, Hall, Annex);
      editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassageId = good });
      editor.AddPortal(Portal with { From = new LilPortalEnd(1, DoorRect, EnFaceSide.A), PassageId = good });

      // Act/Assert: Only the one with a portal realizes; its doorway is allowed.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(bad));
      AssertRealizes(editor, good);
    }

    #region Elements added to a realized passage

    /// <summary>An editor with one passage of a kind, realized by one fitting element (a wall gap for Open).</summary>
    private static (LevelMapEditor Editor, int Passage) Realized(EnPassageKind kind)
    {
      var editor = NewEditor();
      var (areaA, areaB) = kind switch
      {
        EnPassageKind.Door or EnPassageKind.Vent or EnPassageKind.Open => (Hall, Garden),
        EnPassageKind.Portal => (Hall, Annex),
        EnPassageKind.Drop => (Hall, Cellar),
        _ => (Cellar, Hall),
      };
      var passage = Passage(editor, kind, areaA, areaB);
      switch (kind)
      {
        case EnPassageKind.Door: Opening(editor, EnOpeningKind.Doorway, DoorRect, passage); break;
        case EnPassageKind.Vent: Opening(editor, EnOpeningKind.Vent, new LilFaceRect(EnDimension.X, 4, 0, 0, 1, 1), passage); break;
        case EnPassageKind.Open: editor.SetFace(1, new LilFaceRef(new LilPoint(4, 0, 0), EnDimension.X), default); break;
        case EnPassageKind.Stairs: editor.AddFeature(StairsAt(0, passage)); break;
        case EnPassageKind.Climb:
          editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1), PassageId = passage });
          break;
        case EnPassageKind.Drop: Opening(editor, EnOpeningKind.Hole, SlabHole, passage, EnOpeningPass.FromSideB); break;
        case EnPassageKind.Portal: editor.AddPortal(Portal with { PassageId = passage }); break;
      }
      AssertRealizes(editor, passage);
      return (editor, passage);
    }

    /// <summary>Stairs from the cellar into the hall in column x = 0, two rows from <paramref name="row"/>.</summary>
    private static LilFeatureSpec StairsAt(int row, int passage) => new()
    {
      SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(0, row, -1, 0, row + 1, 0), Direction = EnDir.N, Shape = EnFeatureShape.Straight, PassageId = passage,
    };

    /// <summary>Add a named element, linked to a passage, clear of what <see cref="Realized"/> places.</summary>
    private static void AddElement(LevelMapEditor editor, int passage, string element)
    {
      var oneWay = editor.Map.Passages[passage - 1].Direction == EnPassageDirection.OneWay;
      void OnWall(EnOpeningKind kind, int height) =>
        Opening(editor, kind, new LilFaceRect(EnDimension.X, 4, 2, 0, 1, height), passage, oneWay ? EnOpeningPass.FromSideA : EnOpeningPass.Both);
      void InSlab(EnOpeningKind kind, int x) =>
        Opening(editor, kind, new LilFaceRect(EnDimension.Z, 0, x, 2, 1, 1), passage, oneWay ? EnOpeningPass.FromSideB : EnOpeningPass.Both);
      void Climbing(EnFeatureKind kind) =>
        editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = kind, Box = Box(3, 3, -1, 3, 3, -1), PassageId = passage });

      switch (element)
      {
        case "doorway": OnWall(EnOpeningKind.Doorway, 2); break;
        case "arch": OnWall(EnOpeningKind.Arch, 2); break;
        case "window": OnWall(EnOpeningKind.Window, 1); break;
        case "vent": OnWall(EnOpeningKind.Vent, 1); break;
        case "wall hole": OnWall(EnOpeningKind.Hole, 1); break;
        case "floor hole": InSlab(EnOpeningKind.Hole, 2); break;
        case "hatch": InSlab(EnOpeningKind.Hatch, 2); break;
        case "floor hole over no cellar":
          editor.SetOwner(1, new LilPoint(3, 2, -1), 0);
          InSlab(EnOpeningKind.Hole, 3);
          break;
        case "stairs": editor.AddFeature(StairsAt(2, passage)); break;
        case "ladder": Climbing(EnFeatureKind.Ladder); break;
        case "rope": Climbing(EnFeatureKind.Rope); break;
        case "portal": editor.AddPortal(Portal with { PassageId = passage }); break;
        default: throw new ArgumentOutOfRangeException(nameof(element), element, "Unknown element.");
      }
    }

    /// <summary>Elements the realization table refuses, per kind.</summary>
    public static TheoryData<EnPassageKind, string> UnfitElements => new()
    {
      { EnPassageKind.Door, "window" }, { EnPassageKind.Door, "vent" }, { EnPassageKind.Door, "floor hole" }, { EnPassageKind.Door, "hatch" },
      { EnPassageKind.Vent, "doorway" }, { EnPassageKind.Vent, "wall hole" },
      { EnPassageKind.Open, "doorway" }, { EnPassageKind.Open, "wall hole" },
      { EnPassageKind.Stairs, "ladder" }, { EnPassageKind.Stairs, "rope" },
      { EnPassageKind.Climb, "doorway" }, { EnPassageKind.Climb, "stairs" },
      { EnPassageKind.Drop, "doorway" }, { EnPassageKind.Drop, "floor hole over no cellar" }, { EnPassageKind.Drop, "ladder" }, { EnPassageKind.Drop, "rope" },
    };

    /// <summary>Elements the realization table accepts or doesn't judge, per kind.</summary>
    public static TheoryData<EnPassageKind, string> FitElements => new()
    {
      { EnPassageKind.Door, "doorway" }, { EnPassageKind.Door, "arch" }, { EnPassageKind.Door, "wall hole" }, { EnPassageKind.Door, "stairs" },
      { EnPassageKind.Door, "ladder" }, { EnPassageKind.Door, "portal" },
      { EnPassageKind.Vent, "vent" }, { EnPassageKind.Vent, "ladder" },
      { EnPassageKind.Open, "ladder" }, { EnPassageKind.Open, "stairs" },
      { EnPassageKind.Stairs, "stairs" }, { EnPassageKind.Stairs, "window" }, { EnPassageKind.Stairs, "doorway" },
      { EnPassageKind.Climb, "ladder" }, { EnPassageKind.Climb, "rope" }, { EnPassageKind.Climb, "hatch" }, { EnPassageKind.Climb, "floor hole" },
      { EnPassageKind.Drop, "floor hole" }, { EnPassageKind.Drop, "hatch" }, { EnPassageKind.Drop, "stairs" },
      { EnPassageKind.Portal, "window" }, { EnPassageKind.Portal, "doorway" }, { EnPassageKind.Portal, "ladder" }, { EnPassageKind.Portal, "stairs" },
    };

    [Theory]
    [MemberData(nameof(UnfitElements))]
    public void AddElement_UnfitForARealizedPassage_IsRefused(EnPassageKind kind, string element)
    {
      // Arrange: A realized passage; the cell without an owner is prepared up front, so only the refused call could change the map.
      var (editor, passage) = Realized(kind);
      if (element == "floor hole over no cellar") editor.SetOwner(1, new LilPoint(3, 2, -1), 0);

      // Act: Try to link an element its kind doesn't allow.
      var exception = EditorAssert.Rejected<InvalidOperationException>(editor, () => AddElement(editor, passage, element));

      // Assert: The message names the passage.
      Assert.Contains($"Passage {passage} ({kind}) is Realized", exception.Message);
    }

    [Theory]
    [MemberData(nameof(UnfitElements))]
    public void AddElement_UnfitForAPlannedPassage_IsAccepted(EnPassageKind kind, string element)
    {
      // Arrange: The same passage, still planned.
      var (editor, passage) = Realized(kind);
      editor.Map.Passages[passage - 1].State = EnPassageState.Planned;

      // Act: Link the unfit element.
      AddElement(editor, passage, element);

      // Assert: Accepted; marking the passage realized is what judges it.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.MarkPassageRealized(passage));
    }

    [Theory]
    [MemberData(nameof(FitElements))]
    public void AddElement_FitForARealizedPassage_KeepsItRealized(EnPassageKind kind, string element)
    {
      // Arrange: A realized passage.
      var (editor, passage) = Realized(kind);

      // Act: Link one more element that fits, or that its kind doesn't judge.
      AddElement(editor, passage, element);

      // Assert: Still realized, and rightly so.
      Assert.True(editor.Map.Passages[passage - 1].State == EnPassageState.Realized, "The passage should stay realized.");
      Assert.Null(PassageRealization.FindProblem(editor.Map, editor.Map.Passages[passage - 1]));
    }

    [Fact]
    public void AddOpening_AfterRemovalMadeThePassagePlanned_AcceptsAnyOpening()
    {
      // Arrange: A realized door passage that loses its doorway.
      var (editor, passage) = Realized(EnPassageKind.Door);
      editor.RemoveOpening(1);

      // Act: Link a window.
      AddElement(editor, passage, "window");

      // Assert: Accepted; the passage is planned.
      Assert.True(editor.Map.Passages[passage - 1].State == EnPassageState.Planned, "The passage should be planned.");
      Assert.Single(editor.Map.Passages[passage - 1].OpeningIds);
    }

    [Fact]
    public void AddOpening_FitForAPassageBrokenByHand_IsAccepted()
    {
      // Arrange: A realized door passage whose doorway was turned into a window by hand.
      var (editor, passage) = Realized(EnPassageKind.Door);
      editor.Map.Openings[0].Kind = EnOpeningKind.Window;

      // Act: Link a proper doorway.
      AddElement(editor, passage, "doorway");

      // Assert: Accepted: only the new element is judged.
      Assert.Equal([1, 2], editor.Map.Passages[passage - 1].OpeningIds);
    }

    #endregion

    [Fact]
    public void MarkPassageRealized_UnknownOrRemoved_ThrowsArgumentException()
    {
      // Arrange: A removed passage.
      var editor = NewEditor();
      var removed = Passage(editor, EnPassageKind.Portal, Hall, Annex);
      editor.Map.Passages[removed - 1].Removed = true;

      // Act/Assert: Unknown ids and the removed passage are rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.MarkPassageRealized(0));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.MarkPassageRealized(5));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.MarkPassageRealized(removed));
    }
  }

  /// <summary>Removing portals.</summary>
  public sealed class RemovePortalTests
  {
    /// <summary>Editor over a fresh <see cref="TestMaps.TwoSpaceHouse"/> map (layout: see there).</summary>
    private static LevelMapEditor NewHouseEditor() => TestMaps.TwoSpaceHouse.CreateEditor();

    [Fact]
    public void RemovePortal_IndexForgetsIt_PassageDropsIt_FaceSidesReusable()
    {
      // Arrange: Two portals, one of them realizing a portal passage.
      var editor = NewHouseEditor();
      var passage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Annex, Kind = EnPassageKind.Portal,
      });
      var first = editor.AddPortal(Portal with { PassageId = passage });
      editor.AddPortal(Portal with { From = Portal.From with { Side = EnFaceSide.B }, To = Portal.To with { Side = EnFaceSide.A } });
      editor.MarkPassageRealized(passage);

      // Act: Remove the first.
      editor.RemovePortal(first);

      // Assert: The index holds only the second portal and matches a fresh one; the passage is planned and empty.
      Assert.Equal(4, editor.PortalIndex.Count);
      Assert.All(editor.PortalIndex.Values, end => Assert.Equal(2, end.PortalId));
      Assert.Equal(LevelMapQueries.GetPortalIndex(editor.Map).OrderBy(pair => pair.Key.ToString()), editor.PortalIndex.OrderBy(pair => pair.Key.ToString()));
      Assert.Empty(editor.Map.Passages[passage - 1].PortalIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);

      // Act: A new portal on the freed face sides.
      var again = editor.AddPortal(Portal);

      // Assert: Accepted with the next id.
      Assert.Equal(3, again);
      AssertNoDanglingReferences(editor, TestMaps.TwoSpaceHouse.WorldSeed);
    }

    [Fact]
    public void RemovePortal_UnknownZeroOrRemovedId_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: A portal, removed.
      var editor = NewHouseEditor();
      editor.RemovePortal(editor.AddPortal(Portal));

      // Act/Assert: Removed, zero and unknown ids are rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemovePortal(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemovePortal(0));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemovePortal(7));
    }
  }
}
