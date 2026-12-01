using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HallGarden;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddFeature"/>: what it writes, passage links, climbing support, every rule
/// that rejects a spec without changing the map, and <see cref="LevelMapEditor.RemoveFeature"/>.
/// </summary>
public sealed class LevelMapEditorFeatureTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.HallGarden"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.HallGarden.CreateEditor();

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

  /// <summary>Removing features.</summary>
  public sealed class RemoveFeatureTests
  {
    /// <summary>Editor over a fresh <see cref="TestMaps.TwoSpaceHouse"/> map (layout: see there).</summary>
    private static LevelMapEditor NewHouseEditor() => TestMaps.TwoSpaceHouse.CreateEditor();

    [Fact]
    public void RemoveFeature_LeavesEmptyCellsAndEmptyInnerFaces_ShrinksBounds()
    {
      // Arrange: A staircase (8, 0, 0..1) outside the owned cells, linked to a realized stairs passage; a piece of it.
      var editor = NewHouseEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Garden, Kind = EnPassageKind.Stairs });
      var stairs = editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(8, 0, 0, 8, 0, 1), Direction = EnDir.N, PassageId = passage });
      editor.MarkPassageRealized(passage);
      AddPiece(editor, EnPieceSource.Feature, stairs, "stairs");
      var boundsWithStairs = editor.Map.Spaces[0].Bounds;

      // Act: Remove it.
      editor.RemoveFeature(stairs);

      // Assert: Empty cells and inner face; bounds back to the owned cells; passage planned and empty; piece gone.
      var space = editor.Map.Spaces[0];
      Assert.Equal(LilCell.Empty, space.GetCell(new LilPoint(8, 0, 0)));
      Assert.Equal(LilCell.Empty, space.GetCell(new LilPoint(8, 0, 1)));
      Assert.True(space.GetFace(new LilFaceRef(new LilPoint(8, 0, 1), EnDimension.Z)).IsEmpty);
      Assert.Equal(Box(0, 0, -1, 8, 3, 1), boundsWithStairs);
      Assert.Equal(Box(0, 0, -1, 5, 3, 1), space.Bounds);
      Assert.Empty(editor.Map.Passages[passage - 1].FeatureIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);
      Assert.Empty(editor.Map.Pieces);
      Assert.True(editor.Map.Features[0].Removed);
      AssertNoDanglingReferences(editor, TestMaps.TwoSpaceHouse.WorldSeed);
    }

    [Fact]
    public void RemoveFeature_CellsCanBeWrittenAgain()
    {
      // Arrange: A ladder in the cellar, removed.
      var editor = NewHouseEditor();
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1) }));

      // Act: Fill its cell with solid.
      editor.SetCell(1, new LilPoint(1, 1, -1), LilCell.Solid());

      // Assert: Written.
      Assert.Equal(LilCell.Solid(), editor.Map.Spaces[0].GetCell(new LilPoint(1, 1, -1)));
    }

    [Fact]
    public void RemoveFeature_UnknownZeroOrRemovedId_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: One, removed.
      var editor = NewHouseEditor();
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1) }));

      // Act/Assert: Removed, zero and unknown ids are rejected.
      AssertRejected<ArgumentException>(editor, () => editor.RemoveFeature(1));
      AssertRejected<ArgumentException>(editor, () => editor.RemoveFeature(0));
      AssertRejected<ArgumentException>(editor, () => editor.RemoveFeature(7));
    }
  }
}
