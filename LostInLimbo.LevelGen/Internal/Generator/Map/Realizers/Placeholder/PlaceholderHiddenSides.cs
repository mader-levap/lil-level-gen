using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;

/// <summary>
/// The last step of placeholder realization: brings <see cref="LilPiece.HiddenSides"/> of panels and fillers up to date.
/// Create one before pieces are deleted, report the changed chunks and every deleted piece, then call
/// <see cref="Update(int)"/> when all new pieces are there.
/// </summary>
/// <remarks>
/// <para>
/// A side also depends on boxes beside it whose own source didn't change, so more pieces are looked at than were redone:
/// all whose box touches a chunk that was edited (solid cells cover too) or that a deleted or added box reaches. That goes by
/// the chunks boxes reach, not by the chunk of their position: a strip along a high window reaches several.
/// </para>
/// <para>
/// Only values that change are written, so the chunk of a piece that stays as it was isn't stamped. The result depends on
/// the pieces alone, not on their order, so it is the same as after a full realization. Solid cells cover what lies against or
/// inside them. No randomness.
/// </para>
/// </remarks>
internal sealed class PlaceholderHiddenSides
{
  /// <summary>How far around a box its neighbours may lie and still touch it, cells.</summary>
  private const int Neighbour = 1;

  /// <summary>Editor of the map.</summary>
  private readonly LevelMapEditor _editor;

  /// <summary>Boxes of the pieces.</summary>
  private PlaceholderPieceBoxes _boxes;

  /// <summary>Spaces with changes, by id.</summary>
  private readonly Dictionary<int, SpaceWork> _spaces = new();

  /// <summary>Create for a map.</summary>
  /// <param name="editor">Editor of the map.</param>
  public PlaceholderHiddenSides(LevelMapEditor editor)
  {
    _editor = editor;
    _boxes = new PlaceholderPieceBoxes(editor);
  }

  /// <summary>Report the chunks of a live space changed since the last realization.</summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="chunks">Keys of the chunks.</param>
  public void AddChanged(int spaceId, IReadOnlyList<LilPoint> chunks)
  {
    var changed = WorkOf(spaceId).Changed;
    foreach (var key in chunks) changed.Add(key);
  }

  /// <summary>Report a piece that was added or is about to be deleted, after the changed chunks.</summary>
  /// <param name="piece">The piece; its source may be gone.</param>
  public void AddChanged(LilPiece piece)
  {
    var shape = _boxes.ShapeOf(piece);
    // Only spaces with changed chunks have pieces worth looking at; others are removed.
    if (shape == EnPieceShape.None || !_spaces.TryGetValue(piece.SpaceId, out var work)) return;
    work.Changed.Add(ChunkRange.Of(piece, shape, 0));
  }

  /// <summary>Find and write the hidden sides of every piece the changes may affect.</summary>
  /// <param name="firstNew">Index of the first piece added after the deletions; all from there on are new.</param>
  public void Update(int firstNew)
  {
    // Again, since adding pieces may have interned new keys.
    _boxes = new PlaceholderPieceBoxes(_editor);
    var pieces = _editor.Map.Pieces;
    for (var index = firstNew; index < pieces.Count; index++) AddChanged(pieces[index]);
    for (var index = 0; index < pieces.Count; index++)
    {
      if (!_spaces.TryGetValue(pieces[index].SpaceId, out var work)) continue;
      var shape = _boxes.ShapeOf(pieces[index]);
      if (shape == EnPieceShape.None) continue;
      // A frame covers but is never asked for: the consumer draws it its own way.
      var isAsked = shape != EnPieceShape.Opening && work.Changed.Reaches(ChunkRange.Of(pieces[index], shape, Neighbour));
      (isAsked ? work.Asked : work.Others).Add((index, shape));
    }
    foreach (var space in _editor.Map.Spaces)
      if (_spaces.TryGetValue(space.Id, out var work) && work.Asked.Count > 0) Update(space, work);
  }

