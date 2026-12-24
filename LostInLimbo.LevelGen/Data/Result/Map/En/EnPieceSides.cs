using System;

namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Sides of a <see cref="LilPiece"/>'s box, along the piece's local axes (as a filler's <see cref="LilPieceMaterials"/>): turn them by
/// <see cref="LilPiece.Rotation"/> to get world directions. Stored in map data as one byte.
/// </summary>
[Flags]
public enum EnPieceSides : byte
{
  /// <summary>No side.</summary>
  None = 0,
  /// <summary>The side at the minimum of local X.</summary>
  MinX = 1,
  /// <summary>The side at the maximum of local X.</summary>
  MaxX = 2,
  /// <summary>The side at the minimum of local Y.</summary>
  MinY = 4,
  /// <summary>The side at the maximum of local Y.</summary>
  MaxY = 8,
  /// <summary>The side at the minimum of local Z.</summary>
  MinZ = 16,
  /// <summary>The side at the maximum of local Z.</summary>
  MaxZ = 32,
  /// <summary>Every side.</summary>
  All = MinX | MaxX | MinY | MaxY | MinZ | MaxZ,
}
