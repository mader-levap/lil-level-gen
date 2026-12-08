using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// One self-contained coordinate frame with its own sparse, chunked grids (D3): geometry (cells and
/// the faces they own) and ownership (which leaf area owns each cell). Normal maps have one space;
/// non-Euclidean tricks add more, joined by portals.
/// </summary>
/// <remarks>
/// <para>
/// Reads go through the public helpers here or a <see cref="SpaceAccessor"/>; chunks are internal.
/// Reads accept any coordinates: a missing chunk or a coordinate outside the coordinate limits reads
/// as the default (empty cell, open face, owner 0). Cell <c>(x, y, z)</c> covers
/// <c>[x, x+1) × [y, y+1) × [z, z+1)</c> metres in this space's frame.
/// </para>
/// <para>
/// Writes are internal raw writes (map editor, deserializer, tests): they check coordinate limits but
/// neither keep <see cref="Bounds"/> nor check canonical cells; the map editor does both. Writing a
/// default value into a missing chunk allocates nothing. Chunks are never freed.
/// </para>
/// <para>
/// Every chunk records the <see cref="LilMap.Revision"/> of its last change by the map editor (geometry,
/// ownership, and the openings, features, portals, entities and pieces in it), so a consumer that remembers the
/// revision it last drew redraws only <see cref="ChunksChangedSince"/> it. A chunk can carry a stamp without
/// holding grid data (an entity in empty cells). Chunks are 16 × 16 × 4 cells (<see cref="ChunkKeyOf"/>).
/// </para>
/// <para>
/// Record equality and <c>with</c> compare and share the grids and stamps by reference; use the world copy for
/// a detached copy.
/// </para>
/// </remarks>
public sealed record LilSpace : IMapObject
{
  /// <inheritdoc/>
  public int Id { get; set; }

  /// <inheritdoc/>
  public bool Removed { get; set; }

  /// <summary>
  /// Tight box of every cell in use (not empty, or owned); <see langword="null"/> when none.
  /// Kept by the map editor; raw writes do not update it.
  /// </summary>
  public LilBox? Bounds { get; set; }

  /// <summary>Geometry grid: what physically exists.</summary>
  internal LilChunkGrid<LilGeometryChunk> Geometry { get; } = new(origin => new LilGeometryChunk(origin));

  /// <summary>Ownership grid: how builders divided the space.</summary>
  internal LilChunkGrid<LilOwnerChunk> Owners { get; } = new(origin => new LilOwnerChunk(origin));

  /// <summary>Chunk key → revision of the chunk's last change, in (Z, Y, X) key order.</summary>
  internal SortedDictionary<LilPoint, long> ChunkRevisions { get; } = new(ChunkAddressing.KeyComparer);

  /// <summary>
  /// Create a deep copy: same id, flags, bounds and chunk stamps, and both grids rebuilt chunk by chunk with
  /// copied arrays, so the copy shares no mutable state with this space. Chunks are added in sorted order,
  /// so the copy's chunk order equals this space's.
  /// </summary>
  /// <returns>The copy.</returns>
  internal LilSpace DeepCopy()
  {
    var copy = new LilSpace { Id = Id, Removed = Removed, Bounds = Bounds };
    foreach (var (key, chunk) in Geometry.SortedChunks()) chunk.CopyTo(copy.Geometry.GetOrCreate(key));
    foreach (var (key, chunk) in Owners.SortedChunks()) chunk.CopyTo(copy.Owners.GetOrCreate(key));
    foreach (var (key, revision) in ChunkRevisions) copy.ChunkRevisions.Add(key, revision);
    return copy;
  }

  #region Chunk revisions

  /// <summary>Key of the chunk holding a cell: the cell's coordinates divided by 16, 16 and 4, rounded down.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>The chunk key.</returns>
  public static LilPoint ChunkKeyOf(LilPoint cell) => ChunkAddressing.ChunkKeyOf(cell);

