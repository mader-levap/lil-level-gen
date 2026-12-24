using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>A box of chunk keys, both ends inclusive.</summary>
/// <param name="Min">Lowest key.</param>
/// <param name="Max">Highest key.</param>
internal readonly record struct ChunkRange(LilPoint Min, LilPoint Max)
{
  /// <summary>The chunks a box may reach.</summary>
  /// <param name="min">Minimum corner, meters.</param>
  /// <param name="max">Maximum corner, meters.</param>
  /// <param name="grow">Cells to add on every side.</param>
  /// <returns>The range.</returns>
  public static ChunkRange Of(Vector3 min, Vector3 max, int grow) => new(KeyOf(min, -grow), KeyOf(max, grow));

  /// <summary>The chunk of the cell some cells away from a point's on every axis.</summary>
  private static LilPoint KeyOf(Vector3 point, int by) => ChunkAddressing.ChunkKeyOf(
    new LilPoint((int)MathF.Floor(point.X) + by, (int)MathF.Floor(point.Y) + by, (int)MathF.Floor(point.Z) + by));
}

/// <summary>A set of chunk keys that remembers the last hit: neighboring pieces mostly ask for the same chunk.</summary>
internal sealed class ChunkSet
{
  /// <summary>The keys. Their order must not matter to whoever walks them.</summary>
  public HashSet<LilPoint> Keys { get; } = new();

  /// <summary>The last range found or added; empty when null.</summary>
  private ChunkRange? _last;

  /// <summary>Add a key.</summary>
  /// <param name="key">The key.</param>
  public void Add(LilPoint key) => Keys.Add(key);

  /// <summary>Add every key of a range.</summary>
  /// <param name="range">The range.</param>
  public void Add(ChunkRange range)
  {
    if (range == _last) return;
    _last = range;
    for (var z = range.Min.Z; z <= range.Max.Z; z++)
    for (var y = range.Min.Y; y <= range.Max.Y; y++)
    for (var x = range.Min.X; x <= range.Max.X; x++)
      Keys.Add(new LilPoint(x, y, z));
  }

  /// <summary>Whether any key of a range is in the set.</summary>
  /// <param name="range">The range.</param>
  /// <returns>True when one is.</returns>
  public bool Reaches(ChunkRange range)
  {
    if (range == _last) return true;
    for (var z = range.Min.Z; z <= range.Max.Z; z++)
    for (var y = range.Min.Y; y <= range.Max.Y; y++)
    for (var x = range.Min.X; x <= range.Max.X; x++)
    {
      if (!Keys.Contains(new LilPoint(x, y, z))) continue;
      _last = range;
      return true;
    }
    return false;
  }
}
