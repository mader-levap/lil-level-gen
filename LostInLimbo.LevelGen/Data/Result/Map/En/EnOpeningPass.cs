namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>From which side of its faces an opening can be passed (one-way doors and grates). Stored in map data as one byte.</summary>
public enum EnOpeningPass : byte
{
  /// <summary>Passable from both sides; the default.</summary>
  Both = 0,
  /// <summary>Passable only from face side A (the minus side).</summary>
  FromSideA = 1,
  /// <summary>Passable only from face side B (the plus side).</summary>
  FromSideB = 2,
}
