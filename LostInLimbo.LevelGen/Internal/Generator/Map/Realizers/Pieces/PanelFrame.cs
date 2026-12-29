using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>A rectangle in a plane's (U, V) coordinates, meters (U and V as in <see cref="FaceAddressing"/>).</summary>
/// <param name="MinU">Minimum along U.</param>
/// <param name="MaxU">Maximum along U.</param>
/// <param name="MinV">Minimum along V.</param>
/// <param name="MaxV">Maximum along V.</param>
internal readonly record struct PlaneSpan(float MinU, float MaxU, float MinV, float MaxV)
{
  /// <summary>Length along U.</summary>
  public float SizeU => MaxU - MinU;

  /// <summary>Length along V.</summary>
  public float SizeV => MaxV - MinV;

  /// <summary>The whole of a rect.</summary>
  public static PlaneSpan Of(LilFaceRect rect) => new(rect.MinU, rect.MaxU, rect.MinV, rect.MaxV);

  /// <summary>Whether a point lies strictly inside.</summary>
  public bool Contains(float u, float v) => u > MinU && u < MaxU && v > MinV && v < MaxV;
}

/// <summary>
/// How panel models lie on grid planes: local X along U, local Z along V, local Y along the normal. Pure and deterministic.
/// </summary>
/// <remarks>
/// <para>
/// Not mirrored, local +Y points to side B on planes across Y, but to side A on those across X and Z. A model that must show
/// its +Y side to the other side is turned by 180° about its local Z, so its local X runs against U and its pivot moves to the
/// rect's maximum-U end. Nothing is ever mirrored.
/// </para>
/// <para>The rotations are constants, so <see cref="TryRead"/> can compare them exactly.</para>
/// </remarks>
internal static class PanelFrame
{
  /// <summary>sin 45° = cos 45°.</summary>
  private const float Half = 0.70710677f;

  /// <summary>Rotations by normal, each as it is and turned.</summary>
  private static readonly Quaternion[] Rotations =
  [
    new(0, 0, Half, Half), new(0, 0, Half, -Half), // 90° and 270° about Z
    new(0, 0, 0, 1), new(0, 0, 1, 0), // none and 180° about Z
    new(-Half, 0, 0, Half), new(0, Half, Half, 0), // −90° about X, and with the turn before it
  ];

  /// <summary>
  /// Rotations of a model whose local X runs along an axis and whose local +Y points out of a plane: by that axis, the plane's
  /// normal and the side (A, B). Those with the axis as the normal don't exist.
  /// </summary>
  private static readonly Quaternion[] EdgeRotations =
  [
    default, default, new(1, 0, 0, 0), new(0, 0, 0, 1), new(-Half, 0, 0, Half), new(Half, 0, 0, Half), // X; out of Y, Z
    new(0, 0, Half, Half), new(Half, Half, 0, 0), default, default, new(-0.5f, -0.5f, 0.5f, 0.5f), new(0.5f, 0.5f, 0.5f, 0.5f), // Y; X, Z
    new(0.5f, -0.5f, 0.5f, 0.5f), new(-0.5f, -0.5f, -0.5f, 0.5f), new(Half, 0, Half, 0), new(0, -Half, 0, Half), default, default, // Z; X, Y
  ];

  /// <summary>Per rotation and set of sides along the world axes, the same sides along the local axes.</summary>
  private static readonly EnPieceSides[][] LocalSides = CreateLocalSides();

  #region Rotations

  /// <summary>Rotation of a panel model.</summary>
  /// <param name="normal">Normal of its plane.</param>
  /// <param name="isTurned">Whether it is turned round.</param>
  /// <returns>The rotation.</returns>
  public static Quaternion Rotation(EnDimension normal, bool isTurned = false) => Rotations[IndexOf(normal, isTurned)];

  /// <summary>Rotation of a model that lies along an edge of a plane: local X runs along the edge, local +Y points away from the plane.</summary>
  /// <param name="along">The axis of the edge.</param>
  /// <param name="normal">Normal of the plane; not <paramref name="along"/>.</param>
  /// <param name="side">The side of the plane it points to.</param>
  /// <returns>The rotation.</returns>
  /// <exception cref="ArgumentException">Both axes are the same.</exception>
  public static Quaternion EdgeRotation(EnDimension along, EnDimension normal, EnFaceSide side) => along != normal
    ? EdgeRotations[6 * (int)along + 2 * (int)normal + (int)side]
    : throw new ArgumentException($"An edge along {along} doesn't lie in a plane across {normal}.", nameof(normal));

  /// <summary>Whether a model must be turned to show its +Y side to a side of the plane.</summary>
  /// <param name="normal">Normal of the plane.</param>
  /// <param name="toward">The side.</param>
  /// <returns>True when it is turned.</returns>
  public static bool IsTurned(EnDimension normal, EnFaceSide toward) => toward != FrontOf(normal, false);

  /// <summary>The side of the plane a model shows its +Y side to.</summary>
  /// <param name="normal">Normal of the plane.</param>
  /// <param name="isTurned">Whether it is turned round.</param>
  /// <returns>The side.</returns>
  public static EnFaceSide FrontOf(EnDimension normal, bool isTurned) => normal == EnDimension.Y != isTurned ? EnFaceSide.B : EnFaceSide.A;

