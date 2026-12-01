using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Chunk size, addressing and order of the chunked map grids (16×16×4 cells per chunk).
/// </summary>
/// <remarks>
/// Per axis: chunk coordinate = <c>c &gt;&gt; shift</c>, local = <c>c &amp; mask</c>, origin =
/// <c>chunk &lt;&lt; shift</c>. <c>&gt;&gt;</c> on <see langword="int"/> is arithmetic, so it floors for
/// negatives (−1 lands in chunk −1 at local 15 on X/Y); division would round towards zero and is never used.
/// Chunks compare by Z, then Y, then X (signed), the same order as cells inside a chunk.
/// </remarks>
internal static class ChunkAddressing
{
  /// <summary>Chunk size along X, in cells.</summary>
  public const int ChunkSizeX = 16;
  /// <summary>Chunk size along Y, in cells.</summary>
  public const int ChunkSizeY = 16;
  /// <summary>Chunk size along Z, in cells.</summary>
  public const int ChunkSizeZ = 4;

  /// <summary>log2 of <see cref="ChunkSizeX"/>.</summary>
  public const int ChunkShiftX = 4;
  /// <summary>log2 of <see cref="ChunkSizeY"/>.</summary>
  public const int ChunkShiftY = 4;
  /// <summary>log2 of <see cref="ChunkSizeZ"/>.</summary>
  public const int ChunkShiftZ = 2;

  /// <summary>Local coordinate mask along X.</summary>
  public const int ChunkMaskX = ChunkSizeX - 1;
  /// <summary>Local coordinate mask along Y.</summary>
  public const int ChunkMaskY = ChunkSizeY - 1;
  /// <summary>Local coordinate mask along Z.</summary>
  public const int ChunkMaskZ = ChunkSizeZ - 1;

  /// <summary>Cells per chunk: 16 × 16 × 4 = 1024.</summary>
  public const int CellsPerChunk = ChunkSizeX * ChunkSizeY * ChunkSizeZ;

  /// <summary>Faces owned by each cell: its −X, −Y and −Z face.</summary>
  public const int FacesPerCell = 3;

  /// <summary>Faces per geometry chunk: the −X, −Y and −Z face of each cell.</summary>
  public const int FacesPerChunk = CellsPerChunk * FacesPerCell;

  /// <summary>
  /// Largest chunk key on X and Y; the smallest is its negation. Keys cover the coordinate limits; the top
  /// key's chunk starts at <c>MaxCoordinate</c> and may hold only faces on that plane.
  /// </summary>
  public const int MaxKeyXY = CoordinateLimits.MaxCoordinate >> ChunkShiftX;

  /// <summary>Largest chunk key on Z; the smallest is its negation (see <see cref="MaxKeyXY"/>).</summary>
  public const int MaxKeyZ = CoordinateLimits.MaxCoordinate >> ChunkShiftZ;

  /// <summary>Comparer of chunk keys in (Z, Y, X) order.</summary>
  public static IComparer<LilPoint> KeyComparer { get; } = Comparer<LilPoint>.Create(CompareKeys);

  /// <summary>Get the key (chunk coordinate) of the chunk holding a cell.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>The chunk key.</returns>
  public static LilPoint ChunkKeyOf(LilPoint cell)
  {
    return new LilPoint(cell.X >> ChunkShiftX, cell.Y >> ChunkShiftY, cell.Z >> ChunkShiftZ);
  }

  /// <summary>Get the origin (minimum cell) of a chunk.</summary>
  /// <param name="key">Chunk key.</param>
  /// <returns>Chunk key × chunk size, per axis.</returns>
  public static LilPoint OriginOf(LilPoint key)
  {
    return new LilPoint(key.X << ChunkShiftX, key.Y << ChunkShiftY, key.Z << ChunkShiftZ);
  }

