using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Fast reader of one <see cref="LilSpace"/>: caches the last geometry chunk and the last owner chunk
/// it read, so neighbouring reads skip the chunk lookup. Gives the same results as the
/// <see cref="LilSpace"/> reads.
/// </summary>
/// <remarks>
/// Mutable struct: keep it in a local variable and pass it by <see langword="ref"/>; a copy caches
/// separately. Only hits are cached, never a missing chunk, so a chunk allocated later is still seen
/// (chunks are never freed). Not thread-safe; create one per thread. Create with
/// <see cref="LilSpace.CreateAccessor"/>; <c>default</c> is unusable.
/// </remarks>
public struct SpaceAccessor
{
  /// <summary>The space read; <see langword="null"/> only in a <c>default</c> accessor.</summary>
  private readonly LilSpace _space;

  /// <summary>Key of <see cref="_geometry"/>; meaningless while it is null.</summary>
  private LilPoint _geometryKey;

  /// <summary>Last geometry chunk read; null until one is found.</summary>
  private LilGeometryChunk? _geometry;

  /// <summary>Key of <see cref="_owner"/>; meaningless while it is null.</summary>
  private LilPoint _ownerKey;

  /// <summary>Last owner chunk read; null until one is found.</summary>
  private LilOwnerChunk? _owner;

  /// <summary>Create an accessor over a space.</summary>
  /// <param name="space">The space to read.</param>
  /// <exception cref="ArgumentNullException"><paramref name="space"/> is null.</exception>
  public SpaceAccessor(LilSpace space)
  {
    _space = space ?? throw new ArgumentNullException(nameof(space));
    _geometryKey = default;
    _geometry = null;
    _ownerKey = default;
    _owner = null;
  }

  /// <summary>Get a cell; see <see cref="LilSpace.GetCell"/>.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>The cell; empty when its chunk is missing.</returns>
  /// <exception cref="InvalidOperationException">The accessor is <c>default</c>.</exception>
  public LilCell GetCell(LilPoint cell)
  {
    var chunk = GeometryChunk(ChunkAddressing.ChunkKeyOf(cell));
    return chunk?.Cells[ChunkAddressing.LocalIndex(cell)] ?? default;
  }

  /// <summary>Get a face; see <see cref="LilSpace.GetFace"/>.</summary>
  /// <param name="face">Face address; any coordinates.</param>
  /// <returns>The face; open when its chunk is missing.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The face's axis is not a defined value.</exception>
  /// <exception cref="InvalidOperationException">The accessor is <c>default</c>.</exception>
  public LilFace GetFace(LilFaceRef face)
  {
    LilSpace.CheckAxis(face.Axis, nameof(face));
    var chunk = GeometryChunk(ChunkAddressing.ChunkKeyOf(face.Cell));
    return chunk?.Faces[LilGeometryChunk.FaceIndex(ChunkAddressing.LocalIndex(face.Cell), face.Axis)] ?? default;
  }

  /// <summary>Get the owner of a cell; see <see cref="LilSpace.GetOwner"/>.</summary>
  /// <param name="cell">Cell coordinates; any value.</param>
  /// <returns>Id of the owning leaf area; 0 when unowned or its chunk is missing.</returns>
  /// <exception cref="InvalidOperationException">The accessor is <c>default</c>.</exception>
  public int GetOwner(LilPoint cell)
  {
    var key = ChunkAddressing.ChunkKeyOf(cell);
    if (_owner == null || _ownerKey != key)
    {
      if (!Space.Owners.TryGet(key, out var chunk)) return 0;
      _owner = chunk;
      _ownerKey = key;
    }
    return _owner.Owner[ChunkAddressing.LocalIndex(cell)];
  }

  /// <summary>The space; throws for a <c>default</c> accessor.</summary>
  private readonly LilSpace Space =>
    _space ?? throw new InvalidOperationException("SpaceAccessor is default; create it with LilSpace.CreateAccessor.");

  /// <summary>Geometry chunk with <paramref name="key"/>, from the cache or the grid; null when missing.</summary>
  private LilGeometryChunk? GeometryChunk(LilPoint key)
  {
    if (_geometry != null && _geometryKey == key) return _geometry;
    if (!Space.Geometry.TryGet(key, out var chunk)) return null;
    _geometry = chunk;
    _geometryKey = key;
    return chunk;
  }
}
