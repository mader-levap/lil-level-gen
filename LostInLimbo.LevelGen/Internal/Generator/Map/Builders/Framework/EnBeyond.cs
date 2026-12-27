namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>What lies behind an outer face of an area.</summary>
internal enum EnBeyond : byte
{
  /// <summary>Nothing: a cell no area owns.</summary>
  Void = 0,

  /// <summary>Another area that is or will be built.</summary>
  Area = 1,

  /// <summary>An area left empty on purpose (<see cref="Data.Result.Map.En.EnAreaRole.Reserved"/>), such as a sealed flat.</summary>
  Reserved = 2,

  /// <summary>A solid cell, or the end of the coordinate range.</summary>
  Solid = 3,
}
