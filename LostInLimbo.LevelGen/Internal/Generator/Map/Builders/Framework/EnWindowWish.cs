namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>Which windows a room wants in an outer wall.</summary>
internal enum EnWindowWish : byte
{
  /// <summary>No windows.</summary>
  None = 0,

  /// <summary>Small ones high in the wall, as in a bathroom.</summary>
  Small = 1,

  /// <summary>Narrow ones, alone or joined.</summary>
  Narrow = 2,

  /// <summary>Large ones that fill a bay.</summary>
  Large = 3,
}