  /// <summary>The cells of a chunk.</summary>
  /// <param name="chunkKey">Chunk key.</param>
  /// <returns>Box from the chunk's origin (key × chunk size), 16 × 16 × 4 cells.</returns>
  public static LilBox ChunkBox(LilPoint chunkKey) =>
    new(ChunkAddressing.OriginOf(chunkKey), new LilPoint(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ));

  /// <summary>Revision of a chunk's last change.</summary>
  /// <param name="chunkKey">Chunk key.</param>
  /// <param name="revision">The revision; 0 when never changed.</param>
  /// <returns><see langword="true"/> when the chunk was ever changed.</returns>
  public bool TryGetChunkRevision(LilPoint chunkKey, out long revision) => ChunkRevisions.TryGetValue(chunkKey, out revision);

  /// <summary>Chunks changed after a revision, in (Z, Y, X) key order.</summary>
  /// <param name="revision">Last revision the caller has seen; −1 for every changed chunk.</param>
  /// <returns>Keys of the chunks stamped with a later revision.</returns>
  public IReadOnlyList<LilPoint> ChunksChangedSince(long revision) =>
    ChunkRevisions.Where(entry => entry.Value > revision).Select(entry => entry.Key).ToList();

  /// <summary>Stamp a chunk with a revision (raw: no checks).</summary>
  /// <param name="chunkKey">Chunk key.</param>
  /// <param name="revision">Revision of the change.</param>
  internal void MarkChunk(LilPoint chunkKey, long revision) => ChunkRevisions[chunkKey] = revision;

  /// <summary>Set every chunk stamp to revision 0; the same chunks stay stamped.</summary>
  internal void ResetChunkRevisions()
  {
    foreach (var key in ChunkRevisions.Keys.ToList()) ChunkRevisions[key] = 0;
  }

  /// <summary>Stamp every chunk a box of cells reaches (raw: no checks).</summary>
  /// <param name="cells">A valid box of cells.</param>
  /// <param name="revision">Revision of the change.</param>
  internal void MarkChunks(LilBox cells, long revision)
  {
    foreach (var (key, _) in ChunkAddressing.ChunkParts(cells)) ChunkRevisions[key] = revision;
  }

  #endregion

  #region Reads

  /// <summary>Get a cell.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>The cell; empty when its chunk is missing.</returns>
  public LilCell GetCell(LilPoint cell)
  {
    return Geometry.TryGet(ChunkAddressing.ChunkKeyOf(cell), out var chunk)
      ? chunk.Cells[ChunkAddressing.LocalIndex(cell)]
      : default;
  }

  /// <summary>Get a face.</summary>
  /// <param name="face">Face address; any coordinates.</param>
  /// <returns>The face; open when its chunk is missing.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The face's axis is not a defined value.</exception>
  public LilFace GetFace(LilFaceRef face)
  {
    CheckAxis(face.Axis, nameof(face));
    return Geometry.TryGet(ChunkAddressing.ChunkKeyOf(face.Cell), out var chunk)
      ? chunk.Faces[LilGeometryChunk.FaceIndex(ChunkAddressing.LocalIndex(face.Cell), face.Axis)]
      : default;
  }

  /// <summary>Get the owner of a cell.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>Id of the owning leaf area; 0 when unowned or its chunk is missing.</returns>
  public int GetOwner(LilPoint cell)
  {
    return Owners.TryGet(ChunkAddressing.ChunkKeyOf(cell), out var chunk)
      ? chunk.Owner[ChunkAddressing.LocalIndex(cell)]
      : 0;
  }

