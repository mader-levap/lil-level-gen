using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>What a box does to the sides of others (see <see cref="HiddenSides"/>).</summary>
internal enum EnCoverRole : byte
{
  /// <summary>Drawn and opaque: covers others.</summary>
  Opaque = 0,

  /// <summary>As <see cref="Opaque"/>, and drawn whole by the consumer: it comes first where sides share a plane.</summary>
  Frame = 1,

  /// <summary>Opaque but not drawn itself (solid mass): covers others, but gives way where sides share a plane.</summary>
  Mass = 2,

  /// <summary>Drawn but see-through: covers only what is see-through too, so panes in a row are one.</summary>
  SeeThrough = 3,
}

/// <summary>
/// Finds the sides of axis-aligned boxes that other boxes cover completely, so they need not be drawn. Add every box, then
/// ask for each. Deterministic; engine-neutral and free of asset keys, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// Whole or nothing: a side is hidden only when every spot on it is covered, by one box or by several together. A spot is
/// covered when the spot just outside it lies in another box that covers it (<see cref="EnCoverRole"/>). A side that is
/// partly open is not hidden, so nothing visible is ever lost.
/// </para>
/// <para>
/// Sides on one plane that face the same way and overlap: each shared spot belongs to one of them and is covered for the
/// others. A frame comes first, then the larger side, then the lower minimum corner, maximum corner and finishes, and only
/// for boxes equal in all that the one added first. These compare exactly, without a tolerance, so sides can never
/// cover each other in a circle, and the order of adding doesn't matter unless two boxes are equal.
/// </para>
/// <para>
/// Lengths up to <see cref="MapTolerances.PositionEpsilon"/> count as nothing: gaps, overhangs, and sides that thin (always
/// hidden).
/// </para>
/// <para>
/// Performance: boxes are found through the cells they lie in, hashed into buckets. Boxes sharing a bucket by chance are
/// only looked at and dismissed.
/// </para>
/// </remarks>
internal sealed class HiddenSides
{
  /// <summary>Lengths up to this (meters) are nothing.</summary>
  private const float Epsilon = MapTolerances.PositionEpsilon;

  /// <summary>How far around a box its neighbors are looked up, meters; above <see cref="Epsilon"/>, so rounding loses none.</summary>
  private const float Reach = 2 * Epsilon;

  /// <summary>Number of axes, and so of coordinates per corner.</summary>
  private const int Axes = 3;

  /// <summary>Coordinates per covered rectangle: min and max along both in-plane axes.</summary>
  private const int RectSize = 4;

  /// <summary>Fewest buckets; a power of two.</summary>
  private const int MinBuckets = 64;

  /// <summary>Minimum corners, three coordinates per box.</summary>
  private float[] _min;

  /// <summary>Maximum corners, three coordinates per box.</summary>
  private float[] _max;

  /// <summary>Finishes per box.</summary>
  private LilPieceMaterials[] _finishes;

  /// <summary>Role per box.</summary>
  private EnCoverRole[] _roles;

  /// <summary>Per box, the last box whose neighbors it was collected for, plus 1; 0 for none.</summary>
  private int[] _seen;

  /// <summary>Per bucket, its last entry plus 1; 0 when empty.</summary>
  private int[] _buckets;

  /// <summary>Per entry, its box.</summary>
  private int[] _entryBoxes;

  /// <summary>Per entry, the hash of its cell.</summary>
  private int[] _entryHashes;

  /// <summary>Per entry, the next one of its bucket plus 1; 0 at the end.</summary>
  private int[] _entryNext;

  /// <summary>Number of entries: one per box and cell it lies in.</summary>
  private int _entries;

  /// <summary>Neighbors of the box asked for.</summary>
  private int[] _near = new int[32];

  /// <summary>Covered parts of the side looked at (<see cref="RectSize"/> coordinates each).</summary>
  private float[] _rects = new float[16 * RectSize];

  /// <summary>Breakpoints along the first in-plane axis.</summary>
  private float[] _breaksU = new float[32];

  /// <summary>Breakpoints along the second in-plane axis.</summary>
  private float[] _breaksV = new float[32];

  /// <summary>Create without boxes.</summary>
  /// <param name="capacity">Expected number of boxes; it grows as needed.</param>
  public HiddenSides(int capacity = 16)
  {
    capacity = Math.Max(capacity, 1);
    _min = new float[capacity * Axes];
    _max = new float[capacity * Axes];
    _finishes = new LilPieceMaterials[capacity];
    _roles = new EnCoverRole[capacity];
    _seen = new int[capacity];
    var buckets = MinBuckets;
    while (buckets < 2 * capacity) buckets *= 2;
    _buckets = new int[buckets];
    _entryBoxes = new int[buckets];
    _entryHashes = new int[buckets];
    _entryNext = new int[buckets];
  }

