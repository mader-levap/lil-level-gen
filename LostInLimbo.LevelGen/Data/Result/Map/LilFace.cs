using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Thin boundary between two neighboring cells: wall, slab, railing or nothing, with a finish on
/// each side and an optional opening cut into it. 12 bytes; the default is an open face.
/// Immutable; compares by value, <see cref="Dominant"/> included. Addressed by <see cref="LilFaceRef"/>: side A faces minus, side B plus.
/// </summary>
/// <param name="BoundaryType">Index into the map's boundary types; 0 = open (no boundary).</param>
/// <param name="FinishA">Finish of side A (facing minus), index into the map's finishes; 0 = none/theme default.</param>
/// <param name="FinishB">Finish of side B (facing plus), index into the map's finishes; 0 = none/theme default.</param>
/// <param name="Opening">Id of the opening cutting this face; 0 = none.</param>
public readonly record struct LilFace(ushort BoundaryType, ushort FinishA, ushort FinishB, int Opening)
{
  /// <summary>
  /// <see cref="Dominant"/> as one byte: 0 = null, otherwise the side + 1. A nullable enum would compare slowly, and faces are
  /// compared by the thousand.
  /// </summary>
  private readonly byte _dominant;

  /// <summary>Id of the opening cutting this face; 0 = none.</summary>
  // Declared here so that it follows the byte above, which then fits in the gap before it: 12 bytes instead of 16.
  public int Opening { get; init; } = Opening;

  /// <summary>
  /// The side whose theme path decides the look of the face and of an opening in it, set by a builder that knows better than
  /// the general rule; <see langword="null"/> (by the rule) on almost every face. All faces of an opening's rect have the
  /// same value. A side without a theme is ignored.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value set is not a defined side.</exception>
  public EnFaceSide? Dominant
  {
    get => _dominant == 0 ? null : (EnFaceSide)(_dominant - 1);
    init => _dominant = value switch
    {
      null => 0,
      EnFaceSide.A or EnFaceSide.B => (byte)(value.Value + 1),
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown EnFaceSide value."),
    };
  }

  /// <summary>Whether the face is the default: open, no finishes, no opening, no dominant side.</summary>
  public bool IsEmpty => this == default;

  /// <summary>Get the finish of one side.</summary>
  /// <param name="side">Side A or B.</param>
  /// <returns><see cref="FinishA"/> or <see cref="FinishB"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not a defined value.</exception>
  public ushort GetFinish(EnFaceSide side)
  {
    return side switch
    {
      EnFaceSide.A => FinishA,
      EnFaceSide.B => FinishB,
      _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown EnFaceSide value."),
    };
  }

  /// <summary>Every property by name, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text.</returns>
  public override string ToString() =>
    Invariant($"LilFace {{ BoundaryType = {BoundaryType}, FinishA = {FinishA}, FinishB = {FinishB}, Opening = {Opening}, ")
    + Invariant($"Dominant = {Dominant}, IsEmpty = {IsEmpty} }}");
}
