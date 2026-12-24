using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Pictures.Scenes;

/// <summary>What a box of a scene is.</summary>
internal enum EnBoxKind
{
  /// <summary>A block of a wall or slab.</summary>
  Panel,

  /// <summary>A door or window, drawn as one solid box in place of frame and leaf or glass.</summary>
  Opening,

  /// <summary>A filler the library adds where panels meet.</summary>
  Filler,

  /// <summary>A strip where two looks meet. Only in scenes that show them (<see cref="Scene.ShowsSeams"/>).</summary>
  Seam,

  /// <summary>A door's threshold. Only in scenes that show seams.</summary>
  Threshold,
}

/// <summary>One box to draw, in meters (Z is up).</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
/// <param name="FinishX">Finish of the sides perpendicular to X.</param>
/// <param name="FinishY">Finish of the sides perpendicular to Y.</param>
/// <param name="FinishZ">Finish of the top and of the bottom, which no view shows.</param>
internal sealed record SceneBox(EnBoxKind Kind, Vector3 Min, Vector3 Max, string FinishX, string FinishY, string FinishZ)
{
  /// <summary>Slack when comparing positions, meters.</summary>
  public const float Tolerance = 1e-4f;

  /// <summary>Index of the library's piece it belongs to: a panel can have two boxes. Not kept in a <see cref="BoxFile"/>.</summary>
  public int Piece { get; init; }

  /// <summary>
  /// Its sides, along the scene's axes, that nobody can see: those the library calls hidden, and the one between a panel's two
  /// boxes. None for a door or window. Not kept in a <see cref="BoxFile"/>.
  /// </summary>
  public EnPieceSides HiddenSides { get; init; }

  /// <summary>The finish of the sides perpendicular to an axis (0 X, 1 Y, 2 Z).</summary>
  public string Finish(int axis) => axis switch
  {
    0 => FinishX,
    1 => FinishY,
    2 => FinishZ,
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Not an axis index."),
  };

  /// <summary>The same box with one finish on every side.</summary>
  public SceneBox WithFinish(string finish) => this with { FinishX = finish, FinishY = finish, FinishZ = finish };

  /// <summary>Whether all of it lies in a region, borders included (within <see cref="Tolerance"/>).</summary>
  public bool IsWithin(Vector3 min, Vector3 max) =>
    Min.X >= min.X - Tolerance && Min.Y >= min.Y - Tolerance && Min.Z >= min.Z - Tolerance
    && Max.X <= max.X + Tolerance && Max.Y <= max.Y + Tolerance && Max.Z <= max.Z + Tolerance;

  /// <summary>The box moved by an offset.</summary>
  public SceneBox Moved(Vector3 offset) => this with { Min = Min + offset, Max = Max + offset };

  /// <summary>The box after quarter turns about the Z axis (+X to +Y), so that a view shows its other sides.</summary>
  /// <param name="turns">Number of turns; may be negative.</param>
  public SceneBox Turned(int turns)
  {
    var box = this;
    for (var turn = ((turns % 4) + 4) % 4; turn > 0; turn--)
    {
      box = box with
      {
        Min = new Vector3(-box.Max.Y, box.Min.X, box.Min.Z), Max = new Vector3(-box.Min.Y, box.Max.X, box.Max.Z),
        FinishX = box.FinishY, FinishY = box.FinishX, HiddenSides = Turned(box.HiddenSides),
      };
    }
    return box;
  }

  /// <summary>Sides after a quarter turn: +X goes to +Y, +Y to -X.</summary>
  private static EnPieceSides Turned(EnPieceSides sides)
  {
    var result = sides & (EnPieceSides.MinZ | EnPieceSides.MaxZ);
    if ((sides & EnPieceSides.MinX) != 0) result |= EnPieceSides.MinY;
    if ((sides & EnPieceSides.MaxX) != 0) result |= EnPieceSides.MaxY;
    if ((sides & EnPieceSides.MinY) != 0) result |= EnPieceSides.MaxX;
    if ((sides & EnPieceSides.MaxY) != 0) result |= EnPieceSides.MinX;
    return result;
  }
}