  /// <summary>Whether a chunk key lies within the key range of the coordinate limits (see <see cref="MaxKeyXY"/>).</summary>
  /// <param name="key">Chunk key; any value.</param>
  /// <returns><see langword="true"/> when every component is within ±its maximum key.</returns>
  public static bool IsKeyInLimits(LilPoint key)
  {
    return key.X >= -MaxKeyXY && key.X <= MaxKeyXY
      && key.Y >= -MaxKeyXY && key.Y <= MaxKeyXY
      && key.Z >= -MaxKeyZ && key.Z <= MaxKeyZ;
  }

  /// <summary>Get the cell at a local index of a chunk; the inverse of <see cref="LocalIndex(LilPoint)"/>.</summary>
  /// <param name="origin">Origin (minimum cell) of the chunk.</param>
  /// <param name="index">Local index in [0, <see cref="CellsPerChunk"/>) (X fastest, then Y, then Z).</param>
  /// <returns>Cell coordinates.</returns>
  public static LilPoint CellAt(LilPoint origin, int index)
  {
    return new LilPoint(
      origin.X + (index & ChunkMaskX),
      origin.Y + ((index >> ChunkShiftX) & ChunkMaskY),
      origin.Z + (index >> (ChunkShiftX + ChunkShiftY)));
  }

  /// <summary>Get the index of a cell inside its chunk: <c>x + y·16 + z·256</c> in local coordinates.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>Index in [0, <see cref="CellsPerChunk"/>).</returns>
  public static int LocalIndex(LilPoint cell)
  {
    return LocalIndex(cell.X & ChunkMaskX, cell.Y & ChunkMaskY, cell.Z & ChunkMaskZ);
  }

  /// <summary>Get the index of local coordinates inside a chunk.</summary>
  /// <param name="x">Local X in [0, 16).</param>
  /// <param name="y">Local Y in [0, 16).</param>
  /// <param name="z">Local Z in [0, 4).</param>
  /// <returns>Index in [0, <see cref="CellsPerChunk"/>).</returns>
  public static int LocalIndex(int x, int y, int z)
  {
    return x + (y << ChunkShiftX) + (z << (ChunkShiftX + ChunkShiftY));
  }

  /// <summary>
  /// Split a box into its parts per chunk, in (Z, Y, X) chunk order. Each part is the box clipped
  /// to one chunk. The box is assumed valid.
  /// </summary>
  /// <param name="box">Box of cells.</param>
  /// <returns>Chunk key and the part of <paramref name="box"/> inside that chunk.</returns>
  public static IEnumerable<(LilPoint Key, LilBox Part)> ChunkParts(LilBox box)
  {
    var min = box.Min;
    var max = box.Max; // exclusive
    var keyMin = ChunkKeyOf(min);
    var keyMax = ChunkKeyOf(new LilPoint(max.X - 1, max.Y - 1, max.Z - 1));
    for (var kz = keyMin.Z; kz <= keyMax.Z; kz++)
      for (var ky = keyMin.Y; ky <= keyMax.Y; ky++)
        for (var kx = keyMin.X; kx <= keyMax.X; kx++)
        {
          var key = new LilPoint(kx, ky, kz);
          var origin = OriginOf(key);
          var partMin = new LilPoint(
            System.Math.Max(min.X, origin.X), System.Math.Max(min.Y, origin.Y), System.Math.Max(min.Z, origin.Z));
          var partMax = new LilPoint(
            System.Math.Min(max.X, origin.X + ChunkSizeX),
            System.Math.Min(max.Y, origin.Y + ChunkSizeY),
            System.Math.Min(max.Z, origin.Z + ChunkSizeZ));
          yield return (key, new LilBox(partMin,
            new LilPoint(partMax.X - partMin.X, partMax.Y - partMin.Y, partMax.Z - partMin.Z)));
        }
  }

  /// <summary>Compare chunk keys by Z, then Y, then X.</summary>
  private static int CompareKeys(LilPoint a, LilPoint b)
  {
    var result = a.Z.CompareTo(b.Z);
    if (result != 0) return result;
    result = a.Y.CompareTo(b.Y);
    return result != 0 ? result : a.X.CompareTo(b.X);
  }
}