  /// <summary>
  /// Visit every cell of a box, missing chunks included (as empty cells). Order: chunk by chunk in
  /// (Z, Y, X) chunk order, and (Z, Y, X) within each chunk; deterministic.
  /// </summary>
  /// <param name="box">Box of cells; valid and within the coordinate limits.</param>
  /// <param name="visitor">Called with each cell's coordinates and value.</param>
  /// <exception cref="ArgumentNullException"><paramref name="visitor"/> is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="box"/> is invalid or outside the coordinate limits.</exception>
  public void ForEachCell(LilBox box, Action<LilPoint, LilCell> visitor)
  {
    if (visitor == null) throw new ArgumentNullException(nameof(visitor));
    CheckBox(box, nameof(box));
    foreach (var (key, part) in ChunkAddressing.ChunkParts(box))
    {
      var cells = Geometry.TryGet(key, out var chunk) ? chunk.Cells : null;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
      {
        var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z));
        for (var x = min.X; x < max.X; x++)
          visitor(new LilPoint(x, y, z), cells is null ? default : cells[row + x - min.X]);
      }
    }
  }

  /// <summary>
  /// Visit the owner of every cell of a box, missing chunks included (as 0). Same order as
  /// <see cref="ForEachCell"/>.
  /// </summary>
  /// <param name="box">Box of cells; valid and within the coordinate limits.</param>
  /// <param name="visitor">Called with each cell's coordinates and owner id.</param>
  /// <exception cref="ArgumentNullException"><paramref name="visitor"/> is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="box"/> is invalid or outside the coordinate limits.</exception>
  public void ForEachOwner(LilBox box, Action<LilPoint, int> visitor)
  {
    if (visitor == null) throw new ArgumentNullException(nameof(visitor));
    CheckBox(box, nameof(box));
    foreach (var (key, part) in ChunkAddressing.ChunkParts(box))
    {
      var owners = Owners.TryGet(key, out var chunk) ? chunk.Owner : null;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
      {
        var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z));
        for (var x = min.X; x < max.X; x++)
          visitor(new LilPoint(x, y, z), owners is null ? 0 : owners[row + x - min.X]);
      }
    }
  }

  /// <summary>Create an accessor that caches the last chunk it read, for fast neighbouring reads.</summary>
  /// <returns>A new accessor over this space.</returns>
  public SpaceAccessor CreateAccessor() => new(this);

  #endregion

  #region Raw writes

  /// <summary>Write a cell (raw: no bounds, no canonical check).</summary>
  /// <param name="cell">Cell coordinates within the coordinate limits.</param>
  /// <param name="value">New cell.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="cell"/> is outside the coordinate limits.</exception>
  internal void WriteCell(LilPoint cell, LilCell value)
  {
    if (!CoordinateLimits.IsCellInLimits(cell))
      throw new ArgumentOutOfRangeException(nameof(cell), cell, "Cell is outside the coordinate limits.");
    var chunk = GetChunkForWrite(Geometry, ChunkAddressing.ChunkKeyOf(cell), value == default);
    if (chunk != null) chunk.Cells[ChunkAddressing.LocalIndex(cell)] = value;
  }

  /// <summary>Write a face (raw: no structural checks).</summary>
  /// <param name="face">Face within the coordinate limits (plane up to MaxCoordinate).</param>
  /// <param name="value">New face.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> is outside the limits or has an undefined axis.</exception>
  internal void WriteFace(LilFaceRef face, LilFace value)
  {
    if (!face.IsWithinLimits)
      throw new ArgumentOutOfRangeException(nameof(face), face, "Face is outside the coordinate limits.");
    var chunk = GetChunkForWrite(Geometry, ChunkAddressing.ChunkKeyOf(face.Cell), value == default);
    if (chunk != null) chunk.Faces[LilGeometryChunk.FaceIndex(ChunkAddressing.LocalIndex(face.Cell), face.Axis)] = value;
  }

  /// <summary>Write the owner of a cell (raw: no bounds, no area checks).</summary>
  /// <param name="cell">Cell coordinates within the coordinate limits.</param>
  /// <param name="areaId">Owning leaf area id; 0 = none.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="cell"/> is outside the coordinate limits.</exception>
  internal void WriteOwner(LilPoint cell, int areaId)
  {
    if (!CoordinateLimits.IsCellInLimits(cell))
      throw new ArgumentOutOfRangeException(nameof(cell), cell, "Cell is outside the coordinate limits.");
    var chunk = GetChunkForWrite(Owners, ChunkAddressing.ChunkKeyOf(cell), areaId == 0);
    if (chunk != null) chunk.Owner[ChunkAddressing.LocalIndex(cell)] = areaId;
  }

  /// <summary>Fill a box of cells with one value, chunk by chunk (raw).</summary>
  /// <param name="box">Box within the coordinate limits.</param>
  /// <param name="value">New cell.</param>
  /// <exception cref="ArgumentException"><paramref name="box"/> is invalid or outside the coordinate limits.</exception>
  internal void FillCells(LilBox box, LilCell value)
  {
    CheckBox(box, nameof(box));
    var isDefault = value == default;
    foreach (var (key, part) in ChunkAddressing.ChunkParts(box))
    {
      var chunk = GetChunkForWrite(Geometry, key, isDefault);
      if (chunk == null) continue;
      var cells = chunk.Cells;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
        Array.Fill(cells, value, ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z)), max.X - min.X);
    }
  }

  /// <summary>Fill a rectangle of faces with one value, chunk by chunk (raw).</summary>
  /// <param name="rect">Rect within the coordinate limits.</param>
  /// <param name="value">New face.</param>
  /// <exception cref="ArgumentException"><paramref name="rect"/> is invalid, has an undefined axis or is outside the coordinate limits.</exception>
  internal void FillFaces(LilFaceRect rect, LilFace value)
  {
    if (!rect.IsWithinLimits)
      throw new ArgumentException("Rect is invalid or outside the coordinate limits.", nameof(rect));
    var isDefault = value == default;
    var axis = rect.Axis;
    // The faces of a rect are owned by the cells on its side B.
    foreach (var (key, part) in ChunkAddressing.ChunkParts(rect.GetCells(EnFaceSide.B)))
    {
      var chunk = GetChunkForWrite(Geometry, key, isDefault);
      if (chunk == null) continue;
      var faces = chunk.Faces;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
      {
        var row = ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z));
        for (var index = row; index < row + max.X - min.X; index++) faces[LilGeometryChunk.FaceIndex(index, axis)] = value;
      }
    }
  }

  /// <summary>Fill the owner of a box of cells, chunk by chunk (raw).</summary>
  /// <param name="box">Box within the coordinate limits.</param>
  /// <param name="areaId">Owning leaf area id; 0 = none.</param>
  /// <exception cref="ArgumentException"><paramref name="box"/> is invalid or outside the coordinate limits.</exception>
  internal void FillOwners(LilBox box, int areaId)
  {
    CheckBox(box, nameof(box));
    foreach (var (key, part) in ChunkAddressing.ChunkParts(box))
    {
      var chunk = GetChunkForWrite(Owners, key, areaId == 0);
      if (chunk == null) continue;
      var owners = chunk.Owner;
      var (min, max) = (part.Min, part.Max);
      for (var z = min.Z; z < max.Z; z++)
      for (var y = min.Y; y < max.Y; y++)
        Array.Fill(owners, areaId, ChunkAddressing.LocalIndex(new LilPoint(min.X, y, z)), max.X - min.X);
    }
  }

  #endregion

  #region Helpers

  /// <summary>Chunk with <paramref name="key"/> for a write; null when writing a default into a missing chunk.</summary>
  private static TChunk? GetChunkForWrite<TChunk>(LilChunkGrid<TChunk> grid, LilPoint key, bool isDefault)
    where TChunk : class
  {
    if (isDefault) return grid.TryGet(key, out var existing) ? existing : null;
    return grid.GetOrCreate(key);
  }



  /// <summary>Throw when a box is invalid or outside the coordinate limits.</summary>
  private static void CheckBox(LilBox box, string paramName)
  {
    if (!box.IsWithinLimits)
      throw new ArgumentException("Box is invalid or outside the coordinate limits.", paramName);
  }

  /// <summary>Throw when an axis is not a defined value.</summary>
  internal static void CheckAxis(EnDimension axis, string paramName)
  {
    if (axis > EnDimension.Z)
      throw new ArgumentOutOfRangeException(paramName, axis, "Unknown EnDimension value.");
  }

  #endregion
}
