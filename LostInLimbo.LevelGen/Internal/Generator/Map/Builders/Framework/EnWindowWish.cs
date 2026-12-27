namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>Which windows a room wants in an outer wall.</summary>
internal enum EnWindowWish : byte
{
  /// <summary>No windows.</summary>
  None = 0,

  /// <summary>One small one high in the wall, as in a bathroom.</summary>
  Small = 1,

  /// <summary>Narrow ones, one in each bay.</summary>
  Narrow = 2,

  /// <summary>Large ones that fill a bay each, or rows of joined narrow ones instead.</summary>
  Large = 3,
}
