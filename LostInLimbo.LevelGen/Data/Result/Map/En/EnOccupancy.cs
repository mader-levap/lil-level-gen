using System;

namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Which slots an entity claims. A cell has seven slots: its volume, and the surface of each of its six faces on the
/// cell's side. Slots are relative to the entity's mount, never to fixed faces. Reservations conflict with other
/// entities by slot, or by their box (<see cref="Exact"/>); other entities are tested against each other by their drawn boxes, and the slots only find the
/// candidates. Stored in map data as one byte.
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
  /// Claims the volume of every footprint cell, plus the surface of every outer face of the footprint its box comes
  /// within <see cref="MapTolerances.WallContactDistance"/> of, except the face it is mounted on. It covers every
  /// opening beside it that it is drawn this close to. For anything with real depth: furniture, lamps, a player spawn.
  /// </summary>
  Body = 2,
  /// <summary>
  /// Keeps only its box clear, not the whole cells its box covers: a body may stand in the rest of them. Only for a reservation
  /// (<see cref="EnEntityKind.Reserve"/>), and only together with <see cref="Body"/> and without <see cref="Surface"/>.
  /// </summary>
  Exact = 4,
}
