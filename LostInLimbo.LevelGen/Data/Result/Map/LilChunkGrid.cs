using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Sparse grid of chunks (16×16×4 cells each, see <see cref="ChunkAddressing"/>). Owns chunk
/// lookup, allocation on first write and ordering; knows nothing about what a chunk holds.
/// </summary>
/// <remarks>
/// The dictionary is used for lookup only; every enumeration goes through <see cref="SortedKeys"/> or
/// <see cref="SortedChunks"/>, so dictionary order is never observed. <see cref="SortedKeys"/> is rebuilt eagerly when
/// a chunk is added, never lazily on read, so concurrent readers of a published world see no hidden writes.
/// Chunks are never freed.
/// </remarks>
/// <typeparam name="TChunk">Chunk type.</typeparam>
internal sealed class LilChunkGrid<TChunk> where TChunk : class
{
  /// <summary>Creates an empty chunk given its origin (minimum cell).</summary>
  private readonly Func<LilPoint, TChunk> _createChunk;

  /// <summary>Chunk key → chunk; lookup only, never enumerated.</summary>
  private readonly Dictionary<LilPoint, TChunk> _chunks = new();

  /// <summary>Keys of <see cref="_chunks"/> in (Z, Y, X) order; replaced, never changed, when a chunk is added.</summary>
  private LilPoint[] _sortedKeys = Array.Empty<LilPoint>();

  /// <summary>Create an empty grid.</summary>
  /// <param name="createChunk">Creates an empty chunk given its origin (minimum cell).</param>
  /// <exception cref="ArgumentNullException"><paramref name="createChunk"/> is null.</exception>
  public LilChunkGrid(Func<LilPoint, TChunk> createChunk)
  {
    _createChunk = createChunk ?? throw new ArgumentNullException(nameof(createChunk));
  }

  /// <summary>Number of allocated chunks.</summary>
  public int Count => _chunks.Count;

  /// <summary>Keys of the allocated chunks in (Z, Y, X) order.</summary>
  public IReadOnlyList<LilPoint> SortedKeys => _sortedKeys;

  /// <summary>
  /// The allocated chunks with their keys, in (Z, Y, X) key order (the order of <see cref="SortedKeys"/>).
  /// Enumerates the keys allocated when the enumeration starts: <see cref="GetOrCreate"/> replaces the key
  /// array rather than changing it, so allocating during enumeration is safe and shows in the next one.
  /// </summary>
  /// <returns>Key and chunk pairs.</returns>
  public IEnumerable<(LilPoint Key, TChunk Chunk)> SortedChunks()
  {
    var keys = _sortedKeys;
    foreach (var key in keys) yield return (key, _chunks[key]);
  }

  /// <summary>Look a chunk up.</summary>
  /// <param name="key">Chunk key.</param>
  /// <param name="chunk">The chunk when allocated.</param>
  /// <returns><see langword="true"/> when the chunk is allocated.</returns>
  public bool TryGet(LilPoint key, [MaybeNullWhen(false)] out TChunk chunk)
  {
    return _chunks.TryGetValue(key, out chunk);
  }

  /// <summary>Get a chunk, allocating it (and updating <see cref="SortedKeys"/>) when missing.</summary>
  /// <param name="key">Chunk key.</param>
  /// <returns>The existing or new chunk.</returns>
  public TChunk GetOrCreate(LilPoint key)
  {
    if (_chunks.TryGetValue(key, out var chunk)) return chunk;

    chunk = _createChunk(ChunkAddressing.OriginOf(key));
    _chunks.Add(key, chunk);

    var index = ~Array.BinarySearch(_sortedKeys, key, ChunkAddressing.KeyComparer);
    var keys = new LilPoint[_sortedKeys.Length + 1];
    Array.Copy(_sortedKeys, 0, keys, 0, index);
    keys[index] = key;
    Array.Copy(_sortedKeys, index, keys, index + 1, _sortedKeys.Length - index);
    _sortedKeys = keys;
    return chunk;
  }
}
