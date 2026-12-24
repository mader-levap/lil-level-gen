using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.HousePlan;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// Tests of <see cref="PanelOutline"/>: every kind of step, on every plane. Scenes are drawn as a slab on Z = 0 with walls
/// under it; an edge of its outline is named like the wall that would stand on it.
/// </summary>
public sealed class PanelOutlineTests
{
  /// <summary>Thicknesses, meters: the slab whose outline is followed, and the walls.</summary>
  private const float Followed = 0.4f, Crossing = 0.5f;

  /// <summary>A scene: its slab and walls, the edge to step from toward plus, and the edge arrived at with the sign there.</summary>
  private sealed record Case(LilFaceRef[] Slab, LilFaceRef[] Walls, LilFaceRef From, LilFaceRef? To = null, int Sign = 1);

  /// <summary>A slab of 4×4 cells, and the same with a hole at (2, 2).</summary>
  private static readonly LilFaceRef[] Whole = [.. SlabOn(0, 4, 4)], Holed = [.. SlabOn(0, 4, 4).Where(face => face.Cell is not { X: 2, Y: 2 })];

  /// <summary>Scenes by the step they give.</summary>
  private static readonly (EnOutlineStep Step, Case Case)[] Cases =
  [
    (EnOutlineStep.Edge, new(Whole, [], X(4, 1, 0), X(4, 2, 0))),
    (EnOutlineStep.OuterCorner, new(Whole, [], X(4, 3, 0), Y(3, 4, 0), -1)),
    (EnOutlineStep.InnerCorner, new(Holed, [], X(2, 2, 0), Y(2, 3, 0))),
    (EnOutlineStep.InLine, new(Whole, [X(4, 2, -1)], X(4, 1, 0))),
    (EnOutlineStep.InLineInside, new(Holed, [X(2, 3, -1)], X(2, 2, 0))),
    (EnOutlineStep.SideInner, new(Holed, [Y(2, 3, -1)], X(2, 2, 0))),
    (EnOutlineStep.SideInner, new(Holed, [Y(1, 3, -1)], X(2, 2, 0))),
    (EnOutlineStep.SideOuter, new(Whole, [Y(3, 4, -1)], X(4, 3, 0))),
    (EnOutlineStep.NoEnd, new([Z(3, 1, 0), Z(4, 2, 0)], [], X(4, 1, 0))),
  ];

  /// <summary>Direction of an edge named like a wall.</summary>
  private static EnDimension Along(LilFaceRef edge) => edge.Axis == EnDimension.X ? EnDimension.Y : EnDimension.X;

  [Fact]
  public void Next_EveryKindOfStep_IsTheSameInEveryOrientation()
  {
    for (var index = 0; index < Cases.Length; index++)
    for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
    {
      // Arrange: The scene in an orientation.
      var (step, scene) = Cases[index];
      var map = new TurnedMap(orientation);
      foreach (var face in scene.Slab) map.Set(face, Followed);
      foreach (var face in scene.Walls) map.Set(face, Crossing);
      var faces = map.Space.CreateAccessor();
      var what = $"Case {index}, orientation {orientation}";

      // Act: Step from the edge.
      var isFree = PanelOutline.TryGetFree(map.Map, ref faces, map.Edge(scene.From.Cell, Along(scene.From)), map.Axis(Along(scene.From)),
        map.Axis(EnDimension.Z),
        EnCrossingSides.Both, out var from);
      var (edge, direction) = (from, map.Sign(Along(scene.From)));
      var result = PanelOutline.Next(map.Map, ref faces, ref edge, ref direction, EnCrossingSides.Both, out _, out _, out var half);

      // Assert: The kind of step, the panel in line, and where it arrives: nowhere, or at a free edge of the outline.
      Assert.True(isFree && result == step, $"{what}: {result}, expected {step}.");
      Assert.True(half == (step is EnOutlineStep.InLine or EnOutlineStep.InLineInside ? Crossing / 2 : 0), $"{what}: half {half}.");
      if (scene.To is not { } to)
      {
        Assert.True((edge, direction) == (from, map.Sign(Along(scene.From))), $"{what}: moved to {edge}.");
        continue;
      }
      var isEdge = PanelOutline.TryGetFree(map.Map, ref faces, map.Edge(to.Cell, Along(to)), map.Axis(Along(to)), map.Axis(EnDimension.Z), EnCrossingSides.Both,
        out var expected);
      Assert.True(isEdge && edge == expected && direction == scene.Sign * map.Sign(Along(to)), $"{what}: {edge}, {direction}.");
    }
  }

  [Fact]
  public void Next_PanelOnOneSideOnly_CountsForThatSideAndForBoth()
  {
    for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
    foreach (var z in new[] { -1, 0 })
    {
      // Arrange: A panel in line, on one side of the followed plane.
      var map = new TurnedMap(orientation);
      foreach (var face in Whole) map.Set(face, Followed);
      map.Set(X(4, 2, z), Crossing);
      var faces = map.Space.CreateAccessor();
      var isPlus = (z == 0 ? 1 : -1) * map.Sign(EnDimension.Z) > 0;

      foreach (var sides in new[] { EnCrossingSides.Both, EnCrossingSides.Minus, EnCrossingSides.Plus })
      {
        // Act: Step toward it, and ask at it.
        Assert.True(PanelOutline.TryGetFree(map.Map, ref faces, map.Edge(new LilPoint(4, 1, 0), EnDimension.Y), map.Axis(EnDimension.Y),
          map.Axis(EnDimension.Z), sides, out var edge), $"Orientation {orientation}, z {z}, {sides}: start edge is not free.");
        var direction = map.Sign(EnDimension.Y);
        var step = PanelOutline.Next(map.Map, ref faces, ref edge, ref direction, sides, out _, out _, out _);
        var isFree = PanelOutline.TryGetFree(map.Map, ref faces, map.Edge(new LilPoint(4, 2, 0), EnDimension.Y), map.Axis(EnDimension.Y),
          map.Axis(EnDimension.Z), sides, out _);

        // Assert: It ends the outline unless only the other side counts.
        var isCounted = sides == EnCrossingSides.Both || sides == EnCrossingSides.Plus == isPlus;
        Assert.True((step, isFree) == (isCounted ? EnOutlineStep.InLine : EnOutlineStep.Edge, !isCounted),
          $"Orientation {orientation}, z {z}, {sides}: {step}, free {isFree}.");
      }
    }
  }
}
