using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of the editor's box fills across chunk borders: random sequences of owner and cell fills keep bounds tight,
/// stamp exactly the changed chunks and give <see cref="LevelMapEditor.FillChildren"/> its winner rule; failing check
/// passes name the first offending cell or face in (Z, Y, X) order.
/// </summary>
public sealed class LevelMapEditorFillTests
{
  #region Helpers

  /// <summary>The cells the random sequences work in: across the chunk borders at X = 16, Y = 16 and Z = 4.</summary>
  private static readonly LilBox Region = new(new LilPoint(10, 10, 1), new LilPoint(12, 12, 6));

  /// <summary>A random box inside <see cref="Region"/>, at most 8 × 8 × 4 cells.</summary>
  private static LilBox RandomBox(Random random)
  {
    var size = new LilPoint(random.Next(1, 9), random.Next(1, 9), random.Next(1, 5));
    var min = new LilPoint(
      Region.Min.X + random.Next(Region.Size.X - size.X + 1),
      Region.Min.Y + random.Next(Region.Size.Y - size.Y + 1),
      Region.Min.Z + random.Next(Region.Size.Z - size.Z + 1));
    return new LilBox(min, size);
  }

  /// <summary>Owner and cell of every cell of <see cref="Region"/>, one cell around it included.</summary>
  private static Dictionary<LilPoint, (int Owner, LilCell Cell)> Snapshot(LilSpace space)
  {
    var around = new LilBox(new LilPoint(Region.Min.X - 1, Region.Min.Y - 1, Region.Min.Z - 1),
      new LilPoint(Region.Size.X + 2, Region.Size.Y + 2, Region.Size.Z + 2));
    return around.Cells().ToDictionary(cell => cell, cell => (space.GetOwner(cell), space.GetCell(cell)));
  }

  /// <summary>Assert that every live area's and the space's bounds equal a recount from the grids.</summary>
  private static void AssertBoundsTight(LilMap map, string step)
  {
    var areas = TightBounds.OfAreas(map, CancellationToken.None);
    foreach (var area in map.Areas.Where(area => !area.Removed))
      Assert.True(area.Bounds == areas[area.Id - 1], $"{step}: area {area.Id} bounds {area.Bounds}, recount {areas[area.Id - 1]}.");
    var space = map.Spaces[0];
    var tight = TightBounds.OfSpace(space, CancellationToken.None);
    Assert.True(space.Bounds == tight, $"{step}: space bounds {space.Bounds}, recount {tight}.");
  }

  #endregion

  /// <summary>Random sequences of fills against recounts and naive expectations.</summary>
  public sealed class RandomSequenceTests
  {
    /// <summary>Seeds of the sequences.</summary>
    public static TheoryData<int> Seeds => new(Enumerable.Range(0, 200));

    [Theory]
    [MemberData(nameof(Seeds))]
    public void RandomFills_KeepBoundsTight_StampChangedChunks_AndApplyTheWinnerRule(int seed)
    {
      // Arrange: Space 1; root area 1 owning the whole region, with leaf children 2..4 (random priorities); a second
      // root, leaf 5, owning nothing yet.
      var random = new Random(seed);
      var editor = new LevelMapEditor(new LilMap(), 1);
      var map = editor.Map;
      var space = map.Spaces[editor.AddSpace() - 1];
      var parent = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.root"] });
      editor.FillOwners(1, Region, parent);
      var children = Enumerable.Range(0, 3)
        .Select(_ => editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = parent, Priority = random.Next(3), Tags = ["s.child"] }))
        .ToArray();
      var other = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.other"] });
      int[] leaves = [.. children, other, 0];

