namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>Role of a map area. Stored in map data as one byte.</summary>
public enum EnAreaRole : byte
{
  /// <summary>Ordinary area; the default.</summary>
  Normal = 0,
  /// <summary>
  /// Deliberately empty space (duct, light well, elevator shaft, sealed flat, rock that must stay); never playable, never free.
  /// </summary>
  Reserved = 1,
}
