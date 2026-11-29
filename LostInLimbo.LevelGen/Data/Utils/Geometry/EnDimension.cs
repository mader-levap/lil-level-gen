namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Represents a dimension.
/// </summary>
public enum EnDimension : byte
{
  /// <summary>Right (plus) - left (minus).</summary>
  X,
  /// <summary>Far (plus) - near (minus).</summary>
  Y,
  /// <summary>Up (plus) - down (minus).</summary>
  Z,
}