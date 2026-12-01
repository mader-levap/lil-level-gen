using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddOpening"/> and <see cref="LevelMapEditor.AddFeature"/>: what they
/// write, passage links, and every rule that rejects a spec without changing the map.
/// </summary>
public sealed class LevelMapEditorOpeningFeatureTests
{
  #region Helpers

  /// <summary>Boundary type indices of <see cref="NewEditor"/>.</summary>
  private const ushort Brick = 1, Glass = 2, Curtain = 3, Slab = 4;

  /// <summary>Ids of the two root areas of <see cref="NewEditor"/>.</summary>
  private const int Hall = 1, Garden = 2;

  /// <summary>The brick wall between hall and garden: plane X = 4, Y 0..3, Z 0..1.</summary>
  private static readonly LilFaceRect Wall = new(EnDimension.X, 4, 0, 0, 4, 2);

  /// <summary>The hall's slab between its storeys: plane Z = 1, X 0..3, Y 0..3.</summary>
  private static readonly LilFaceRect HallSlab = new(EnDimension.Z, 1, 0, 0, 4, 4);

  /// <summary>
  /// Editor over a map with space 1; boundary types brick (blocks movement and sight, mountable), glass
  /// (blocks movement and sight), curtain (blocks nothing) and slab (blocks movement and sight); finish 1;
  /// root Hall owning (0..3, 0..3, 0..1), root Garden owning (4..5, 0..3, 0..1); <see cref="Wall"/> in brick
  /// with finish 1 on both sides; <see cref="HallSlab"/> in slab. Space bounds: (0..5, 0..3, 0..1).
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), 11);
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "brick", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "glass", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.05f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "curtain", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.None, Thickness = 0.05f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f });
    editor.AddFinish("plaster");
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), Hall);
    editor.FillOwners(1, Box(4, 0, 0, 5, 3, 1), Garden);
    editor.FillFaces(1, Wall, new LilFace(Brick, 1, 1, 0));
    editor.FillFaces(1, HallSlab, new LilFace(Slab, 0, 0, 0));
    return editor;
  }

  /// <summary>Box from min and max corner (both inclusive).</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>A 1×2 doorway in <see cref="Wall"/> at Y = 1.</summary>
  private static readonly LilOpeningSpec Door = new() { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway };

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LevelMapEditor editor, Action act) where TException : Exception
  {
    var before = WorldCopy.Copy(new LilWorld { Map = editor.Map })!.Map;
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, editor.Map);
  }

  #endregion

  /// <summary>Where openings may be cut.</summary>
  public sealed class OpeningPlacementTests
  {
    [Fact]
    public void AddOpening_StampsEveryFace_KeepingBoundaryAndFinishes()
    {
      // Arrange: Editor with the brick wall.
      var editor = NewEditor();
      var inset = new LilInset(0.1f, 0, 0.1f, 0.2f);

      // Act: Cut the doorway with an inset.
      var id = editor.AddOpening(Door with { Inset = inset });

      // Assert: Both faces carry the id, the boundary and finishes; the faces beside are untouched.
      var space = editor.Map.Spaces[0];
      Assert.Equal(new LilFace(Brick, 1, 1, id), space.GetFace(new LilFaceRef(new LilPoint(4, 1, 0), EnDimension.X)));
      Assert.Equal(new LilFace(Brick, 1, 1, id), space.GetFace(new LilFaceRef(new LilPoint(4, 1, 1), EnDimension.X)));
      Assert.Equal(new LilFace(Brick, 1, 1, 0), space.GetFace(new LilFaceRef(new LilPoint(4, 2, 0), EnDimension.X)));
      var opening = Assert.Single(editor.Map.Openings);
      Assert.Equal((1, Door.Rect, EnOpeningKind.Doorway, inset, 0), (opening.Id, opening.Rect, opening.Kind, opening.Inset, opening.PassageId));
    }

    [Fact]
    public void AddOpening_AcrossTwoBoundaryTypes_Throws()
    {
      // Arrange: One face of the wall is glass.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(4, 2, 0), EnDimension.X), new LilFace(Glass, 0, 0, 0));

      // Act/Assert: A 2-wide arch over brick and glass is rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Arch, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 2, 1) }));
    }

    [Fact]
    public void AddOpening_OnOpenFaceOrCurtain_Throws()
    {
      // Arrange: A curtain on plane X = 2 at Y = 0; plane X = 1 is open.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(2, 0, 0), EnDimension.X), new LilFace(Curtain, 0, 0, 0));

      // Act/Assert: Neither can be cut.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 2, 0, 0, 1, 1) }));
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 1, 0, 0, 1, 1) }));
    }

    [Fact]
    public void AddOpening_OverFaceAlreadyCut_Throws()
    {
      // Arrange: The doorway is cut.
      var editor = NewEditor();
      editor.AddOpening(Door);

      // Act/Assert: A window overlapping it is rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 4, 0, 1, 2, 1) }));
    }

    [Fact]
    public void AddOpening_OutsideSpaceBounds_Throws()
    {
      // Arrange: Brick faces written above the space's bounds (Z = 2) and on a space without bounds.
      var editor = NewEditor();
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 4, 0, 2, 4, 1), new LilFace(Brick, 0, 0, 0));
      var empty = editor.AddSpace();
      editor.SetFace(empty, new LilFaceRef(default, EnDimension.X), new LilFace(Brick, 0, 0, 0));

      // Act/Assert: A doorway reaching Z = 2, and any opening in the empty space, are rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 4, 1, 1, 1, 2) }));
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { SpaceId = empty, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1) }));
    }

    [Fact]
    public void AddOpening_OnMaxEdgeOfBounds_IsAccepted()
    {
      // Arrange: An outer brick wall on the garden's east edge (plane X = 6 = bounds max).
      var editor = NewEditor();
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 6, 0, 0, 4, 2), new LilFace(Brick, 0, 0, 0));

      // Act: A window in it.
      editor.AddOpening(Door with { Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 6, 1, 0, 2, 2) });

      // Assert: Added.
      Assert.Single(editor.Map.Openings);
    }

    [Fact]
    public void AddOpening_InvalidInput_ThrowsArgumentException()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: Each bad spec is rejected.
      AssertRejected<ArgumentNullException>(editor, () => editor.AddOpening(null!));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { SpaceId = 5 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 0, 2) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect((EnDimension)5, 4, 1, 0, 1, 2) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Kind = (EnOpeningKind)40 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { PassableFrom = (EnOpeningPass)40 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Inset = new LilInset(0.5f, 0, 0.5f, 0) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Inset = new LilInset(-0.1f, 0, 0, 0) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Inset = new LilInset(float.NaN, 0, 0, 0) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { PassageId = 3 }));
    }
  }

  /// <summary>Kinds on wall and slab faces.</summary>
  public sealed class OpeningKindTests
  {
    [Fact]
    public void AddOpening_DoorwayOnSlab_Throws()
    {
      // Arrange: Editor with the slab.
      var editor = NewEditor();

      // Act/Assert: Rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.Z, 1, 1, 1, 1, 1) }));
    }

    [Fact]
    public void AddOpening_HatchOnWall_Throws()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: Rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch }));
    }

    [Fact]
    public void AddOpening_WindowOnSlabAndHatchOnSlab_AreAccepted()
    {
      // Arrange: Editor with the slab.
      var editor = NewEditor();

      // Act: A skylight and a trapdoor.
      editor.AddOpening(Door with { Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.Z, 1, 0, 0, 2, 2), Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.1f) });
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch, Rect = new LilFaceRect(EnDimension.Z, 1, 3, 3, 1, 1) });

      // Assert: Both added.
      Assert.Equal(2, editor.Map.Openings.Count);
    }
  }

  /// <summary>Openings realizing passages.</summary>
  public sealed class OpeningPassageTests
  {
    [Fact]
    public void AddOpening_WithPassage_AppendsIdAndSetsPassageId()
    {
      // Arrange: A door passage; an unrelated opening first.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1) });

      // Act: Two openings for the passage.
      var first = editor.AddOpening(Door with { PassageId = passage });
      var second = editor.AddOpening(Door with { Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 4, 0, 1, 1, 1), PassageId = passage });

      // Assert: Ascending ids in the list; each opening names the passage.
      Assert.Equal([first, second], editor.Map.Passages[0].OpeningIds);
      Assert.Equal(passage, editor.Map.Openings[first - 1].PassageId);
      Assert.Equal(passage, editor.Map.Openings[second - 1].PassageId);
      Assert.Equal(0, editor.Map.Openings[0].PassageId);
    }

    [Fact]
    public void AddOpening_SecretPassage_NeedsSecretOpening()
    {
      // Arrange: A secret door passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door, Secret = true });

      // Act/Assert: A plain opening is rejected; a secret one is accepted.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { PassageId = passage }));
      editor.AddOpening(Door with { PassageId = passage, Secret = true });
      Assert.True(Assert.Single(editor.Map.Openings).Secret);
    }

    [Fact]
    public void AddOpening_OneWayDoor_PassableOnlyFromAreaASide()
    {
      // Arrange: A one-way door from the hall (side A of plane X = 4) to the garden.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door, Direction = EnPassageDirection.OneWay });

      // Act/Assert: Both sides or the garden side are rejected; the hall side is accepted.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { PassageId = passage }));
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { PassageId = passage, PassableFrom = EnOpeningPass.FromSideB }));
      editor.AddOpening(Door with { PassageId = passage, PassableFrom = EnOpeningPass.FromSideA });
      Assert.Equal(EnOpeningPass.FromSideA, Assert.Single(editor.Map.Openings).PassableFrom);
    }

    [Fact]
    public void AddOpening_OneWayDoor_AreaASideUnderChildOfAreaA_IsAccepted()
    {
      // Arrange: The garden (AreaA) hands its cells to a child; a one-way door from the garden to the hall.
      var editor = NewEditor();
      var shed = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = Garden });
      editor.FillChildren(Garden, [new LilOwnerClaim(shed, Box(4, 0, 0, 5, 3, 1))]);
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Garden, AreaB = Hall, Kind = EnPassageKind.Vent, Direction = EnPassageDirection.OneWay });

      // Act: A vent passable from side B (the shed's cells).
      editor.AddOpening(Door with { Kind = EnOpeningKind.Vent, PassageId = passage, PassableFrom = EnOpeningPass.FromSideB });

      // Assert: Added.
      Assert.Single(editor.Map.Openings);
    }

    [Fact]
    public void AddOpening_BidirectionalPassage_NeedsBothSides()
    {
      // Arrange: A bidirectional door passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door, Direction = EnPassageDirection.Bidirectional });

      // Act/Assert: A one-sided opening is rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Hole, PassageId = passage, PassableFrom = EnOpeningPass.FromSideA }));
    }

    [Fact]
    public void AddOpening_OneWayDrop_PassableOnlyFromAreaASide()
    {
      // Arrange: A one-way drop from the hall (side A of plane X = 4) to the garden.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Drop, Direction = EnPassageDirection.OneWay });

      // Act/Assert: Both sides or the garden side are rejected; the hall side is accepted.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Hole, PassageId = passage }));
      AssertRejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Hole, PassageId = passage, PassableFrom = EnOpeningPass.FromSideB }));
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hole, PassageId = passage, PassableFrom = EnOpeningPass.FromSideA });
      Assert.Equal(EnOpeningPass.FromSideA, Assert.Single(editor.Map.Openings).PassableFrom);
    }

    [Fact]
    public void AddOpening_RemovedPassage_ThrowsArgumentException()
    {
      // Arrange: A removed passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      editor.Map.Passages[0].Removed = true;

      // Act/Assert: Rejected.
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { PassageId = passage }));
    }
  }

  /// <summary>Locks of openings.</summary>
  public sealed class LockTests
  {
    [Fact]
    public void AddOpening_Locks_StoredSortedAsOwnCopy()
    {
      // Arrange: Two locks out of order.
      var editor = NewEditor();
      var low = new Guid("00000000-0000-0000-0000-000000000001");
      var high = new Guid("00000000-0000-0000-0000-000000000002");
      LilCondition[] locks = [new() { Type = EnConditionType.ReqSolution, RequiresPoi = high }, new() { Type = EnConditionType.ReqSolution, RequiresPoi = low }];

      // Act: Cut a locked door.
      editor.AddOpening(Door with { Locks = locks });

      // Assert: Sorted by POI; not the caller's instances.
      var stored = editor.Map.Openings[0].Locks;
      Assert.Equal([low, high], stored.Select(condition => condition.RequiresPoi));
      Assert.DoesNotContain(stored, condition => locks.Any(given => ReferenceEquals(given, condition)));
    }

    [Fact]
    public void AddOpening_InvalidLocks_ThrowArgumentException()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();
      var poi = Guid.NewGuid();
      var key = new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poi };

      // Act/Assert: Null list, null entry, empty POI, undefined type, repeated lock.
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = null! }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [null!] }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [key with { RequiresPoi = Guid.Empty }] }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [key with { Type = (EnConditionType)99 }] }));
      AssertRejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [key, key with { }] }));
    }
  }

  /// <summary>Placing features.</summary>
  public sealed class FeatureTests
  {
    /// <summary>A staircase in the hall, (1, 1..2, 0..1), rising north, across the slab plane.</summary>
    private static readonly LilFeatureSpec Stairs = new() { SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(1, 1, 0, 1, 2, 1), Direction = EnDir.N };

    [Fact]
    public void AddFeature_WritesCellsAndClearsInnerFacesOnly()
    {
      // Arrange: Editor with the slab; a face inside the box along Y (plane Y = 2) set to glass.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(1, 2, 0), EnDimension.Y), new LilFace(Glass, 0, 0, 0));

      // Act: Place the staircase.
      var id = editor.AddFeature(Stairs);

      // Assert: Feature cells; the slab and glass inside are gone; the slab outside the box stays.
      var space = editor.Map.Spaces[0];
      Assert.Equal(LilCell.OfFeature(id), space.GetCell(new LilPoint(1, 2, 1)));
      Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(1, 1, 1), EnDimension.Z)));
      Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(1, 2, 1), EnDimension.Z)));
      Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(1, 2, 0), EnDimension.Y)));
      Assert.Equal(new LilFace(Slab, 0, 0, 0), space.GetFace(new LilFaceRef(new LilPoint(1, 3, 1), EnDimension.Z)));
      Assert.Equal(new LilFace(Slab, 0, 0, 0), space.GetFace(new LilFaceRef(new LilPoint(2, 1, 1), EnDimension.Z)));
      var feature = Assert.Single(editor.Map.Features);
      Assert.Equal((EnFeatureKind.Stairs, Stairs.Box, (EnDir?)EnDir.N, EnMount.None), (feature.Kind, feature.Box, feature.Direction, feature.Mount));
    }

    [Fact]
    public void AddFeature_OverNonEmptyCell_ThrowsAndChangesNothing()
    {
      // Arrange: A solid cell in the box; and an existing feature beside.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 2, 1), LilCell.Solid());
      editor.AddFeature(Stairs with { Box = Box(3, 0, 0, 3, 0, 0) });

      // Act/Assert: Over the solid, and over the other feature.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddFeature(Stairs));
      AssertRejected<InvalidOperationException>(editor, () => editor.AddFeature(Stairs with { Box = Box(2, 0, 0, 3, 0, 0), Direction = EnDir.E }));
    }

    [Fact]
    public void AddFeature_OverPartOfOpening_Throws()
    {
      // Arrange: A 2×1 hatch in the slab whose first face lies inside the staircase box.
      var editor = NewEditor();
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch, Rect = new LilFaceRect(EnDimension.Z, 1, 0, 1, 2, 1) });

      // Act/Assert: Rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddFeature(Stairs));
    }

    [Fact]
    public void AddFeature_OpeningOnBoundaryFaceOfBox_IsAccepted()
    {
      // Arrange: A hatch above a ladder column ending under the slab (the attic ladder).
      var editor = NewEditor();
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch, Rect = new LilFaceRect(EnDimension.Z, 1, 2, 2, 1, 1) });

      // Act: The ladder in (2, 2, 0), standing free.
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 0) });

      // Assert: Added; the hatch is untouched.
      Assert.Single(editor.Map.Features);
      Assert.Equal(1, editor.Map.Spaces[0].GetFace(new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.Z)).Opening);
    }

    [Fact]
    public void AddFeature_OutsideBounds_GrowsSpaceBounds_AndBlocksLaterCellWrites()
    {
      // Arrange: Editor whose space ends at X = 5.
      var editor = NewEditor();

      // Act: A ramp in unowned empty cells beyond.
      editor.AddFeature(Stairs with { Kind = EnFeatureKind.Ramp, Box = Box(8, 0, 0, 9, 0, 0), Direction = EnDir.E });

      // Assert: Bounds grow to cover it; the feature cells can't be overwritten.
      Assert.Equal(Box(0, 0, 0, 9, 3, 1), editor.Map.Spaces[0].Bounds);
      AssertRejected<InvalidOperationException>(editor, () => editor.SetCell(1, new LilPoint(9, 0, 0), LilCell.Empty));
    }

    [Fact]
    public void AddFeature_WithPassage_AppendsId()
    {
      // Arrange: A stairs passage from the garden to the hall.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Garden, AreaB = Hall, Kind = EnPassageKind.Stairs });

      // Act: The staircase for it.
      var id = editor.AddFeature(Stairs with { PassageId = passage });

      // Assert: Listed.
      Assert.Equal([id], editor.Map.Passages[0].FeatureIds);
    }

    [Fact]
    public void AddFeature_InvalidInput_ThrowsArgumentException()
    {
      // Arrange: Editor with the hall.
      var editor = NewEditor();
      var ladder = new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 0) };

      // Act/Assert: Each bad spec is rejected.
      AssertRejected<ArgumentNullException>(editor, () => editor.AddFeature(null!));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { SpaceId = 4 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Box = new LilBox(default, new LilPoint(1, 0, 1)) }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Kind = (EnFeatureKind)20 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Direction = null }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Direction = EnDir.NE }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Direction = (EnDir)20 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Mount = EnMount.XPlus }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Direction = EnDir.N }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Mount = EnMount.Ceiling }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Mount = (EnMount)20 }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Kind = EnFeatureKind.Rope, Mount = EnMount.XPlus }));
      AssertRejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { PassageId = 1 }));
    }
  }

  /// <summary>Support of mounted ladders and ropes.</summary>
  public sealed class ClimbingSupportTests
  {
    /// <summary>A two-cell ladder column at (2, 2, 0..1), hung on its +X faces (plane X = 3).</summary>
    private static readonly LilFeatureSpec Ladder = new() { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 1), Mount = EnMount.XPlus };

    /// <summary>Editor with brick on the +X face of the ladder column at the given levels.</summary>
    private static LevelMapEditor WithBrickBehind(params int[] levels)
    {
      var editor = NewEditor();
      foreach (var z in levels) editor.SetFace(1, new LilFaceRef(new LilPoint(3, 2, z), EnDimension.X), new LilFace(Brick, 0, 0, 0));
      return editor;
    }

    [Fact]
    public void AddFeature_LadderOnBrickAtEveryCell_IsAccepted()
    {
      // Arrange: Brick behind both cells.
      var editor = WithBrickBehind(0, 1);

      // Act: Hang the ladder.
      editor.AddFeature(Ladder);

      // Assert: Added.
      Assert.Equal(EnMount.XPlus, Assert.Single(editor.Map.Features).Mount);
    }

    [Fact]
    public void AddFeature_LadderMissingSupportAtOneCell_Throws()
    {
      // Arrange: Brick behind the lower cell only; glass (not mountable) behind the upper.
      var editor = WithBrickBehind(0);
      editor.SetFace(1, new LilFaceRef(new LilPoint(3, 2, 1), EnDimension.X), new LilFace(Glass, 0, 0, 0));

      // Act/Assert: Rejected.
      AssertRejected<InvalidOperationException>(editor, () => editor.AddFeature(Ladder));
    }

    [Fact]
    public void AddFeature_LadderAgainstSolidCells_IsAccepted()
    {
      // Arrange: Solid cells behind both ladder cells, no boundary faces.
      var editor = NewEditor();
      editor.FillCells(1, Box(3, 2, 0, 3, 2, 1), LilCell.Solid());

      // Act: Hang the ladder.
      editor.AddFeature(Ladder);

      // Assert: Added.
      Assert.Single(editor.Map.Features);
    }

    [Fact]
    public void AddFeature_FreeStandingLadder_NeedsNoSupport()
    {
      // Arrange: Nothing around the column.
      var editor = NewEditor();

      // Act: A free-standing ladder.
      editor.AddFeature(Ladder with { Mount = EnMount.None });

      // Assert: Added.
      Assert.Single(editor.Map.Features);
    }

    [Fact]
    public void AddFeature_RopeTiedToCeiling_NeedsMountableFaceAboveTopCell()
    {
      // Arrange: A rope column (1, 1, 0..1) under plane Z = 2; one editor with nothing above, one with brick.
      var rope = new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Rope, Box = Box(1, 1, 0, 1, 1, 1), Mount = EnMount.Ceiling };
      var bare = NewEditor();
      var tied = NewEditor();
      tied.SetFace(1, new LilFaceRef(new LilPoint(1, 1, 2), EnDimension.Z), new LilFace(Brick, 0, 0, 0));

      // Act: Tie the rope to the brick.
      tied.AddFeature(rope);

      // Assert: Accepted with brick above; rejected with nothing above (the slab inside the box doesn't count).
      Assert.Single(tied.Map.Features);
      AssertRejected<InvalidOperationException>(bare, () => bare.AddFeature(rope));
    }
  }
}
