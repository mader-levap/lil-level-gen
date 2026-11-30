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
}