  /// <summary>Find and write the hidden sides of the asked pieces of one space.</summary>
  private void Update(LilSpace space, SpaceWork work)
  {
    var pieces = _editor.Map.Pieces;
    var faces = space.CreateAccessor();
    var sides = new HiddenSides(work.Asked.Count + work.Others.Count);
    var needed = new ChunkSet();
    var asked = new int[work.Asked.Count];
    for (var at = 0; at < asked.Length; at++)
    {
      var (index, shape) = work.Asked[at];
      needed.Add(ChunkRange.Of(pieces[index], shape, Neighbour));
      asked[at] = _boxes.Add(sides, ref faces, pieces[index], shape);
    }
    foreach (var (index, shape) in work.Others)
    {
      if (!needed.Reaches(ChunkRange.Of(pieces[index], shape, 0))) continue;
      if (shape == EnPieceShape.Opening) _boxes.AddFrame(sides, ref faces, pieces[index]);
      else _boxes.Add(sides, ref faces, pieces[index], shape);
    }
    foreach (var key in needed.Keys)
      if (space.Geometry.TryGet(key, out var chunk)) AddMass(sides, chunk);

    for (var at = 0; at < asked.Length; at++)
    {
      var (index, shape) = work.Asked[at];
      var hidden = asked[at] < 0 ? EnPieceSides.None : PlaceholderPieceBoxes.ToLocal(sides.Of(asked[at]), pieces[index], shape);
      _editor.SetPieceHiddenSides(index, hidden);
    }
  }

  /// <summary>Add the solid cells of a chunk, one box per run along X.</summary>
  private static void AddMass(HiddenSides sides, LilGeometryChunk chunk)
  {
    var cells = chunk.Cells;
    for (var row = 0; row < cells.Length; row += ChunkAddressing.ChunkSizeX)
    {
      for (var x = 0; x < ChunkAddressing.ChunkSizeX; x++)
      {
        if (cells[row + x].Fill != EnCellFill.Solid) continue;
        var from = x;
        while (x + 1 < ChunkAddressing.ChunkSizeX && cells[row + x + 1].Fill == EnCellFill.Solid) x++;
        var min = ChunkAddressing.CellAt(chunk.Origin, row + from);
        sides.Add(new Vector3(min.X, min.Y, min.Z), new Vector3(min.X + x - from + 1, min.Y + 1, min.Z + 1), EnCoverRole.Mass);
      }
    }
  }

  /// <summary>The work of a space.</summary>
  private SpaceWork WorkOf(int spaceId)
  {
    if (!_spaces.TryGetValue(spaceId, out var work)) _spaces.Add(spaceId, work = new SpaceWork());
    return work;
  }

  /// <summary>What to look at in one space.</summary>
  private sealed class SpaceWork
  {
    /// <summary>Chunks in which something that covers may have changed.</summary>
    public ChunkSet Changed { get; } = new();

    /// <summary>Pieces whose sides must be found, by index.</summary>
    public List<(int Index, EnPieceShape Shape)> Asked { get; } = new();

    /// <summary>The space's other pieces with boxes, by index.</summary>
    public List<(int Index, EnPieceShape Shape)> Others { get; } = new();
  }

  /// <summary>A box of chunk keys, both ends inclusive.</summary>
  private readonly record struct ChunkRange(LilPoint Min, LilPoint Max)
  {
    /// <summary>The chunks a piece's boxes may reach.</summary>
    /// <param name="piece">The piece.</param>
    /// <param name="shape">Its shape.</param>
    /// <param name="grow">Cells to add on every side.</param>
    public static ChunkRange Of(LilPiece piece, EnPieceShape shape, int grow)
    {
      var (min, max) = PlaceholderPieceBoxes.Around(piece, shape);
      return new ChunkRange(KeyOf(min, -grow), KeyOf(max, grow));
    }

    /// <summary>The chunk of the cell some cells away from a point's on every axis.</summary>
    private static LilPoint KeyOf(Vector3 point, int by) => ChunkAddressing.ChunkKeyOf(
      new LilPoint((int)MathF.Floor(point.X) + by, (int)MathF.Floor(point.Y) + by, (int)MathF.Floor(point.Z) + by));
  }

  /// <summary>A set of chunk keys that remembers the last hit: neighbouring pieces mostly ask for the same chunk.</summary>
  private sealed class ChunkSet
  {
    /// <summary>The keys. Their order must not matter to whoever walks them.</summary>
    public HashSet<LilPoint> Keys { get; } = new();

    /// <summary>The last range found or added; empty when null.</summary>
    private ChunkRange? _last;

    /// <summary>Add a key.</summary>
    public void Add(LilPoint key) => Keys.Add(key);

    /// <summary>Add every key of a range.</summary>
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
}
