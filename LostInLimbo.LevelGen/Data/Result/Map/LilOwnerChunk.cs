using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Structure layer of one chunk: which leaf area owns each cell (0 = none). A plain <see langword="int"/>
/// per cell for now; a compact encoding can come later without changing the public API.
/// </summary>
internal sealed class LilOwnerChunk
{
  /// <summary>Create an empty chunk (every cell unowned).</summary>
  /// <param name="origin">Minimum cell of the chunk (chunk key × chunk size).</param>
  public LilOwnerChunk(LilPoint origin)
  {
    Origin = origin;
  }

  /// <summary>Minimum cell of the chunk.</summary>
  public LilPoint Origin { get; }

  /// <summary>Owning leaf area id per cell, indexed by <see cref="ChunkAddressing.LocalIndex(LilPoint)"/>; 0 = none.</summary>
  public int[] Owner { get; } = new int[ChunkAddressing.CellsPerChunk];

  /// <summary>Whether every cell is unowned (the state of a fresh chunk).</summary>
  /// <returns><see langword="true"/> when every owner is 0.</returns>
  public bool IsDefault()
  {
    foreach (var owner in Owner) if (owner != 0) return false;
    return true;
  }

  /// <summary>Copy this chunk's contents into another chunk at the same origin.</summary>
  /// <param name="target">Chunk to overwrite.</param>
  public void CopyTo(LilOwnerChunk target)
  {
    System.Array.Copy(Owner, target.Owner, Owner.Length);
  }
}