  /// <summary>Number of boxes.</summary>
  public int Count { get; private set; }

  /// <summary>Add a box. All boxes must be added before the first <see cref="Of"/> that should see them.</summary>
  /// <param name="min">Minimum corner, meters; finite.</param>
  /// <param name="max">Maximum corner, meters; finite and at least <paramref name="min"/> on every axis.</param>
  /// <param name="role">What it covers.</param>
  /// <param name="finishes">Finishes of its sides; they only decide between otherwise equal boxes.</param>
  /// <returns>Its index, for <see cref="Of"/>.</returns>
  public int Add(Vector3 min, Vector3 max, EnCoverRole role, LilPieceMaterials finishes = default)
  {
    if (Count == _roles.Length) GrowBoxes();
    var box = Count++;
    var at = box * Axes;
    (_min[at], _min[at + 1], _min[at + 2]) = (min.X, min.Y, min.Z);
    (_max[at], _max[at + 1], _max[at + 2]) = (max.X, max.Y, max.Z);
    _finishes[box] = finishes;
    _roles[box] = role;

    var (x0, x1) = (Floor(min.X), LastCell(min.X, max.X));
    var (y0, y1) = (Floor(min.Y), LastCell(min.Y, max.Y));
    var (z0, z1) = (Floor(min.Z), LastCell(min.Z, max.Z));
    for (var z = z0; z <= z1; z++)
    for (var y = y0; y <= y1; y++)
    for (var x = x0; x <= x1; x++)
      AddEntry(box, Hash(x, y, z));
    return box;
  }

  /// <summary>The sides of a box that the other boxes cover completely, along the world axes.</summary>
  /// <param name="box">Its index from <see cref="Add"/>.</param>
  /// <returns>The hidden sides.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="box"/> is not the index of a box.</exception>
  public EnPieceSides Of(int box)
  {
    if (box < 0 || box >= Count) throw new ArgumentOutOfRangeException(nameof(box), box, Invariant($"Not a box index ({Count} boxes)."));
    var near = CollectNear(box);
    var sides = 0;
    for (var axis = 0; axis < Axes; axis++)
    {
      if (IsHidden(box, axis, false, near)) sides |= 1 << (2 * axis);
      if (IsHidden(box, axis, true, near)) sides |= 2 << (2 * axis);
    }
    return (EnPieceSides)sides;
  }

  #region Neighbors

  /// <summary>Fill <see cref="_near"/> with the covering boxes that touch or overlap a box.</summary>
  /// <returns>Their number.</returns>
  private int CollectNear(int box)
  {
    var at = box * Axes;
    var (minX, minY, minZ) = (_min[at] - Reach, _min[at + 1] - Reach, _min[at + 2] - Reach);
    var (maxX, maxY, maxZ) = (_max[at] + Reach, _max[at + 1] + Reach, _max[at + 2] + Reach);
    var (x0, x1, y0, y1, z0, z1) = (Floor(minX), Floor(maxX), Floor(minY), Floor(maxY), Floor(minZ), Floor(maxZ));
    var mask = _buckets.Length - 1;
    var stamp = box + 1;
    _seen[box] = stamp; // not its own neighbor
    var count = 0;
    for (var z = z0; z <= z1; z++)
    for (var y = y0; y <= y1; y++)
    for (var x = x0; x <= x1; x++)
    {
      for (var entry = _buckets[Hash(x, y, z) & mask]; entry != 0; entry = _entryNext[entry - 1])
      {
        var other = _entryBoxes[entry - 1];
        if (_seen[other] == stamp) continue;
        _seen[other] = stamp;
        var o = other * Axes;
        if (_min[o] > maxX || _max[o] < minX || _min[o + 1] > maxY || _max[o + 1] < minY || _min[o + 2] > maxZ || _max[o + 2] < minZ) continue;
        if (count == _near.Length) Array.Resize(ref _near, 2 * count);
        _near[count++] = other;
      }
    }
    return count;
  }

  /// <summary>Put a box into the bucket of a cell's hash.</summary>
  private void AddEntry(int box, int hash)
  {
    if (_entries == _entryBoxes.Length) GrowEntries();
    ref var bucket = ref _buckets[hash & (_buckets.Length - 1)];
    (_entryBoxes[_entries], _entryHashes[_entries], _entryNext[_entries]) = (box, hash, bucket);
    bucket = ++_entries;
  }

