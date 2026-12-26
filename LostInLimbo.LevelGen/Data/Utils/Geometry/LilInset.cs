using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Margins in meters measured inward from the four edges of a <see cref="LilFaceRect"/>; they
/// describe the clear area inside the rect in any orientation (e.g. door jambs are
/// <see cref="MinU"/>/<see cref="MaxU"/>, a window sill and lintel <see cref="MinV"/>/<see cref="MaxV"/>).
/// Immutable; compares by value; plain data: <see cref="IsValidFor"/> checks it. The default is no inset.
/// </summary>
/// <param name="MinU">Margin from the min-U edge, meters, ≥ 0.</param>
/// <param name="MinV">Margin from the min-V edge, meters, ≥ 0.</param>
/// <param name="MaxU">Margin from the max-U edge, meters, ≥ 0.</param>
/// <param name="MaxV">Margin from the max-V edge, meters, ≥ 0.</param>
public readonly record struct LilInset(float MinU, float MinV, float MaxU, float MaxV)
{
  /// <summary>
  /// Whether the inset is valid for a rect: every margin finite and ≥ 0, and a clear area remains
  /// (<c>MinU + MaxU &lt; SizeU</c> and <c>MinV + MaxV &lt; SizeV</c>, cells being 1 m).
  /// </summary>
  /// <param name="rect">The rect the inset applies to.</param>
  /// <returns><see langword="true"/> when the inset is usable on <paramref name="rect"/>.</returns>
  public bool IsValidFor(LilFaceRect rect)
  {
    return IsMargin(MinU) && IsMargin(MinV) && IsMargin(MaxU) && IsMargin(MaxV)
      && MinU + MaxU < rect.SizeU
      && MinV + MaxV < rect.SizeV;
  }

  /// <summary>Finite and non-negative; false for NaN and infinities.</summary>
  private static bool IsMargin(float value)
  {
    return value >= 0f && value < float.PositiveInfinity;
  }

  /// <summary>Every property by name, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text.</returns>
  public override string ToString() =>
    Invariant($"LilInset {{ MinU = {MinU}, MinV = {MinV}, MaxU = {MaxU}, MaxV = {MaxV} }}");
}
