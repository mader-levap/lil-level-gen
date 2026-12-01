namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>Realization state of a passage. Stored in map data as one byte.</summary>
public enum EnPassageState : byte
{
  /// <summary>Declared; may already list some elements. The default.</summary>
  Planned = 0,
  /// <summary>Its elements match its kind.</summary>
  Realized = 1,
}
