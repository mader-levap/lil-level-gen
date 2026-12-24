using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>Dirty chunks of one space.</summary>
/// <param name="Ordered">Their keys, in key order.</param>
/// <param name="Lookup">The same keys, for lookups only.</param>
internal readonly record struct DirtySet(IReadOnlyList<LilPoint> Ordered, HashSet<LilPoint> Lookup);

/// <summary>
/// The chunks of every live space that changed after a map was last realized, and what touches them. Deterministic; a
/// snapshot, so it doesn't see later changes.
/// </summary>
internal sealed class DirtyChunks
{
  /// <summary>Dirty chunks by space id; spaces without any are missing.</summary>
  private readonly Dictionary<int, DirtySet> _spaces = new();

  /// <summary>Find the dirty chunks of a map.</summary>
  /// <param name="map">The map.</param>
  public DirtyChunks(LilMap map)
  {
    foreach (var space in map.Spaces)
    {
      if (space.Removed) continue;
      var chunks = space.ChunksChangedSince(map.RealizedRevision);
      if (chunks.Count > 0) _spaces.Add(space.Id, new DirtySet(chunks, new HashSet<LilPoint>(chunks)));
    }
  }

  /// <summary>Whether nothing changed.</summary>
  public bool IsEmpty => _spaces.Count == 0;

  /// <summary>The dirty chunks of a space.</summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="chunks">Its dirty chunks.</param>
  /// <returns>False when it has none or isn't live.</returns>
  public bool TryGet(int spaceId, out DirtySet chunks) => _spaces.TryGetValue(spaceId, out chunks);

  /// <summary>Whether a space has dirty chunks.</summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <returns>True when it has.</returns>
  public bool HasAny(int spaceId) => _spaces.ContainsKey(spaceId);

  /// <summary>
  /// Whether a box of cells reaches a dirty chunk. Walks the chunk keys of the box without allocating; most boxes lie in one
  /// chunk.
  /// </summary>
  /// <param name="spaceId">Id of the box's space.</param>
  /// <param name="cells">The box; not empty.</param>
  /// <returns>True when it does.</returns>
  public bool Touches(int spaceId, LilBox cells)
  {
    if (!_spaces.TryGetValue(spaceId, out var chunks)) return false;
    var max = cells.Max; // exclusive
    var keyMin = ChunkAddressing.ChunkKeyOf(cells.Min);
    var keyMax = ChunkAddressing.ChunkKeyOf(new LilPoint(max.X - 1, max.Y - 1, max.Z - 1));
    for (var kz = keyMin.Z; kz <= keyMax.Z; kz++)
    for (var ky = keyMin.Y; ky <= keyMax.Y; ky++)
    for (var kx = keyMin.X; kx <= keyMax.X; kx++)
    {
      if (chunks.Lookup.Contains(new LilPoint(kx, ky, kz))) return true;
    }
    return false;
  }
}
