using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// The thinnest of the panels offered so far; of equally thin ones, the one at the lowest X, then Y, then Z, so the
/// answer doesn't depend on the order they are offered in.
/// </summary>
internal struct ThinnestPanel
{
  /// <summary>Address of its cell.</summary>
  private LilPoint _position;

  /// <summary>The face; default when none was offered.</summary>
  public PanelFace Face { get; private set; }

  /// <summary>Half its thickness, meters; 0 when none was offered.</summary>
  public float Half { get; private set; }

  /// <summary>Offer a panel.</summary>
  /// <param name="position">Address of its cell.</param>
  /// <param name="face">The face.</param>
  /// <param name="half">Half its thickness, meters; above 0.</param>
  public void Offer(LilPoint position, PanelFace face, float half)
  {
    if (Half == 0 || half < Half || half == Half && IsBefore(position, _position)) (_position, Face, Half) = (position, face, half);
  }

  /// <summary>Whether a position comes before another by X, then Y, then Z.</summary>
  private static bool IsBefore(LilPoint left, LilPoint right)
  {
    if (left.X != right.X) return left.X < right.X;
    return left.Y != right.Y ? left.Y < right.Y : left.Z < right.Z;
  }
}
