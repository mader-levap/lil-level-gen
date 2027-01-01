namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Where a model's material slot takes its material from.</summary>
public enum EnThmMaterialSource : byte
{
  /// <summary>The material the slot names.</summary>
  Fixed = 0,
  /// <summary>One of the materials of the realized piece, by index.</summary>
  Piece = 1,
  /// <summary>
  /// The finish of the wall the entity touches, the one behind it first. The material the slot names where there is none, as in the middle of a room.
  /// </summary>
  Wall = 2,
}
