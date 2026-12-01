using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Geometry layer of one chunk: its cells and the faces they own (each cell owns its −X, −Y, −Z faces).
/// Arrays stay below the Large Object Heap threshold (cells 8 KB, faces 36 KB).
/// </summary>
internal sealed class LilGeometryChunk
{
  /// <summary>Create an empty chunk.</summary>
  /// <param name="origin">Minimum cell of the chunk (chunk key × chunk size).</param>
  public LilGeometryChunk(LilPoint origin)
  {
    Origin = origin;
  }

  /// <summary>Minimum cell of the chunk.</summary>
  public LilPoint Origin { get; }

  /// <summary>Cells, indexed by <see cref="ChunkAddressing.LocalIndex(LilPoint)"/>.</summary>
  public LilCell[] Cells { get; } = new LilCell[ChunkAddressing.CellsPerChunk];

  /// <summary>Faces, indexed by <see cref="FaceIndex"/>: the three faces of a cell are adjacent.</summary>
  public LilFace[] Faces { get; } = new LilFace[ChunkAddressing.FacesPerChunk];

  /// <summary>Index into <see cref="Faces"/>: <c>cellIndex * 3 + axis</c>; <see cref="FaceRefAt"/> is the inverse.</summary>
  /// <param name="cellIndex">Local cell index.</param>
  /// <param name="axis">Face axis (a defined value).</param>
  /// <returns>The face index.</returns>
  public static int FaceIndex(int cellIndex, EnDimension axis) => cellIndex * ChunkAddressing.FacesPerCell + (int)axis;

  /// <summary>The face stored at an index into <see cref="Faces"/>: the inverse of <see cref="FaceIndex"/>.</summary>
  /// <param name="faceIndex">Index in [0, <see cref="ChunkAddressing.FacesPerChunk"/>).</param>
  /// <returns>The face: its owning cell (world cell coordinates) and axis.</returns>
  public LilFaceRef FaceRefAt(int faceIndex) =>
    new(ChunkAddressing.CellAt(Origin, faceIndex / ChunkAddressing.FacesPerCell), (EnDimension)(faceIndex % ChunkAddressing.FacesPerCell));

  /// <summary>Whether every cell and face holds its default value (the state of a fresh chunk).</summary>
  /// <returns><see langword="true"/> when the chunk holds only defaults.</returns>
  public bool IsDefault()
  {
    foreach (var cell in Cells) if (cell != default) return false;
    foreach (var face in Faces) if (face != default) return false;
    return true;
  }

  /// <summary>Copy this chunk's contents into another chunk at the same origin.</summary>
  /// <param name="target">Chunk to overwrite.</param>
  public void CopyTo(LilGeometryChunk target)
  {
    System.Array.Copy(Cells, target.Cells, Cells.Length);
    System.Array.Copy(Faces, target.Faces, Faces.Length);
  }
}
