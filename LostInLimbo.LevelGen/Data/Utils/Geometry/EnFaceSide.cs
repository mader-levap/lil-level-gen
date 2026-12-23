namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// One of the two sides of a face. Face <c>(cell, axis)</c> separates <c>cell - 1</c> and <c>cell</c>
/// along <c>axis</c>; side A faces the minus neighbor, side B faces <c>cell</c> itself.
/// </summary>
public enum EnFaceSide : byte
{
  /// <summary>Side facing minus: toward cell <c>cell - 1</c> along the face axis.</summary>
  A = 0,
  /// <summary>Side facing plus: toward the owning cell <c>cell</c>.</summary>
  B = 1,
}
