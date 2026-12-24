using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Candidate vertices of notch fillers in one space: the corners of every face with a boundary in the dirty chunks and
/// their 26 neighboring chunks, as one bitmap per chunk (a vertex belongs to the chunk of the cell it is the minimum
/// corner of, bit <see cref="ChunkAddressing.LocalIndex(LilPoint)"/>). Reused across the spaces of one realization.
/// </summary>
internal sealed class FillerCandidates
{
  /// <summary>Bits per bitmap word.</summary>
  private const int WordBits = 64;

  /// <summary>Words per chunk bitmap: one bit per cell.</summary>
  private const int WordsPerChunk = ChunkAddressing.CellsPerChunk / WordBits;

  /// <summary>Bitmaps by chunk key.</summary>
  private readonly Dictionary<LilPoint, ulong[]> _bits = new();

  /// <summary>Cleared bitmaps of earlier spaces, for reuse.</summary>
  private readonly Stack<ulong[]> _spare = new();

  /// <summary>Chunks whose faces are scanned: the dirty ones and their neighbors.</summary>
  private readonly HashSet<LilPoint> _scanned = new();

  /// <summary>Key of the bitmap last marked (most corners fall in the same chunk as the one before).</summary>
  private LilPoint _lastKey;

  /// <summary>Bitmap last marked; null after clearing.</summary>
  private ulong[]? _lastBits;

  /// <summary>Chunks with candidates, in (Z, Y, X) key order.</summary>
  public List<CandidateChunk> Chunks { get; } = new();

  /// <summary>Replace the candidates with those of a space's dirty chunks.</summary>
  /// <param name="space">The space.</param>
  /// <param name="dirty">Its dirty chunks.</param>
  public void Collect(LilSpace space, DirtySet dirty)
  {
    Clear();
    foreach (var key in dirty.Ordered)
    {
      for (var dz = -1; dz <= 1; dz++)
      for (var dy = -1; dy <= 1; dy++)
      for (var dx = -1; dx <= 1; dx++)
        _scanned.Add(new LilPoint(key.X + dx, key.Y + dy, key.Z + dz));
    }
    foreach (var key in _scanned)
    {
      if (space.Geometry.TryGet(key, out var chunk)) MarkCorners(chunk);
    }
    foreach (var entry in _bits) Chunks.Add(new CandidateChunk(entry.Key, entry.Value, dirty.Lookup.Contains(entry.Key)));
    Chunks.Sort(static (left, right) => ChunkAddressing.KeyComparer.Compare(left.Key, right.Key));
  }

  /// <summary>
  /// Mark the 4 corners of every face with a boundary in a chunk. A filler always has a face with its vertex as a
  /// corner, but along a gap in a slab (<see cref="MissingBlocks"/>) that may be the wall's alone, and along one in a wall
  /// (<see cref="GapRuns"/>) the slab's, so no axis can be skipped.
  /// </summary>
  private void MarkCorners(LilGeometryChunk chunk)
  {
    var faces = chunk.Faces;
    for (var cellIndex = 0; cellIndex < ChunkAddressing.CellsPerChunk; cellIndex++)
    {
      var faceIndex = cellIndex * ChunkAddressing.FacesPerCell;
      var x = faces[faceIndex + (int)EnDimension.X].BoundaryType != 0;
      var (y, z) = (faces[faceIndex + (int)EnDimension.Y].BoundaryType != 0, faces[faceIndex + (int)EnDimension.Z].BoundaryType != 0);
      if (!x && !y && !z) continue;
      var cell = ChunkAddressing.CellAt(chunk.Origin, cellIndex);
      // A face ⊥ an axis has its corners at the cell, moved by 0 or 1 along both other axes.
      if (x) MarkFace(cell, 0, 1, 1);
      if (y) MarkFace(cell, 1, 0, 1);
      if (z) MarkFace(cell, 1, 1, 0);
    }
  }

  /// <summary>Mark the corners of a face of a cell: the cell moved by 0 or 1 along each axis whose step is 1.</summary>
  private void MarkFace(LilPoint cell, int stepX, int stepY, int stepZ)
  {
    for (var dz = 0; dz <= stepZ; dz++)
    for (var dy = 0; dy <= stepY; dy++)
    for (var dx = 0; dx <= stepX; dx++)
      Mark(new LilPoint(cell.X + dx, cell.Y + dy, cell.Z + dz));
  }

  /// <summary>Mark a vertex.</summary>
  private void Mark(LilPoint vertex)
  {
    var key = ChunkAddressing.ChunkKeyOf(vertex);
    if (_lastBits is null || key != _lastKey)
    {
      if (!_bits.TryGetValue(key, out var bits))
      {
        bits = _spare.Count > 0 ? _spare.Pop() : new ulong[WordsPerChunk];
        _bits.Add(key, bits);
      }
      (_lastKey, _lastBits) = (key, bits);
    }
    var index = ChunkAddressing.LocalIndex(vertex);
    _lastBits[index / WordBits] |= 1UL << (index % WordBits);
  }

  /// <summary>Forget every candidate, keeping the bitmaps for reuse.</summary>
  private void Clear()
  {
    foreach (var bits in _bits.Values)
    {
      Array.Clear(bits, 0, bits.Length);
      _spare.Push(bits);
    }
    _bits.Clear();
    _scanned.Clear();
    Chunks.Clear();
    _lastBits = null;
  }
}

/// <summary>A chunk's candidate bitmap.</summary>
/// <param name="Key">The chunk key.</param>
/// <param name="Bits">One bit per vertex, by local index.</param>
/// <param name="Dirty">Whether the chunk itself is dirty.</param>
internal readonly record struct CandidateChunk(LilPoint Key, ulong[] Bits, bool Dirty)
{
  /// <summary>Bits per bitmap word.</summary>
  private const int WordBits = 64;

  /// <summary>Mask of the bits of one X row.</summary>
  private const ulong RowMask = (1UL << ChunkAddressing.ChunkSizeX) - 1;

  /// <summary>The bits of an X row, bit n for local x = n (a row never spans two words).</summary>
  /// <param name="localY">Local y of the row.</param>
  /// <param name="localZ">Local z of the row.</param>
  public ulong RowBits(int localY, int localZ)
  {
    var index = ChunkAddressing.LocalIndex(0, localY, localZ);
    return (Bits[index / WordBits] >> (index % WordBits)) & RowMask;
  }
}
