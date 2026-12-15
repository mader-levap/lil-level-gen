using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Exact;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts;

/// <summary>
/// Tests of <see cref="PlacementNudge"/>: a spec refused only because its body would be drawn into a wall is moved off
/// it. Room: <see cref="TestMaps.Exact"/> (0.6 m walls on planes X = 0, X = 4 and Y = 3).
/// </summary>
public sealed class PlacementNudgeTests
{
  /// <summary>Tolerance of position comparisons, metres.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>How far a nudge moves past the hit: the position epsilon.</summary>
  private const float Slack = 0.01f;

  /// <summary>Assert a vector equals another within the tolerance.</summary>
  private static void AssertNear(Vector3 expected, Vector3 actual, string what) =>
    Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"{what}: expected {expected}, got {actual}.");

  [Fact]
  public void TableByAThickWall_IsRefused_ThenNudgedIntoTheNextCell_AndAllowed()
  {
    // Arrange: A 0.8 m table centred in cell (0, 1, 0): 0.2 m into the west wall's half thickness (0.3 m).
    var editor = CreateEditor();
    var spec = OnFloor(Table, 0.5f, 1.5f);
    var before = editor.FindEntityConflicts(spec);

    // Act: Nudge it.
    var nudged = PlacementNudge.TryNudge(editor, spec);

    // Assert: Refused first; moved 0.21 m east, still anchored in its cell, reaching into the next one, and allowed.
    Assert.True(before.Count == 1 && before[0].Code == EnIssueCode.MapEntityHitsBoundary, $"Before: {string.Join(", ", before.Select(issue => issue.Code))}.");
    Assert.NotNull(nudged);
    AssertNear(new Vector3(0.5f + 0.2f + Slack, 1.5f, 0f), nudged!.Position, "Nudged position");
    Assert.True(nudged.Anchor == new LilPoint(0, 1, 0), $"Anchor {nudged.Anchor}.");
    Assert.True(editor.FindEntityConflicts(nudged).Count == 0, "The nudged table is allowed.");
    var cells = EntityFootprint.Cells(Placed(editor, nudged), editor.Map.EntityTypes[Table]);
    Assert.True(cells.Size.X == 2, $"Footprint {cells}: it reaches into the next cell.");
  }

  [Fact]
  public void PivotPushedOutOfItsAnchor_IsReanchored()
  {
    // Arrange: A 1.6 m table over cells x 0..1, its pivot on the plane between them, anchored in the lower cell;
    // 0.1 m into the west wall.
    var editor = CreateEditor();
    var spec = Grid(LongTable, new Vector3(1f, 1.5f, 0f), new LilPoint(0, 1, 0), EnMount.Floor);

    // Act: Nudge it east.
    var nudged = PlacementNudge.TryNudge(editor, spec);

    // Assert: Its pivot now lies in cell x = 1, which becomes its anchor; allowed.
    Assert.NotNull(nudged);
    AssertNear(new Vector3(1f + 0.1f + Slack, 1.5f, 0f), nudged!.Position, "Nudged position");
    Assert.True(nudged.Anchor == new LilPoint(1, 1, 0), $"Anchor {nudged.Anchor}.");
    Assert.True(editor.FindEntityConflicts(nudged).Count == 0, "The nudged table is allowed.");
  }

  [Fact]
  public void TableInACorner_IsMovedOffBothWalls()
  {
    // Arrange: The table in cell (0, 2, 0), 0.2 m into the west wall and 0.2 m into the north wall.
    var editor = CreateEditor();

    // Act: Nudge it.
    var nudged = PlacementNudge.TryNudge(editor, OnFloor(Table, 0.5f, 2.5f));

    // Assert: Two moves, one per wall.
    Assert.NotNull(nudged);
    AssertNear(new Vector3(0.71f, 2.29f, 0f), nudged!.Position, "Nudged position");
    Assert.True(editor.FindEntityConflicts(nudged).Count == 0, "The nudged table is allowed.");
  }

  [Fact]
  public void NudgeIntoAHeldCell_GivesUp()
  {
    // Arrange: A crate filling cell (1, 1, 0), east of the table's cell.
    var editor = CreateEditor();
    editor.AddEntity(OnFloor(Crate, 1.5f, 1.5f));

    // Act: Nudge the table toward it.
    var nudged = PlacementNudge.TryNudge(editor, OnFloor(Table, 0.5f, 1.5f));

    // Assert: Moved, it would overlap the crate.
    Assert.True(nudged is null, $"Expected no nudge, got {nudged?.Position}.");
  }

  [Fact]
  public void OtherConflicts_GiveUpAtOnce_AFreeSpecIsKept()
  {
    // Arrange: A nudged table already in cell (0, 1, 0).
    var editor = CreateEditor();
    editor.AddEntity(PlacementNudge.TryNudge(editor, OnFloor(Table, 0.5f, 1.5f))!);
    var free = OnFloor(Table, 2.5f, 1.5f);

    // Act: Nudge a second table into the same spot, and one that is free.
    var second = PlacementNudge.TryNudge(editor, OnFloor(Table, 0.5f, 1.5f));
    var kept = PlacementNudge.TryNudge(editor, free);

    // Assert: An overlap isn't the wall's fault; a free spec needs no nudge.
    Assert.True(second is null, $"Expected no nudge, got {second?.Position}.");
    Assert.True(kept == free, "A free spec is returned as it is.");
  }

  [Fact]
  public void OtherConflict_GivesUp_EvenWhenAMoveWouldClearIt()
  {
    // Arrange: A plain picture low on the west wall of cell (0, 1, 0), whose face the table near the wall claims.
    var editor = CreateEditor();
    editor.AddEntity(Grid(PlainPicture, new Vector3(0f, 1.5f, 0.5f), new LilPoint(0, 1, 0), EnMount.XMinus,
      Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2)));
    var spec = OnFloor(Table, 0.5f, 1.5f);
    var codes = editor.FindEntityConflicts(spec).Select(issue => issue.Code).ToArray();

    // Act: Nudge the table.
    var nudged = PlacementNudge.TryNudge(editor, spec);

    // Assert: The overlap is not the wall's fault, so no nudge, though moved it would leave the face free.
    Assert.True(codes.Contains(EnIssueCode.MapEntityHitsBoundary) && codes.Contains(EnIssueCode.MapEntityOverlap), $"Codes: {string.Join(", ", codes)}.");
    Assert.True(nudged is null, $"Expected no nudge, got {nudged?.Position}.");
  }

  /// <summary>The entity a spec would add (for its footprint).</summary>
  private static LilEntity Placed(LevelMapEditor editor, LilEntitySpec spec)
  {
    var id = editor.AddEntity(spec);
    return editor.Map.Entities[id - 1];
  }
}