  /// <summary>Read a rotation back.</summary>
  /// <param name="rotation">A rotation.</param>
  /// <param name="normal">Normal of the plane.</param>
  /// <param name="isTurned">Whether the model is turned round.</param>
  /// <returns>False when it is none of <see cref="Rotation"/>'s.</returns>
  public static bool TryRead(Quaternion rotation, out EnDimension normal, out bool isTurned)
  {
    for (var index = 0; index < Rotations.Length; index++)
    {
      if (rotation != Rotations[index]) continue;
      (normal, isTurned) = ((EnDimension)(index / 2), index % 2 != 0);
      return true;
    }
    (normal, isTurned) = (default, false);
    return false;
  }

  /// <summary>Turn sides along the world axes into those along a model's local axes.</summary>
  /// <param name="sides">Sides along the world axes.</param>
  /// <param name="normal">Normal of the model's plane.</param>
  /// <param name="isTurned">Whether it is turned round.</param>
  /// <returns>The same sides along the local axes.</returns>
  public static EnPieceSides ToLocal(EnPieceSides sides, EnDimension normal, bool isTurned) => LocalSides[IndexOf(normal, isTurned)][(int)sides];

  #endregion

  #region Points

  /// <summary>A point from its coordinates along a normal and the in-plane U and V, meters.</summary>
  public static Vector3 ToWorld(EnDimension normal, float n, float u, float v) => normal switch
  {
    EnDimension.X => new Vector3(n, u, v),
    EnDimension.Y => new Vector3(u, n, v),
    _ => new Vector3(u, v, n),
  };

  /// <summary>The coordinates of a point along a normal and the in-plane U and V: the inverse of <see cref="ToWorld"/>.</summary>
  public static (float N, float U, float V) FromWorld(EnDimension normal, Vector3 point) => normal switch
  {
    EnDimension.X => (point.X, point.Y, point.Z),
    EnDimension.Y => (point.Y, point.X, point.Z),
    _ => (point.Z, point.X, point.Y),
  };

  /// <summary>Position of a model whose pivot is the lower corner of a rectangle at its own −X end.</summary>
  /// <param name="normal">Normal of the plane.</param>
  /// <param name="isTurned">Whether the model is turned round.</param>
  /// <param name="n">Coordinate along the normal, meters.</param>
  /// <param name="span">The rectangle.</param>
  /// <returns>The position.</returns>
  public static Vector3 Corner(EnDimension normal, bool isTurned, float n, PlaneSpan span) =>
    ToWorld(normal, n, isTurned ? span.MaxU : span.MinU, span.MinV);

  /// <summary>Turn a step along a model's local axes into one along the world axes, without rounding.</summary>
  /// <param name="normal">Normal of the model's plane.</param>
  /// <param name="isTurned">Whether the model is turned round.</param>
  /// <param name="step">The step along the local axes.</param>
  /// <returns>The same step along the world axes.</returns>
  public static Vector3 StepToWorld(EnDimension normal, bool isTurned, Vector3 step) =>
    ToWorld(normal, SignOf(FrontOf(normal, isTurned)) * step.Y, isTurned ? -step.X : step.X, step.Z);

  /// <summary>The direction from a plane to one of its sides, along the normal.</summary>
  /// <param name="side">The side.</param>
  /// <returns>−1 for A, 1 for B.</returns>
  public static int SignOf(EnFaceSide side) => side == EnFaceSide.B ? 1 : -1;

  #endregion

  #region Helpers

  /// <summary>Index in <see cref="Rotations"/>.</summary>
  private static int IndexOf(EnDimension normal, bool isTurned) => normal is EnDimension.X or EnDimension.Y or EnDimension.Z
    ? 2 * (int)normal + (isTurned ? 1 : 0)
    : throw new ArgumentOutOfRangeException(nameof(normal), normal, "Not a plane normal.");

  /// <summary>Build <see cref="LocalSides"/> from the rotations.</summary>
  private static EnPieceSides[][] CreateLocalSides()
  {
    var result = new EnPieceSides[Rotations.Length][];
    for (var index = 0; index < result.Length; index++)
    {
      var table = result[index] = new EnPieceSides[(int)EnPieceSides.All + 1];
      for (var side = 0; side < 6; side++)
      {
        var outward = (side / 2) switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };
        var world = SideToward(Vector3.Transform(side % 2 == 0 ? -outward : outward, Rotations[index]));
        for (var sides = 0; sides < table.Length; sides++)
          if ((sides & (int)world) != 0) table[sides] |= (EnPieceSides)(1 << side);
      }
    }
    return result;
  }

  /// <summary>The side facing a direction along an axis.</summary>
  private static EnPieceSides SideToward(Vector3 direction)
  {
    const float along = 0.5f; // tells an axis direction from the two others in spite of rounding
    if (direction.X < -along) return EnPieceSides.MinX;
    if (direction.X > along) return EnPieceSides.MaxX;
    if (direction.Y < -along) return EnPieceSides.MinY;
    if (direction.Y > along) return EnPieceSides.MaxY;
    return direction.Z < 0 ? EnPieceSides.MinZ : EnPieceSides.MaxZ;
  }

  #endregion
}
