using System;

namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Edges of an opening's outline, in the U and V axes of its rect (V is up in walls).</summary>
[Flags]
public enum EnOpeningEdges : byte
{
  /// <summary>No edge.</summary>
  None = 0,
  /// <summary>The edge at minimum U.</summary>
  MinU = 1,
  /// <summary>The edge at maximum U.</summary>
  MaxU = 2,
  /// <summary>The edge at minimum V: the bottom of an opening in a wall.</summary>
  MinV = 4,
  /// <summary>The edge at maximum V: the top of an opening in a wall.</summary>
  MaxV = 8,
}
