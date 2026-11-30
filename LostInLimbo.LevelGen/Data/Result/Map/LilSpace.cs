using System;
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
/// Record equality and <c>with</c> compare and share the grids by reference; use the world copy for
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

  /// <summary>
  /// Create a deep copy: same id, flags and bounds, and both grids rebuilt chunk by chunk with copied
  /// arrays, so the copy shares no mutable state with this space. Chunks are added in sorted order,
  /// so the copy's chunk order equals this space's.
  /// </summary>
  /// <returns>The copy.</returns>
  internal LilSpace DeepCopy()
  {
    var copy = new LilSpace { Id = Id, Removed = Removed, Bounds = Bounds };
    foreach (var key in Geometry.SortedKeys)
      if (Geometry.TryGet(key, out var chunk)) chunk.CopyTo(copy.Geometry.GetOrCreate(key));
    foreach (var key in Owners.SortedKeys)
      if (Owners.TryGet(key, out var chunk)) chunk.CopyTo(copy.Owners.GetOrCreate(key));
    return copy;
  }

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
      ForEachInPart(part, (cell, index) => visitor(cell, cells?[index] ?? default));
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
      ForEachInPart(part, (cell, index) => visitor(cell, owners?[index] ?? 0));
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
      ForEachInPart(part, (_, index) => chunk.Cells[index] = value);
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
      ForEachInPart(part, (_, index) => chunk.Faces[LilGeometryChunk.FaceIndex(index, axis)] = value);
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
      ForEachInPart(part, (_, index) => chunk.Owner[index] = areaId);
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

  /// <summary>Visit every cell of a part (inside one chunk) in (Z, Y, X) order, with its local index.</summary>
  private static void ForEachInPart(LilBox part, Action<LilPoint, int> visit)
  {
    var max = part.Max;
    for (var z = part.Min.Z; z < max.Z; z++)
      for (var y = part.Min.Y; y < max.Y; y++)
        for (var x = part.Min.X; x < max.X; x++)
        {
          var cell = new LilPoint(x, y, z);
          visit(cell, ChunkAddressing.LocalIndex(cell));
        }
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
