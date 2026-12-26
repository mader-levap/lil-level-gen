using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Rectangle of faces on one plane, used by openings, passages and portals. Plane <c>p</c> is the
/// boundary between cells <c>p - 1</c> and <c>p</c> along <see cref="Axis"/>, so its faces are the
/// <c>(cell, Axis)</c> faces of the cells with coordinate <c>p</c>. The in-plane axes U and V follow
/// <see cref="FaceAddressing.GetU"/> and <see cref="FaceAddressing.GetV"/> (on walls V is up).
/// Covers U in <c>[MinU, MaxU)</c> and V in <c>[MinV, MaxV)</c>. Immutable; compares by value;
/// plain data: any values are accepted; <see cref="IsValid"/> and <see cref="IsWithinLimits"/> check them.
/// </summary>
/// <remarks>The geometry members assume a valid rect within the coordinate limits and a defined axis.</remarks>
/// <param name="Axis">Plane normal.</param>
/// <param name="Plane">Plane coordinate along <see cref="Axis"/>.</param>
/// <param name="MinU">Minimum U cell coordinate (inclusive).</param>
/// <param name="MinV">Minimum V cell coordinate (inclusive).</param>
/// <param name="SizeU">Size along U in faces; &gt; 0 for a valid rect.</param>
/// <param name="SizeV">Size along V in faces; &gt; 0 for a valid rect.</param>
public readonly record struct LilFaceRect(EnDimension Axis, int Plane, int MinU, int MinV, int SizeU, int SizeV)
{
  /// <summary>Maximum U (exclusive): <c>MinU + SizeU</c>.</summary>
  public int MaxU => MinU + SizeU;

  /// <summary>Maximum V (exclusive): <c>MinV + SizeV</c>.</summary>
  public int MaxV => MinV + SizeV;

  /// <summary>Number of faces, computed in <see langword="long"/>.</summary>
  public long Count => (long)SizeU * SizeV;

  /// <summary>Whether both sizes are positive.</summary>
  public bool IsValid => SizeU > 0 && SizeV > 0;

  /// <summary>
  /// Whether the rect is valid, has a defined axis, its plane lies in [−MaxCoordinate, MaxCoordinate]
  /// and its U and V ranges lie in the cell range. Safe on arbitrary values (no overflow).
  /// </summary>
  public bool IsWithinLimits =>
    IsValid
    && Axis <= EnDimension.Z
    && CoordinateLimits.IsPlaneInLimits(Plane)
    && IsRangeWithinLimits(MinU, SizeU)
    && IsRangeWithinLimits(MinV, SizeV);

  /// <summary>Create the 1×1 rect of one face.</summary>
  /// <param name="face">The face.</param>
  /// <returns>A rect on the face's plane covering only that face.</returns>
  /// <exception cref="System.ArgumentOutOfRangeException">The face's axis is not a defined value.</exception>
  public static LilFaceRect FromFace(LilFaceRef face)
  {
    var (plane, u, v) = FaceAddressing.FromPoint(face.Axis, face.Cell);
    return new LilFaceRect(face.Axis, plane, u, v, 1, 1);
  }

  /// <summary>Get the face at in-plane coordinates (not checked against the rect).</summary>
  /// <param name="u">U cell coordinate.</param>
  /// <param name="v">V cell coordinate.</param>
  /// <returns>The face <c>(cell, Axis)</c> on this rect's plane.</returns>
  public LilFaceRef GetFace(int u, int v)
  {
    return new LilFaceRef(FaceAddressing.ToPoint(Axis, Plane, u, v), Axis);
  }

  /// <summary>Whether the face lies in this rect (same axis and plane, U and V inside).</summary>
  /// <param name="face">Face to test.</param>
  /// <returns><see langword="true"/> when the face is one of the rect's faces.</returns>
  public bool Contains(LilFaceRef face)
  {
    if (face.Axis != Axis) return false;
    var (plane, u, v) = FaceAddressing.FromPoint(Axis, face.Cell);
    return plane == Plane && u >= MinU && u < MaxU && v >= MinV && v < MaxV;
  }

  /// <summary>Whether another rect lies entirely inside this one (same axis and plane).</summary>
  /// <param name="other">Rect to test.</param>
  /// <returns><see langword="true"/> when every face of <paramref name="other"/> is in this rect.</returns>
  public bool Contains(LilFaceRect other)
  {
    return other.Axis == Axis && other.Plane == Plane
      && other.MinU >= MinU && other.MaxU <= MaxU
      && other.MinV >= MinV && other.MaxV <= MaxV;
  }

  /// <summary>Whether the rects share at least one face; rects on different planes never do.</summary>
  /// <param name="other">Rect to test.</param>
  /// <returns><see langword="true"/> when the rects overlap.</returns>
  public bool Intersects(LilFaceRect other)
  {
    return other.Axis == Axis && other.Plane == Plane
      && MinU < other.MaxU && other.MinU < MaxU
      && MinV < other.MaxV && other.MinV < MaxV;
  }

  /// <summary>Get the one-cell-thick box of cells on one side of the rect.</summary>
  /// <param name="side">Side A (cells at <c>Plane - 1</c>) or B (cells at <c>Plane</c>).</param>
  /// <returns>The box of cells touching the rect from that side.</returns>
  /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="side"/> is not a defined value.</exception>
  public LilBox GetCells(EnFaceSide side)
  {
    var plane = side switch
    {
      EnFaceSide.A => Plane - 1,
      EnFaceSide.B => Plane,
      _ => throw new System.ArgumentOutOfRangeException(nameof(side), side, "Unknown EnFaceSide value."),
    };
    return new LilBox(FaceAddressing.ToPoint(Axis, plane, MinU, MinV), FaceAddressing.ToPoint(Axis, 1, SizeU, SizeV));
  }

  /// <summary>Limit check of one in-plane range, in <see langword="long"/> so huge sizes cannot overflow.</summary>
  private static bool IsRangeWithinLimits(int min, int size)
  {
    return min >= CoordinateLimits.MinCell && (long)min + size <= CoordinateLimits.MaxCoordinate;
  }

  /// <summary>Every property by name, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text.</returns>
  public override string ToString() =>
    Invariant($"LilFaceRect {{ Axis = {Axis}, Plane = {Plane}, MinU = {MinU}, MinV = {MinV}, SizeU = {SizeU}, SizeV = {SizeV}, MaxU = {MaxU}, ")
    + Invariant($"MaxV = {MaxV}, Count = {Count}, IsValid = {IsValid}, IsWithinLimits = {IsWithinLimits} }}");
}
