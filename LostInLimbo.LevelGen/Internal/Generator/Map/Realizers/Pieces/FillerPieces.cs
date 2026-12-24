using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Pieces that close the notches where panels meet (<see cref="NotchFillers"/>): unit boxes scaled to their size, not rotated,
/// with a material per axis. The asset comes from the dominant path among the owned cells around the edge or vertex.
/// Deterministic.
/// </summary>
internal sealed class FillerPieces
{
  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Vertices that may have fillers.</summary>
  private readonly FillerCandidates _candidates = new();

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public FillerPieces(PieceContext context) => _context = context;

  /// <summary>
  /// Add the fillers of every grid vertex and edge of a space that depend on a dirty chunk. Candidates are the corners of the
  /// faces with a boundary in the dirty chunks and their neighbors (a filler needs faces, and every face around a vertex
  /// has it as a corner), visited in (Z, Y, X) order.
  /// </summary>
  /// <param name="space">The space.</param>
  /// <param name="dirty">Its dirty chunks.</param>
  public void Add(LilSpace space, DirtySet dirty)
  {
    // Adding pieces leaves the geometry untouched, so one reader serves the whole pass.
    var faces = space.CreateAccessor();
    var looks = _context.FacesOf(space.Id);
    SideFinish finishOf = looks.FinishOf;
    _candidates.Collect(space, dirty);
    var chunks = _candidates.Chunks;
    // Chunks are in (Z, Y, X) key order; a global (Z, Y, X) walk takes, per chunk layer and local z, each chunk row
    // and local y in turn, then the chunks of that row side by side.
    for (var layer = 0; layer < chunks.Count;)
    {
      var layerEnd = layer;
      while (layerEnd < chunks.Count && chunks[layerEnd].Key.Z == chunks[layer].Key.Z) layerEnd++;
      for (var localZ = 0; localZ < ChunkAddressing.ChunkSizeZ; localZ++)
      {
        for (var row = layer; row < layerEnd;)
        {
          var rowEnd = row;
          while (rowEnd < layerEnd && chunks[rowEnd].Key.Y == chunks[row].Key.Y) rowEnd++;
          for (var localY = 0; localY < ChunkAddressing.ChunkSizeY; localY++)
          {
            for (var at = row; at < rowEnd; at++)
            {
              var chunk = chunks[at];
              var bits = chunk.RowBits(localY, localZ);
              if (bits == 0) continue;
              var origin = ChunkAddressing.OriginOf(chunk.Key);
              for (var localX = 0; localX < ChunkAddressing.ChunkSizeX; localX++)
              {
                if ((bits & (1UL << localX)) == 0) continue;
                var vertex = new LilPoint(origin.X + localX, origin.Y + localY, origin.Z + localZ);
                AddVertex(ref faces, looks, finishOf, space.Id, vertex, chunk.Dirty);
              }
            }
          }
          row = rowEnd;
        }
      }
      layer = layerEnd;
    }
  }

  /// <summary>
  /// Fillers of a vertex and of its edges along +X, +Y and +Z whose cells (<see cref="NotchFiller.Cells"/>) reach a dirty chunk:
  /// exactly those whose pieces were removed as stale, and new ones. Each of those boxes holds the vertex's own cell, so when
  /// its chunk is dirty (<paramref name="ownChunkDirty"/>) all of them do.
  /// </summary>
  private void AddVertex(ref SpaceAccessor faces, FaceLooks looks, SideFinish finishOf, int spaceId, LilPoint vertex, bool ownChunkDirty)
  {
    var (map, dirty) = (_context.Map, _context.Dirty);
    if (ownChunkDirty || dirty.Touches(spaceId, NotchFillers.VertexSearchCells(vertex)))
      AddFillers(NotchFillers.ForVertex(map, ref faces, vertex, finishOf), looks, NotchFillers.VertexCells(vertex), spaceId, ownChunkDirty);
    // The largest possible box is known up front, so edges away from dirty chunks are skipped before any face is read.
    foreach (var axis in NotchFillers.Axes)
    {
      if (ownChunkDirty || dirty.Touches(spaceId, NotchFillers.EdgeSearchCells(vertex, axis)))
        AddFillers(NotchFillers.ForEdge(map, ref faces, vertex, axis, finishOf), looks, AroundEdge(vertex, axis), spaceId, ownChunkDirty);
    }
  }

  /// <summary>One piece per filler whose cells reach a dirty chunk (all of them when <paramref name="allDirty"/>).</summary>
  private void AddFillers(IReadOnlyList<NotchFiller> fillers, FaceLooks looks, LilBox around, int spaceId, bool allDirty)
  {
    if (fillers.Count == 0) return;
    var area = DominantArea(looks, around);
    var asset = area?.Look.Filler ?? _context.Assets.Missing;
    for (var index = 0; index < fillers.Count; index++)
    {
      var filler = fillers[index];
      if (!allDirty && !_context.Dirty.Touches(spaceId, filler.Cells)) continue;
      var look = _context.LookOf(asset, area?.Leaf, PieceContext.SourceOf(spaceId, filler.Min, 0));
      _context.Add(new PieceData(asset.KeyId, look, filler.Min, Quaternion.Identity, filler.Max - filler.Min, filler.Finishes), spaceId,
        new LilPieceSource(EnPieceSource.Cells, filler.Cells, null, 0));
    }
  }

  /// <summary>The four cells around an edge.</summary>
  private static LilBox AroundEdge(LilPoint start, EnDimension axis) =>
    new(new LilPoint(start.X - 1, start.Y - 1, start.Z - 1).Move(axis, 1), new LilPoint(2, 2, 2).Move(axis, -1));

  /// <summary>The area with the dominant path among those owning cells, of equal ones the first in (Z, Y, X) order; null for none.</summary>
  private static AreaLook? DominantArea(FaceLooks looks, LilBox cells)
  {
    AreaLook? best = null;
    var max = cells.Max;
    for (var z = cells.Min.Z; z < max.Z; z++)
    for (var y = cells.Min.Y; y < max.Y; y++)
    for (var x = cells.Min.X; x < max.X; x++)
    {
      var area = looks.AreaAt(new LilPoint(x, y, z));
      if (area is null || ReferenceEquals(area, best)) continue;
      if (ThemeBorders.DominantSide(best?.Path, area.Path) == EnFaceSide.B) best = area;
    }
    return best;
  }
}
