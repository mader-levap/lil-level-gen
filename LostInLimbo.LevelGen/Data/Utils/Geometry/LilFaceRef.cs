using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Addresses one face. A cell owns its −X, −Y and −Z faces: face <c>(Cell, Axis)</c> is the
/// boundary between <c>Cell - 1</c> and <c>Cell</c> along <see cref="Axis"/>, lying on plane
/// <see cref="Plane"/>. Immutable; compares by value; accepts any values.
/// </summary>
/// <param name="Cell">Owning cell (the cell on side B).</param>
/// <param name="Axis">Face normal.</param>
public readonly record struct LilFaceRef(LilPoint Cell, EnDimension Axis)
{
  /// <summary>Plane coordinate along <see cref="Axis"/>: the owning cell's coordinate on that axis.</summary>
  /// <exception cref="System.ArgumentOutOfRangeException"><see cref="Axis"/> is not a defined value.</exception>
  public int Plane => Cell.Get(Axis);

  /// <summary>
  /// Whether the face lies within the coordinate limits: plane in [−MaxCoordinate, MaxCoordinate],
  /// the other two axes in the cell range. Undefined axes fail.
  /// </summary>
  public bool IsWithinLimits
  {
    get
    {
      if (Axis > EnDimension.Z) return false;
      var (plane, u, v) = FaceAddressing.FromPoint(Axis, Cell);
      return CoordinateLimits.IsPlaneInLimits(plane)
        && CoordinateLimits.IsCellCoordinateInLimits(u)
        && CoordinateLimits.IsCellCoordinateInLimits(v);
    }
  }

  /// <summary>Get the cell on one side of the face.</summary>
  /// <param name="side">Side A (minus neighbor) or B (owning cell).</param>
  /// <returns><c>Cell - Axis</c> for A, <c>Cell</c> for B.</returns>
  /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="side"/> or <see cref="Axis"/> is not a defined value.</exception>
  public LilPoint GetCell(EnFaceSide side)
  {
    return side switch
    {
      EnFaceSide.A => Cell.Move(Axis, -1),
      EnFaceSide.B => Cell,
      _ => throw new System.ArgumentOutOfRangeException(nameof(side), side, "Unknown EnFaceSide value."),
    };
  }

  /// <summary>Every property by name, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text.</returns>
  public override string ToString() =>
    Invariant($"LilFaceRef {{ Cell = {Cell}, Axis = {Axis}, Plane = {Plane}, IsWithinLimits = {IsWithinLimits} }}");
}
