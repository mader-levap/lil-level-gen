using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests of <see cref="OpeningClearance"/>: runs of joined openings and their clear size.</summary>
public sealed class OpeningClearanceTests
{
  #region Helpers

  /// <summary>Tolerance of size comparisons, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Thicknesses of the test boundary types, meters.</summary>
  private const float Thin = 0.15f, Thick = 0.5f;

  /// <summary>A margin of most tests, meters.</summary>
  private const float Frame = 0.1f;

  /// <summary>
  /// A map with one space owning cells −8..7 on every axis, a thin and a thick wall type, a thin wall on plane Y = 0
  /// (x −3..5, z 0..4) and an editor.
  /// </summary>
  private sealed class Scene
  {
    /// <summary>The editor.</summary>
    public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

    /// <summary>Wall type <see cref="Thick"/> thick.</summary>
    public ushort ThickWall { get; }

    /// <summary>Create the scene.</summary>
    public Scene()
    {
      var space = Editor.AddSpace();
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      Editor.FillOwners(space, new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 16, 16)), area);
      var thin = Type("wall.thin", Thin);
      ThickWall = Type("wall.thick", Thick);
      Fill(new LilFaceRect(EnDimension.Y, 0, -3, 0, 8, 4), thin);
    }

    /// <summary>Add a wall type.</summary>
    private ushort Type(string key, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = key, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      Thickness = thickness,
    });

    /// <summary>Fill a rect of faces with a boundary type.</summary>
    public void Fill(LilFaceRect rect, ushort type) => Editor.FillFaces(1, rect, new LilFace(type, 0, 0, 0));

    /// <summary>Add a 1×1 window on plane Y = 0 at column x, row 1.</summary>
    public int Window(int x, LilInset inset) =>
      Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.Y, 0, x, 1, 1, 1), Kind = EnOpeningKind.Window, Inset = inset });

    /// <summary>Join two openings.</summary>
    public int Join(int a, int b) =>
      Editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(a), B = LilMapObjectRef.Opening(b) });

    /// <summary>The runs, as opening ids in order.</summary>
    public int[][] RunIds() => OpeningClearance.Runs(Editor.Map).Select(run => run.Select(part => part.Opening.Id).ToArray()).ToArray();

    /// <summary>The clear size of the run starting with an opening.</summary>
    public (float Width, float Height) SizeOf(int firstId) =>
      OpeningClearance.Of(OpeningClearance.Runs(Editor.Map).Single(run => run[0].Opening.Id == firstId));
  }

  /// <summary>The same margin on every edge.</summary>
  private static LilInset All(float margin) => new(margin, margin, margin, margin);

  /// <summary>Assert a clear size within <see cref="Tolerance"/>.</summary>
  private static void AssertSize((float Width, float Height) actual, float width, float height) =>
    Assert.True(MathF.Abs(actual.Width - width) <= Tolerance && MathF.Abs(actual.Height - height) <= Tolerance,
      $"Clear {actual.Width} × {actual.Height}, expected {width} × {height}.");

  /// <summary>Assert the runs as id lists.</summary>
  private static void AssertRuns(int[][] actual, params int[][] expected) =>
    Assert.True(actual.Length == expected.Length && actual.Zip(expected).All(pair => pair.First.SequenceEqual(pair.Second)),
      $"Runs [{string.Join("; ", actual.Select(run => string.Join(", ", run)))}], " +
      $"expected [{string.Join("; ", expected.Select(run => string.Join(", ", run)))}].");

  #endregion

  #region One opening

  [Fact]
  public void LoneWindow_IsARunOfOne_ClearOfItsInsets()
  {
    // Arrange: A window in the middle of the wall, uneven insets.
    var scene = new Scene();
    var id = scene.Window(0, new LilInset(0.1f, 0.2f, 0.3f, 0.1f));

    // Act/Assert: One run; 1 − 0.1 − 0.3 wide, 1 − 0.2 − 0.1 high.
    AssertRuns(scene.RunIds(), [id]);
    AssertSize(scene.SizeOf(id), 0.6f, 0.7f);
  }

  [Fact]
  public void WindowByAThickWall_TrimBeatsTheSmallerInset()
  {
    // Arrange: A 0.5 m wall on plane X = 0 inside (y 0..3); the window at its foot with a 0.05 m inset all round.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 0, 0, 0, 3, 4), scene.ThickWall);
    var id = scene.Window(0, All(0.05f));

    // Act/Assert: The min-U margin is the 0.25 m trim, not the inset.
    AssertSize(scene.SizeOf(id), 1 - Thick / 2 - 0.05f, 0.9f);
  }

  #endregion

  #region Runs

  [Fact]
  public void JoinedWindows_AreOneRun_InnerInsetsIgnored()
  {
    // Arrange: Two windows side by side, each framed all round, joined.
    var scene = new Scene();
    var left = scene.Window(0, All(Frame));
    var right = scene.Window(1, All(Frame));
    scene.Join(left, right);

    // Act/Assert: One run 2 m long less the outer frames.
    AssertRuns(scene.RunIds(), [left, right]);
    AssertSize(scene.SizeOf(left), 2 - 2 * Frame, 1 - 2 * Frame);
  }

  [Fact]
  public void RemovedLink_LeavesTwoRuns()
  {
    // Arrange: The joined pair, then the link removed.
    var scene = new Scene();
    var left = scene.Window(0, All(Frame));
    var right = scene.Window(1, All(Frame));
    scene.Editor.RemoveLink(scene.Join(left, right));

    // Act/Assert: Each window on its own.
    AssertRuns(scene.RunIds(), [left], [right]);
    AssertSize(scene.SizeOf(left), 1 - 2 * Frame, 1 - 2 * Frame);
  }

  [Fact]
  public void WallAtTheJoint_SplitsTheRun()
  {
    // Arrange: The joined pair with a 0.5 m wall on plane X = 1 inside, at their joint.
    var scene = new Scene();
    scene.Fill(new LilFaceRect(EnDimension.X, 1, 0, 0, 3, 4), scene.ThickWall);
    var left = scene.Window(0, All(Frame));
    var right = scene.Window(1, All(Frame));
    scene.Join(left, right);

    // Act/Assert: Two runs; each loses half the wall at the joint.
    AssertRuns(scene.RunIds(), [left], [right]);
    AssertSize(scene.SizeOf(left), 1 - Frame - Thick / 2, 1 - 2 * Frame);
    AssertSize(scene.SizeOf(right), 1 - Thick / 2 - Frame, 1 - 2 * Frame);
  }

  [Fact]
  public void RunHeight_IsTheNarrowestParts()
  {
    // Arrange: Two joined windows; the right one has a deeper sill and lintel.
    var scene = new Scene();
    var left = scene.Window(0, All(Frame));
    var right = scene.Window(1, new LilInset(Frame, 0.3f, Frame, 0.2f));
    scene.Join(left, right);

    // Act/Assert: Height 1 − 0.3 − 0.2.
    AssertSize(scene.SizeOf(left), 2 - 2 * Frame, 0.5f);
  }

  [Fact]
  public void ThreeWindows_AddedAndLinkedOutOfOrder_AreOneRunInUOrder()
  {
    // Arrange: Windows at x 2, 0 and 1 (ids 1, 2, 3), linked 1–3, then 3–2.
    var scene = new Scene();
    var east = scene.Window(2, All(Frame));
    var west = scene.Window(0, All(Frame));
    var middle = scene.Window(1, All(Frame));
    scene.Join(east, middle);
    scene.Join(middle, west);

    // Act/Assert: One run west to east, 3 m less the outer frames.
    AssertRuns(scene.RunIds(), [west, middle, east]);
    AssertSize(scene.SizeOf(west), 3 - 2 * Frame, 1 - 2 * Frame);
  }

  [Fact]
  public void UnmeasuredOpenings_AreLeftOut()
  {
    // Arrange: Three windows; the joined pair's right part gets an invalid inset, and the third is removed.
    var scene = new Scene();
    var left = scene.Window(0, All(Frame));
    var right = scene.Window(1, All(Frame));
    var removed = scene.Window(3, All(Frame));
    scene.Join(left, right);
    scene.Editor.Map.Openings[right - 1].Inset = new LilInset(0.6f, 0, 0.6f, 0);
    scene.Editor.RemoveOpening(removed);

    // Act/Assert: Only the left window, on its own (its inner inset counts again).
    AssertRuns(scene.RunIds(), [left]);
    AssertSize(scene.SizeOf(left), 1 - 2 * Frame, 1 - 2 * Frame);
  }

  [Fact]
  public void Runs_SameMapTwice_AreEqual()
  {
    // Arrange: Two runs.
    var scene = new Scene();
    var a = scene.Window(0, All(Frame));
    var b = scene.Window(1, All(Frame));
    scene.Window(3, All(Frame));
    scene.Join(a, b);

    // Act/Assert: Deterministic.
    var first = OpeningClearance.Runs(scene.Editor.Map);
    var second = OpeningClearance.Runs(scene.Editor.Map);
    Assert.True(first.Count == second.Count && first.Zip(second).All(pair => pair.First.SequenceEqual(pair.Second)), "Two calls differ.");
  }

  #endregion
}
