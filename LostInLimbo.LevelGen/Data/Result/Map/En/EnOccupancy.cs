using System;

namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Which slots an entity claims, so entities that should not overlap are refused while a lamp may stand
/// on a carpet. A cell has seven slots: its volume, and the surface of each of its six faces on the cell's
/// side. Slots are relative to the entity's mount, never to fixed faces. Stored in map data as one byte.
/// </summary>
[Flags]
public enum EnOccupancy : byte
{
  /// <summary>Claims nothing (markers; table entry 0).</summary>
  None = 0,
  /// <summary>
  /// Claims the surface of the mounted face in every footprint cell that has that face: a carpet on the
  /// floor claims floor surfaces, the same carpet on the ceiling claims ceiling surfaces. Needs a mount.
  /// </summary>
  Surface = 1,
  /// <summary>
  /// Claims the volume of every footprint cell, plus the surface of every face its box touches except the
  /// face it is mounted on. For anything with real depth: furniture, lamps, a player spawn.
  /// </summary>
  Body = 2,
}
