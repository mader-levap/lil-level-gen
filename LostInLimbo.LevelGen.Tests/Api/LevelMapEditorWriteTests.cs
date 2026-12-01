using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests the geometry and ownership writes of <see cref="LevelMapEditor"/> (<c>SetCell</c>, <c>FillCells</c>,
/// <c>SetFace</c>, <c>FillFaces</c>, <c>SetOwner</c>, <c>FillOwners</c>): bounds stay tight, construction
/// rebuilds and repairs them, pause/resume continues identically, and rejected writes change nothing.
/// </summary>
public sealed class LevelMapEditorWriteTests
{
  #region Helpers

  /// <summary>World seed shared by the tests.</summary>
  private const long WorldSeed = 77;

  /// <summary>
  /// Ids of a small tree in space 1: root (1, expanded) with leaf A (2) and B (3, expanded) with leaves B1 (4)
  /// and B2 (5); space 2 holds nothing yet.
  /// </summary>
  private const int Root = 1, LeafA = 2, NodeB = 3, LeafB1 = 4, LeafB2 = 5;

  /// <summary>Editor over a map with two spaces, the tree above, a wall type (1) and a finish (1).</summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), WorldSeed);
    editor.AddSpace();
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f });
    editor.AddFinish("plaster");
    var root = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root });
    var nodeB = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = root });
    editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = nodeB });
    editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = nodeB });
    return editor;
  }

  /// <summary>Box from min and max corner (both inclusive).</summary>
  private static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Deep copy of a map.</summary>
  private static LilMap Copy(LilMap map) => WorldCopy.Copy(new LilWorld { Map = map })!.Map;

  /// <summary>Asserts that an action throws <typeparamref name="TException"/> and leaves the map unchanged.</summary>
  private static void AssertRejected<TException>(LilMap map, Action act) where TException : Exception
  {
    var before = Copy(map);
    Assert.Throws<TException>(act);
    DeepAssert.Equal(before, map);
  }

  /// <summary>
  /// Asserts that every stored bounds equals the tight box computed from scratch from the grids: spaces over
  /// their cells in use, areas over the cells owned by them and their same-space live descendants.
  /// </summary>
  private static void AssertBoundsTight(LilMap map)
  {
    var spaceBoxes = new Dictionary<int, (LilPoint Min, LilPoint Max)>();
    var areaBoxes = new Dictionary<int, (LilPoint Min, LilPoint Max)>();
    foreach (var space in map.Spaces.Live())
    {
      foreach (var key in space.Geometry.SortedKeys)
      {
        space.Geometry.TryGet(key, out var chunk);
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          if (chunk!.Cells[index].Fill != EnCellFill.Empty) Grow(spaceBoxes, space.Id, ChunkAddressing.CellAt(chunk.Origin, index));
        }
      }

      foreach (var key in space.Owners.SortedKeys)
      {
        space.Owners.TryGet(key, out var chunk);
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          var owner = chunk!.Owner[index];
          if (owner == 0) continue;
          var cell = ChunkAddressing.CellAt(chunk.Origin, index);
          Grow(spaceBoxes, space.Id, cell);
          for (var areaId = owner; areaId != 0; areaId = map.Areas[areaId - 1].ParentId)
          {
            if (map.Areas[areaId - 1].SpaceId == space.Id) Grow(areaBoxes, areaId, cell);
          }
        }
      }
    }

    foreach (var space in map.Spaces)
      Assert.True(ToBox(spaceBoxes, space.Id) == space.Bounds, $"Space {space.Id}: stored {space.Bounds}, expected {ToBox(spaceBoxes, space.Id)}.");
    foreach (var area in map.Areas)
      Assert.True(ToBox(areaBoxes, area.Id) == area.Bounds, $"Area {area.Id}: stored {area.Bounds}, expected {ToBox(areaBoxes, area.Id)}.");

    static void Grow(Dictionary<int, (LilPoint Min, LilPoint Max)> boxes, int id, LilPoint cell)
    {
      boxes[id] = boxes.TryGetValue(id, out var box)
        ? (new LilPoint(Math.Min(box.Min.X, cell.X), Math.Min(box.Min.Y, cell.Y), Math.Min(box.Min.Z, cell.Z)),
           new LilPoint(Math.Max(box.Max.X, cell.X), Math.Max(box.Max.Y, cell.Y), Math.Max(box.Max.Z, cell.Z)))
        : (cell, cell);
    }

    static LilBox? ToBox(Dictionary<int, (LilPoint Min, LilPoint Max)> boxes, int id) =>
      boxes.TryGetValue(id, out var box) ? Box(box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z) : null;
  }

  /// <summary>
  /// Applies <paramref name="count"/> seeded random writes in a region crossing chunk borders and negative
  /// coordinates: cells, faces and owners, single and filled.
  /// </summary>
  private static void RandomWrites(LevelMapEditor editor, SeededRandom random, int count)
  {
    int[] owners = [0, LeafA, LeafB1, LeafB2];
    LilCell[] cells = [LilCell.Empty, LilCell.Solid(), LilCell.Solid(1)];
    LilPoint Cell() => new(random.NextInt(-20, 20), random.NextInt(-6, 6), random.NextInt(-5, 6));

    for (var step = 0; step < count; step++)
    {
      switch (random.NextInt(5))
      {
        case 0:
          editor.SetCell(1, Cell(), cells[random.NextInt(cells.Length)]);
          break;
        case 1:
          editor.SetOwner(1, Cell(), owners[random.NextInt(owners.Length)]);
          break;
        case 2:
        {
          var min = Cell();
          editor.FillCells(1, new LilBox(min, new LilPoint(random.NextInt(1, 6), random.NextInt(1, 4), random.NextInt(1, 4))), cells[random.NextInt(cells.Length)]);
          break;
        }
        case 3:
        {
          var min = Cell();
          editor.FillOwners(1, new LilBox(min, new LilPoint(random.NextInt(1, 6), random.NextInt(1, 4), random.NextInt(1, 4))), owners[random.NextInt(owners.Length)]);
          break;
        }
        default:
          editor.SetFace(1, new LilFaceRef(Cell(), (EnDimension)random.NextInt(3)), new LilFace((ushort)random.NextInt(2), 0, (ushort)random.NextInt(2), 0));
          break;
      }
    }
  }

  #endregion

  /// <summary>Area and space bounds on ownership writes.</summary>
  public sealed class OwnershipBoundsTests
  {
    [Fact]
    public void SetOwner_Claiming_GrowsLeafEveryAncestorAndSpace()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var areas = editor.Map.Areas;

      // Act: B1 claims two cells far apart.
      editor.SetOwner(1, new LilPoint(-3, 0, 0), LeafB1);
      editor.SetOwner(1, new LilPoint(4, 2, -1), LeafB1);

      // Assert: B1, B, the root and the space share the tight box; A has none.
      var expected = Box(-3, 0, -1, 4, 2, 0);
      Assert.Equal(expected, areas[LeafB1 - 1].Bounds);
      Assert.Equal(expected, areas[NodeB - 1].Bounds);
      Assert.Equal(expected, areas[Root - 1].Bounds);
      Assert.Equal(expected, editor.Map.Spaces[0].Bounds);
      Assert.Null(areas[LeafA - 1].Bounds);
    }

    [Fact]
    public void SetOwner_LosingCells_ShrinksAndEndsAtNull()
    {
      // Arrange: B1 owns two cells.
      var editor = NewEditor();
      editor.SetOwner(1, new LilPoint(0, 0, 0), LeafB1);
      editor.SetOwner(1, new LilPoint(9, 0, 0), LeafB1);

      // Act: Free the far cell, then the last one.
      editor.SetOwner(1, new LilPoint(9, 0, 0), 0);
      var afterFirst = editor.Map.Areas[LeafB1 - 1].Bounds;
      editor.SetOwner(1, new LilPoint(0, 0, 0), 0);

      // Assert: Shrunk to one cell, then gone everywhere.
      Assert.Equal(LilBox.FromCell(default), afterFirst);
      Assert.All(editor.Map.Areas, area => Assert.Null(area.Bounds));
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }

    [Fact]
    public void SetOwner_MovingCellBetweenSiblings_UpdatesBothAndKeepsParent()
    {
      // Arrange: B1 and B2 each own one cell.
      var editor = NewEditor();
      editor.SetOwner(1, new LilPoint(0, 0, 0), LeafB1);
      editor.SetOwner(1, new LilPoint(5, 0, 0), LeafB2);
      var parentBefore = editor.Map.Areas[NodeB - 1].Bounds;

      // Act: Hand B2's cell to B1.
      editor.SetOwner(1, new LilPoint(5, 0, 0), LeafB1);

      // Assert: B1 grew, B2 lost everything, the common parent is unchanged.
      Assert.Equal(Box(0, 0, 0, 5, 0, 0), editor.Map.Areas[LeafB1 - 1].Bounds);
      Assert.Null(editor.Map.Areas[LeafB2 - 1].Bounds);
      Assert.Equal(parentBefore, editor.Map.Areas[NodeB - 1].Bounds);
    }

    [Fact]
    public void SetOwner_InChildSpace_SkipsAncestorsInOtherSpaces()
    {
      // Arrange: A leaf in space 2 under A... A is a leaf in space 1, so add a child to it in space 2.
      var editor = NewEditor();
      var inside = editor.AddArea(new LilAreaSpec { SpaceId = 2, ParentId = LeafA });

      // Act: The space-2 leaf claims a cell.
      editor.SetOwner(2, new LilPoint(1, 1, 1), inside);

      // Assert: It and space 2 get bounds; its space-1 ancestors don't.
      Assert.Equal(LilBox.FromCell(new LilPoint(1, 1, 1)), editor.Map.Areas[inside - 1].Bounds);
      Assert.Equal(LilBox.FromCell(new LilPoint(1, 1, 1)), editor.Map.Spaces[1].Bounds);
      Assert.Null(editor.Map.Areas[LeafA - 1].Bounds);
      Assert.Null(editor.Map.Areas[Root - 1].Bounds);
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }

    [Fact]
    public void FillOwners_ClaimsWholeBox()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var box = Box(-17, -1, -2, 2, 3, 5);

      // Act: A claims a box across chunk borders.
      editor.FillOwners(1, box, LeafA);

      // Assert: Owner and bounds cover the box.
      Assert.Equal(box, editor.Map.Areas[LeafA - 1].Bounds);
      Assert.Equal(LeafA, editor.Map.Spaces[0].GetOwner(new LilPoint(-17, 3, 5)));
      AssertBoundsTight(editor.Map);
    }
  }

  /// <summary>Space bounds on geometry writes.</summary>
  public sealed class SpaceBoundsTests
  {
    [Fact]
    public void SetCell_SolidCells_GrowAndShrinkSpaceBounds()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();

      // Act: Two solid cells, then one cleared.
      editor.SetCell(1, new LilPoint(-1, -1, -1), LilCell.Solid());
      editor.SetCell(1, new LilPoint(2, 2, 2), LilCell.Solid(1));
      var grown = editor.Map.Spaces[0].Bounds;
      editor.SetCell(1, new LilPoint(2, 2, 2), LilCell.Empty);

      // Assert: Grown over both, then shrunk to the remaining one; areas untouched.
      Assert.Equal(Box(-1, -1, -1, 2, 2, 2), grown);
      Assert.Equal(LilBox.FromCell(new LilPoint(-1, -1, -1)), editor.Map.Spaces[0].Bounds);
      Assert.All(editor.Map.Areas, area => Assert.Null(area.Bounds));
    }

    [Fact]
    public void FaceWrites_DoNotChangeBounds()
    {
      // Arrange: Editor with one solid cell.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid());

      // Act: Faces far away, including a roof face above the cell.
      editor.SetFace(1, new LilFaceRef(new LilPoint(30, 30, 30), EnDimension.X), new LilFace(1, 1, 0, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 0, 0, 3, 3), new LilFace(1, 0, 0, 0));

      // Assert: The space still covers only the cell.
      Assert.Equal(LilBox.FromCell(default), editor.Map.Spaces[0].Bounds);
    }

    [Fact]
    public void CellStillInUse_KeepsSpaceBounds()
    {
      // Arrange: A solid cell owned by A.
      var editor = NewEditor();
      var cell = new LilPoint(3, 3, 3);
      editor.SetCell(1, cell, LilCell.Solid());
      editor.SetOwner(1, cell, LeafA);

      // Act: Swap the owner, then empty the cell while it stays owned.
      editor.SetOwner(1, cell, LeafB1);
      editor.SetCell(1, cell, LilCell.Empty);
      var stillOwned = editor.Map.Spaces[0].Bounds;
      editor.SetOwner(1, cell, 0);

      // Assert: In use while owned or solid; free and empty at the end.
      Assert.Equal(LilBox.FromCell(cell), stillOwned);
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }
  }

  /// <summary>Random sequences, pause/resume and construction.</summary>
  public sealed class SequenceTests
  {
    [Fact]
    public void RandomWrites_KeepEveryBoundsTight()
    {
      // Arrange: Editor and a seeded random.
      var editor = NewEditor();
      var random = new SeededRandom(20261201);

      for (var round = 0; round < 10; round++)
      {
        // Act: A batch of random writes.
        RandomWrites(editor, random, 60);

        // Assert: Every bounds equals the box computed from the grids.
        AssertBoundsTight(editor.Map);
      }
    }

    [Fact]
    public void EditorOnCopyMidSequence_ContinuesLikeOriginal_AndLeavesSourceUntouched()
    {
      // Arrange: A first half of writes; then a copy with its own editor.
      var original = NewEditor();
      RandomWrites(original, new SeededRandom(1), 200);
      var copy = Copy(original.Map);
      var resumed = new LevelMapEditor(copy, WorldSeed);

      // Act: The same second half, once through each editor; then extra writes on the copy only.
      RandomWrites(original, new SeededRandom(2), 200);
      RandomWrites(resumed, new SeededRandom(2), 200);
      var originalAfter = Copy(original.Map);
      var resumedAfter = Copy(copy);
      RandomWrites(resumed, new SeededRandom(3), 50);

      // Assert: Identical after the same writes; the copy's extra writes never reached the original.
      DeepAssert.Equal(originalAfter, resumedAfter);
      DeepAssert.Equal(originalAfter, original.Map);
      AssertBoundsTight(copy);
    }

    [Fact]
    public void EditorOnSameMapMidSequence_ContinuesLikeOriginal()
    {
      // Arrange: The same writes, once straight and once split across two editors on one map.
      var straight = NewEditor();
      RandomWrites(straight, new SeededRandom(5), 150);
      RandomWrites(straight, new SeededRandom(6), 150);

      var paused = NewEditor();
      RandomWrites(paused, new SeededRandom(5), 150);

      // Act: Resume through a new editor on the same map.
      RandomWrites(new LevelMapEditor(paused.Map, WorldSeed), new SeededRandom(6), 150);

      // Assert: Identical maps.
      DeepAssert.Equal(straight.Map, paused.Map);
    }

    [Fact]
    public void EditorOnLoadedMap_KeepsBoundsTightOnLaterWrites()
    {
      // Arrange: A map with content, saved and loaded.
      var editor = NewEditor();
      RandomWrites(editor, new SeededRandom(8), 200);
      using var stream = new MemoryStream();
      LevelGenWorldSerializer.Write(new LilWorld { Map = editor.Map }, stream);
      stream.Position = 0;
      var loaded = LevelGenWorldSerializer.Read(stream).Map;

      // Act: Continue writing through an editor on the loaded map.
      RandomWrites(new LevelMapEditor(loaded, WorldSeed), new SeededRandom(9), 200);

      // Assert: Bounds stay tight.
      AssertBoundsTight(loaded);
    }

    [Fact]
    public void Construction_RepairsStaleBounds()
    {
      // Arrange: A map with content whose stored bounds were then broken by hand.
      var editor = NewEditor();
      RandomWrites(editor, new SeededRandom(10), 200);
      var map = editor.Map;
      map.Spaces[0].Bounds = null;
      map.Areas[Root - 1].Bounds = Box(0, 0, 0, 100, 100, 100);
      map.Areas[LeafB2 - 1].Bounds = LilBox.FromCell(new LilPoint(-50, 0, 0));

      // Act: Construct a new editor.
      _ = new LevelMapEditor(map, WorldSeed);

      // Assert: Every bounds is tight again.
      AssertBoundsTight(map);
    }
  }

  /// <summary>Rejected writes.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void SetCell_InvalidValues_ThrowArgumentException()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var cell = new LilPoint(0, 0, 0);

      // Act/Assert: Non-canonical, feature and undefined-fill cells.
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, new LilCell(EnCellFill.Empty, EnCellShape.Full, 1, 0)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, new LilCell(EnCellFill.Solid, EnCellShape.Full, 0, 3)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, LilCell.OfFeature(1)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, new LilCell((EnCellFill)9, EnCellShape.Full, 0, 0)));
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetCell(1, cell, LilCell.Solid(2)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.FillCells(1, Box(0, 0, 0, 1, 1, 1), LilCell.OfFeature(1)));
    }

    [Fact]
    public void CellWrites_OverFeatureCell_ThrowInvalidOperationException()
    {
      // Arrange: A feature cell written raw (features come in phase 9) and a feature to own it.
      var editor = NewEditor();
      editor.Map.Features.Add(new LilFeature { Id = 1, SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = LilBox.FromCell(new LilPoint(2, 0, 0)) });
      editor.Map.Spaces[0].WriteCell(new LilPoint(2, 0, 0), LilCell.OfFeature(1));
      editor = new LevelMapEditor(editor.Map, WorldSeed);

      // Act/Assert: Neither a single write nor a box over it may overwrite the feature.
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.SetCell(1, new LilPoint(2, 0, 0), LilCell.Empty));
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.FillCells(1, Box(0, 0, 0, 3, 0, 0), LilCell.Solid()));
    }

    [Fact]
    public void FaceWrites_ChangingOpeningOrBadIndices_Throw()
    {
      // Arrange: A face carrying opening 1 (stamped raw; openings come in phase 9).
      var editor = NewEditor();
      var cut = new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X);
      editor.Map.Openings.Add(new LilOpening { Id = 1, SpaceId = 1, Rect = LilFaceRect.FromFace(cut), Kind = EnOpeningKind.Doorway });
      editor.Map.Spaces[0].WriteFace(cut, new LilFace(1, 0, 0, 1));
      editor = new LevelMapEditor(editor.Map, WorldSeed);
      var plain = new LilFaceRef(new LilPoint(5, 0, 0), EnDimension.X);

      // Act/Assert: Clearing or stamping an opening, indices out of range, a rect over the cut face.
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetFace(1, cut, new LilFace(1, 0, 0, 0)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(1, 0, 0, 1)));
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(2, 0, 0, 0)));
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(1, 0, 2, 0)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, -1, 0, 3, 1), new LilFace(1, 0, 0, 0)));

      // Act: Changing finishes while keeping the opening is allowed.
      editor.SetFace(1, cut, new LilFace(1, 1, 1, 1));

      // Assert: Written.
      Assert.Equal(new LilFace(1, 1, 1, 1), editor.Map.Spaces[0].GetFace(cut));
    }

    [Fact]
    public void OwnerWrites_InvalidArea_Throw()
    {
      // Arrange: Editor with the tree, a removed leaf and a leaf in space 2.
      var editor = NewEditor();
      var removed = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = NodeB });
      editor.Map.Areas[removed - 1].Removed = true;
      var inside = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
      var cell = new LilPoint(0, 0, 0);

      // Act/Assert: Unknown, removed and foreign-space areas, and non-leaves.
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(1, cell, 99));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(1, cell, removed));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(1, cell, inside));
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.SetOwner(1, cell, NodeB));
      AssertRejected<InvalidOperationException>(editor.Map, () => editor.FillOwners(1, Box(0, 0, 0, 2, 2, 2), Root));
    }

    [Fact]
    public void Writes_OutsideLimitsOrInBadSpace_Throw()
    {
      // Arrange: Editor with the tree and a removed space 3.
      var editor = NewEditor();
      var removed = editor.AddSpace();
      editor.Map.Spaces[removed - 1].Removed = true;
      var beyond = new LilPoint(CoordinateLimits.MaxCoordinate, 0, 0);
      var tooBig = new LilBox(new LilPoint(CoordinateLimits.MaxCoordinate - 1, 0, 0), new LilPoint(2, 1, 1));

      // Act/Assert: Coordinates beyond the limits.
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetCell(1, beyond, LilCell.Solid()));
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetOwner(1, beyond, LeafA));
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, new LilFaceRef(beyond with { X = CoordinateLimits.MaxCoordinate + 1 }, EnDimension.X), new LilFace(1, 0, 0, 0)));
      AssertRejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, new LilFaceRef(default, (EnDimension)7), new LilFace(1, 0, 0, 0)));
      AssertRejected<ArgumentException>(editor.Map, () => editor.FillCells(1, tooBig, LilCell.Solid()));
      AssertRejected<ArgumentException>(editor.Map, () => editor.FillOwners(1, tooBig, LeafA));
      AssertRejected<ArgumentException>(editor.Map, () => editor.FillCells(1, new LilBox(default, new LilPoint(0, 1, 1)), LilCell.Solid()));

      // Act/Assert: Unknown and removed spaces.
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetCell(9, default, LilCell.Solid()));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetOwner(removed, default, 0));
      AssertRejected<ArgumentException>(editor.Map, () => editor.SetFace(removed, new LilFaceRef(default, EnDimension.Z), new LilFace(1, 0, 0, 0)));
    }

    [Fact]
    public void FaceOnTopPlane_IsAllowed()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var roof = new LilFaceRef(new LilPoint(0, 0, CoordinateLimits.MaxCoordinate), EnDimension.Z);

      // Act: Write the face on plane MaxCoordinate.
      editor.SetFace(1, roof, new LilFace(1, 0, 0, 0));

      // Assert: Written; bounds unaffected.
      Assert.Equal(new LilFace(1, 0, 0, 0), editor.Map.Spaces[0].GetFace(roof));
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }
  }
}
