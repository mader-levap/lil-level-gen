using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>What a room shows from above.</summary>
/// <param name="Boxes">Floor, walls, openings and the things drawn as plain boxes; they may overlap.</param>
/// <param name="Shapes">The things whose assets say how they look from above. They are not among the boxes.</param>
internal sealed record RoomPlan(IReadOnlyList<SceneBox> Boxes, IReadOnlyList<ShapedThing> Shapes);

/// <summary>A thing drawn by its shape from above, not as a box.</summary>
/// <param name="Outlines">Corners of its shapes, meters, in the scene; later ones cover earlier ones. At least one.</param>
/// <param name="Top">Height of its top, meters: only higher things cover it.</param>
/// <param name="Color">Its color <c>#rrggbb</c>.</param>
internal sealed record ShapedThing(IReadOnlyList<IReadOnlyList<Vector2>> Outlines, float Top, string Color)
{
  /// <summary>The thing after quarter turns about the Z axis (+X to +Y).</summary>
  /// <param name="turns">Number of turns; may be negative.</param>
  public ShapedThing Turned(int turns)
  {
    Vector2 Turn(Vector2 point)
    {
      for (var turn = ((turns % 4) + 4) % 4; turn > 0; turn--) point = new Vector2(-point.Y, point.X);
      return point;
    }
    return this with { Outlines = Outlines.Select(outline => (IReadOnlyList<Vector2>)outline.Select(Turn).ToList()).ToList() };
  }
}
