namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Where a model's material slot takes its material from.</summary>
public enum EnThmMaterialSource : byte
{
  /// <summary>The material the slot names.</summary>
  Fixed = 0,
  /// <summary>One of the materials of the realized piece, by index.</summary>
  Piece = 1,
}
