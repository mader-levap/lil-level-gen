using System;

namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// How a boundary type behaves. Rules read these flags, never <see cref="EnBoundaryKind"/>, so a new
/// kind needs no rule change. Stored in map data as one byte.
/// </summary>
[Flags]
public enum EnBoundaryFlags : byte
{
  /// <summary>Blocks nothing (e.g. a bead curtain, or table entry 0).</summary>
  None = 0,
  /// <summary>Players and monsters can't cross the face unless an opening passing movement cuts it; on a horizontal face it is a floor.</summary>
  BlocksMovement = 1,
  /// <summary>Opaque: decides visible surfaces, line of sight, light and occlusion.</summary>
  BlocksSight = 2,
  /// <summary>Entities, ladders and ropes can hang on it.</summary>
  Mountable = 4,
}