      for (var step = 0; step < 12; step++)
      {
        // Act: One random fill in a new revision.
        var before = Snapshot(space);
        var revision = editor.BeginRevision();
        var kind = random.Next(4);
        Dictionary<LilPoint, int>? expectedOwners = null;
        string name;
        switch (kind)
        {
          case 0:
          {
            var (box, owner) = (RandomBox(random), leaves[random.Next(leaves.Length)]);
            name = $"step {step}: FillOwners {box} → {owner}";
            editor.FillOwners(1, box, owner);
            break;
          }
          case 1:
          {
            var (cell, owner) = (RandomBox(random).Min, leaves[random.Next(leaves.Length)]);
            name = $"step {step}: SetOwner {cell} → {owner}";
            editor.SetOwner(1, cell, owner);
            break;
          }
          case 2:
          {
            var claims = Enumerable.Range(0, random.Next(1, 4))
              .Select(_ => new LilOwnerClaim(children[random.Next(children.Length)], RandomBox(random))).ToList();
            name = $"step {step}: FillChildren {string.Join(", ", claims)}";
            // The winner rule: the highest priority, then the lowest id, among the claims holding a cell; the parent's
            // own unclaimed cells become free; other cells keep their owner.
            expectedOwners = before.ToDictionary(entry => entry.Key, entry =>
            {
              var best = claims.Where(claim => claim.Box.Contains(entry.Key)).Select(claim => map.Areas[claim.AreaId - 1])
                .OrderByDescending(area => area.Priority).ThenBy(area => area.Id).FirstOrDefault();
              return best?.Id ?? (entry.Value.Owner == parent ? 0 : entry.Value.Owner);
            });
            editor.FillChildren(parent, claims);
            break;
          }
          default:
          {
            var (box, value) = (RandomBox(random), random.Next(2) == 0 ? LilCell.Empty : LilCell.Solid());
            name = $"step {step}: FillCells {box} → {value.Fill}";
            editor.FillCells(1, box, value);
            break;
          }
        }

        // Assert: Bounds are tight; the stamped chunks are exactly those whose content changed; FillChildren follows
        // the winner rule.
        AssertBoundsTight(map, name);
        var after = Snapshot(space);
        var changed = after.Where(entry => entry.Value != before[entry.Key]).Select(entry => ChunkAddressing.ChunkKeyOf(entry.Key))
          .Distinct().OrderBy(key => key, ChunkAddressing.KeyComparer).ToList();
        var stamped = space.ChunkRevisions.Where(entry => entry.Value == revision).Select(entry => entry.Key).ToList();
        Assert.True(changed.SequenceEqual(stamped), $"{name}: changed {string.Join(" ", changed)}, stamped {string.Join(" ", stamped)}.");
        if (expectedOwners is not null)
        {
          var wrong = after.Where(entry => entry.Value.Owner != expectedOwners[entry.Key]).Select(entry => entry.Key).ToList();
          Assert.True(wrong.Count == 0, $"{name}: {wrong.Count} cells with a wrong owner, first {wrong.FirstOrDefault()}.");
        }
      }
    }
  }

  /// <summary>Failing check passes report the first offender in (Z, Y, X) order, whatever chunk it lies in.</summary>
  public sealed class CheckMessageTests
  {
    [Fact]
    public void FillCells_OverFeatureCellsInTwoChunks_NamesTheFirstCell()
    {
      // Arrange: Ladders in cell (3, 5, 0) (chunk (0, 0, 0)) and in cell (20, 1, 0) (chunk (1, 0, 0)); the second
      // comes first in (Z, Y, X) order, the first in chunk order.
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = LilBox.FromCell(new LilPoint(3, 5, 0)) });
      var second = editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = LilBox.FromCell(new LilPoint(20, 1, 0)) });

      // Act: Fill a box holding both.
      var error = Assert.Throws<InvalidOperationException>(() =>
        editor.FillCells(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(24, 8, 1)), LilCell.Solid()));

      // Assert: The message names the ladder at (20, 1, 0).
      Assert.Equal($"Cell {MapText.Format(new LilPoint(20, 1, 0))} belongs to feature {second}; remove the feature first.", error.Message);
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    public void FillFaces_OverOpeningsInTwoChunks_NamesTheFirstFace(EnDimension axis)
    {
      // Arrange: A wall on plane 0 of the axis, U 0..23, V 0..1; a window at U = 3, V = 1 (first chunk) and a doorway
      // at U = 20, V 0..1 (the next chunk along U); one room owns the cells on both sides, so the wall lies inside the space.
      var editor = new LevelMapEditor(new LilMap(), 1);
      editor.AddSpace();
      var room = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      var rooms = axis == EnDimension.X
        ? new LilBox(new LilPoint(-1, 0, 0), new LilPoint(2, 24, 2))
        : new LilBox(new LilPoint(0, -1, 0), new LilPoint(24, 2, 2));
      editor.FillOwners(1, rooms, room);
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f,
      });
      var rect = new LilFaceRect(axis, 0, 0, 0, 24, 2);
      editor.FillFaces(1, rect, new LilFace(wall, 0, 0, 0));
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(axis, 0, 3, 1, 1, 1), Kind = EnOpeningKind.Window, PassableFrom = EnOpeningPass.Both,
      });
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = new LilFaceRect(axis, 0, 20, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.Both,
      });
      var space = editor.Map.Spaces[0];
      var first = rect.Faces().First(face => space.GetFace(face).Opening != 0);

      // Act: Refill the wall without openings.
      var error = Assert.Throws<ArgumentException>(() => editor.FillFaces(1, rect, new LilFace(wall, 0, 0, 0)));

      // Assert: The message names the first face with an opening in the rect's face order.
      Assert.StartsWith($"Face {MapText.Describe(first)} has opening {space.GetFace(first).Opening};", error.Message);
    }
  }
}
