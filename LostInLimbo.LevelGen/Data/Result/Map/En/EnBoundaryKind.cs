namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Family of a structural boundary (mesh family for realization, color in the editor). Rules read
/// <see cref="EnBoundaryFlags"/>, never kinds. Stored in map data as one byte.
/// </summary>
public enum EnBoundaryKind : byte
{
  /// <summary>No boundary (table entry 0).</summary>
  None = 0,
  /// <summary>Vertical boundary (X/Y faces): wall, curtain, glass wall.</summary>
  Wall = 1,
  /// <summary>Horizontal boundary (Z faces): floor or ceiling slab, grating.</summary>
  Slab = 2,
  /// <summary>Vertical see-through barrier (X/Y faces): railing, fence.</summary>
  Railing = 3,
}