  /// <summary>Double the entries and buckets, sorting the entries in again.</summary>
  private void GrowEntries()
  {
    var size = 2 * _entryBoxes.Length;
    Array.Resize(ref _entryBoxes, size);
    Array.Resize(ref _entryHashes, size);
    Array.Resize(ref _entryNext, size);
    _buckets = new int[size];
    for (var entry = 0; entry < _entries; entry++)
    {
      ref var bucket = ref _buckets[_entryHashes[entry] & (size - 1)];
      _entryNext[entry] = bucket;
      bucket = entry + 1;
    }
  }

  /// <summary>Double the room for boxes.</summary>
  private void GrowBoxes()
  {
    var size = 2 * _roles.Length;
    Array.Resize(ref _min, size * Axes);
    Array.Resize(ref _max, size * Axes);
    Array.Resize(ref _finishes, size);
    Array.Resize(ref _roles, size);
    Array.Resize(ref _seen, size);
  }

  /// <summary>Hash of a cell; neighboring cells get different buckets.</summary>
  private static int Hash(int x, int y, int z) => unchecked(x + y * 73 + z * 5167);

  /// <summary>The cell coordinate a coordinate lies in.</summary>
  private static int Floor(float value)
  {
    var whole = (int)value;
    return whole > value ? whole - 1 : whole;
  }

  /// <summary>The last cell coordinate a span reaches into; one that only touches the next cell doesn't reach it.</summary>
  private static int LastCell(float min, float max)
  {
    var last = Floor(max);
    return last == max && max > min ? last - 1 : last;
  }

  #endregion

  #region One side

  /// <summary>Whether a side of a box is covered completely.</summary>
  /// <param name="box">The box.</param>
  /// <param name="axis">Axis the side is perpendicular to (0 X, 1 Y, 2 Z).</param>
  /// <param name="atMax">Whether it is the side at the maximum.</param>
  /// <param name="near">Number of neighbors in <see cref="_near"/>.</param>
  private bool IsHidden(int box, int axis, bool atMax, int near)
  {
    var at = box * Axes;
    var (u, v) = axis switch { 0 => (1, 2), 1 => (0, 2), _ => (0, 1) };
    var (minU, maxU, minV, maxV) = (_min[at + u], _max[at + u], _min[at + v], _max[at + v]);
    if (maxU - minU <= Epsilon || maxV - minV <= Epsilon) return true;

    var count = 0;
    var open = (maxU - minU) * (maxV - minV); // area not covered yet, at least
    for (var index = 0; index < near; index++)
    {
      var other = _near[index];
      if (!Covers(other, box, axis, atMax, u, v)) continue;
      var o = other * Axes;
      var (fromU, toU, fromV, toV) = (_min[o + u], _max[o + u], _min[o + v], _max[o + v]);
      if (fromU <= minU + Epsilon && toU >= maxU - Epsilon && fromV <= minV + Epsilon && toV >= maxV - Epsilon) return true;
      if (toU <= minU || fromU >= maxU || toV <= minV || fromV >= maxV) continue;
      // Grown by the reach, so that lengths that count as nothing never make the sum too small.
      open -= (MathF.Min(toU + Reach, maxU) - MathF.Max(fromU - Reach, minU)) * (MathF.Min(toV + Reach, maxV) - MathF.Max(fromV - Reach, minV));
      if ((count + 1) * RectSize > _rects.Length) Array.Resize(ref _rects, 2 * _rects.Length);
      var rect = count++ * RectSize;
      (_rects[rect], _rects[rect + 1], _rects[rect + 2], _rects[rect + 3]) = (fromU, toU, fromV, toV);
    }
    // Most sides end here: what covers them is too small, however it lies.
    return count > 1 && open <= 0 && IsCoveredTogether(count, minU, maxU, minV, maxV);
  }

  /// <summary>Whether another box covers the spots of a side it lies at: beyond its plane, or as the owner of a shared plane.</summary>
  private bool Covers(int other, int box, int axis, bool atMax, int u, int v)
  {
    if (_roles[other] == EnCoverRole.SeeThrough && _roles[box] != EnCoverRole.SeeThrough) return false;
    var (at, o) = (box * Axes + axis, other * Axes + axis);
    if (atMax)
    {
      var plane = _max[at];
      if (_max[o] > plane + Epsilon) return _min[o] <= plane + Epsilon;
      return _max[o] >= plane - Epsilon && ComesFirst(other, box, u, v);
    }
    else
    {
      var plane = _min[at];
      if (_min[o] < plane - Epsilon) return _max[o] >= plane - Epsilon;
      return _min[o] <= plane + Epsilon && ComesFirst(other, box, u, v);
    }
  }

