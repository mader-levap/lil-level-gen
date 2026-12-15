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
  /// <summary>
  /// Exact sharing, with <see cref="Surface"/> or <see cref="Body"/> (never alone): two entities on the grid whose
  /// types both have it may claim the same slots, and are then tested against each other box against box, so several
  /// small pictures fit on one wall face. A body counts as reaching a movement-blocking face it comes within
  /// <see cref="MapTolerances.WallContactDistance"/> of, so nothing hides behind a wardrobe. Every other pair conflicts
  /// on a shared slot as without the flag. Ignored by reservations and carried entities.
  /// </summary>
  Exact = 4,
}
