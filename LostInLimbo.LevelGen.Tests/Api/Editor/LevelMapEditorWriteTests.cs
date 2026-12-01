using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.PlannedTree;

using static LostInLimbo.LevelGen.Tests.Helpers.BoundsHelpers;
namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests random write sequences mixing cells, faces and owners on <see cref="LevelMapEditor"/>: bounds stay
/// tight, construction rebuilds and repairs them, and pause/resume continues identically.
/// </summary>
public sealed class LevelMapEditorWriteTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.PlannedTree"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.PlannedTree.CreateEditor();

  /// <summary>Deep copy of a map.</summary>
  private static LilMap Copy(LilMap map) => WorldCopy.Copy(new LilWorld { Map = map })!.Map;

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
}