  /// <summary>Whether the spots that two boxes' sides share on one plane belong to the first box. Never both ways.</summary>
  private bool ComesFirst(int first, int second, int u, int v)
  {
    if (_roles[first] == EnCoverRole.Mass) return false;
    var (isFrame, isOtherFrame) = (_roles[first] == EnCoverRole.Frame, _roles[second] == EnCoverRole.Frame);
    if (isFrame != isOtherFrame) return isFrame;
    var (area, otherArea) = (Area(first, u, v), Area(second, u, v));
    if (area != otherArea) return area > otherArea;
    var order = CompareCorners(_min, first, second);
    if (order == 0) order = CompareCorners(_max, first, second);
    if (order == 0) order = CompareFinishes(_finishes[first], _finishes[second]);
    if (order == 0) order = first.CompareTo(second);
    return order < 0;
  }

  /// <summary>Area of a box's sides between two in-plane axes, m².</summary>
  private float Area(int box, int u, int v)
  {
    var at = box * Axes;
    return (_max[at + u] - _min[at + u]) * (_max[at + v] - _min[at + v]);
  }

  /// <summary>Order of two boxes' corners: by X, then Y, then Z.</summary>
  private static int CompareCorners(float[] corners, int first, int second)
  {
    for (var axis = 0; axis < Axes; axis++)
    {
      var order = corners[first * Axes + axis].CompareTo(corners[second * Axes + axis]);
      if (order != 0) return order;
    }
    return 0;
  }

  /// <summary>Order of finishes: by X, then Y, then Z.</summary>
  private static int CompareFinishes(LilPieceMaterials first, LilPieceMaterials second) =>
    first.M0 != second.M0 ? first.M0.CompareTo(second.M0) : first.M1 != second.M1 ? first.M1.CompareTo(second.M1) : first.M2.CompareTo(second.M2);

  /// <summary>
  /// Whether the collected rectangles cover a side together: it is divided along their edges, and the middle of every
  /// square must lie in one of them.
  /// </summary>
  private bool IsCoveredTogether(int count, float minU, float maxU, float minV, float maxV)
  {
    var sizeU = Breakpoints(ref _breaksU, count, 0, minU, maxU);
    var sizeV = Breakpoints(ref _breaksV, count, 2, minV, maxV);
    for (var j = 1; j < sizeV; j++)
    for (var i = 1; i < sizeU; i++)
    {
      var (u, v) = ((_breaksU[i - 1] + _breaksU[i]) / 2, (_breaksV[j - 1] + _breaksV[j]) / 2);
      var isCovered = false;
      for (var rect = 0; rect < count * RectSize && !isCovered; rect += RectSize)
        isCovered = u >= _rects[rect] && u <= _rects[rect + 1] && v >= _rects[rect + 2] && v <= _rects[rect + 3];
      if (!isCovered) return false;
    }
    return true;
  }

  /// <summary>
  /// The ends of a side along an in-plane axis and the rectangles' edges between them, ascending; an edge that follows
  /// the one before by a length that counts as nothing is left out.
  /// </summary>
  /// <param name="breaks">Receives them; grown when too small.</param>
  /// <param name="count">Number of rectangles.</param>
  /// <param name="offset">Offset of the axis's minimum in a rectangle; the maximum follows.</param>
  /// <param name="min">Minimum of the side.</param>
  /// <param name="max">Maximum of the side.</param>
  /// <returns>Their number.</returns>
  private int Breakpoints(ref float[] breaks, int count, int offset, float min, float max)
  {
    if (breaks.Length < 2 * count + 2) breaks = new float[2 * (2 * count + 2)];
    var size = 0;
    breaks[size++] = min;
    for (var rect = 0; rect < count; rect++)
    for (var end = 0; end < 2; end++)
    {
      var value = _rects[rect * RectSize + offset + end];
      if (value > min + Epsilon && value < max - Epsilon) breaks[size++] = value;
    }
    breaks[size++] = max;
    Array.Sort(breaks, 0, size);
    var kept = 1;
    for (var index = 1; index < size; index++)
      if (breaks[index] - breaks[kept - 1] > Epsilon) breaks[kept++] = breaks[index];
    return kept;
  }

  #endregion
}
