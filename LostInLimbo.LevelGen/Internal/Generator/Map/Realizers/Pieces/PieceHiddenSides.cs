using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// The last step of realization: finds what other pieces or solid cells cover, writes <see cref="LilPiece.HiddenSides"/> of
/// panels and fillers, and keeps a strip on every rim of a panel that shows. Create one before pieces are deleted, report
/// every deleted piece, then call <see cref="Update(int)"/> when all new pieces are there.
/// </summary>
/// <remarks>
/// <para>
/// Panel models are flat, so where a wall's thickness shows (free ends, holes, roof edges, steps between two thicknesses) the
/// rim gets one strip per side of the wall: that side's fill panel and material, half the thickness wide, facing out of the
/// rim. A rim that is covered only partly gets its whole strips; a buried part does no harm. So the rims of panels are always
/// marked as hidden, and strips aren't marked at all. See-through walls without a fill panel get no strips.
/// </para>
/// <para>
/// What covers a side may change without its own source changing, so more sources are looked at than were redone: all that
/// reach a chunk that was edited (solid cells cover too) or that a deleted or added piece's source reaches.
/// </para>
/// <para>
/// Only what changes is written, so the chunk of a piece that stays as it was isn't stamped. The result depends on the pieces
/// alone, not on their order, so it is the same as after a full realization. No randomness.
/// </para>
/// </remarks>
internal sealed class PieceHiddenSides
{
  /// <summary>How far around a box its neighbors may lie and still touch it, cells.</summary>
  private const int Neighbor = 1;

  /// <summary>The local sides of a panel that are its rims.</summary>
  private const EnPieceSides Rims = EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MinZ | EnPieceSides.MaxZ;

  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Boxes of the pieces.</summary>
  private readonly PieceBoxes _boxes;

  /// <summary>Spaces with changes, by id.</summary>
  private readonly Dictionary<int, SpaceWork> _spaces = new();

  /// <summary>Strips that are no longer wanted.</summary>
  private readonly List<LilPiece> _obsolete = new();

  /// <summary>Strips to be added.</summary>
  private readonly List<(PieceData Piece, int SpaceId, LilPieceSource Source)> _missing = new();

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public PieceHiddenSides(PieceContext context)
  {
    _context = context;
    _boxes = new PieceBoxes(context);
    foreach (var space in context.Map.Spaces)
    {
      if (!context.Dirty.TryGet(space.Id, out var chunks)) continue;
      var work = new SpaceWork();
      foreach (var key in chunks.Ordered) work.Changed.Add(key);
      _spaces.Add(space.Id, work);
    }
  }

  /// <summary>Report a piece that was added or is about to be deleted.</summary>
  /// <param name="piece">The piece; its source may be gone.</param>
  public void AddChanged(LilPiece piece)
  {
    // Only spaces with changed chunks have pieces worth looking at; others are removed.
    if (_spaces.TryGetValue(piece.SpaceId, out var work) && _boxes.RangeOf(piece, 0) is { } range) work.Changed.Add(range);
  }

  /// <summary>Find and write the hidden sides and the strips of every source the changes may affect.</summary>
  /// <param name="firstNew">Index of the first piece added after the deletions; all from there on are new.</param>
  public void Update(int firstNew)
  {
    var pieces = _context.Map.Pieces;
    for (var index = firstNew; index < pieces.Count; index++) AddChanged(pieces[index]);
    for (var index = 0; index < pieces.Count; index++)
    {
      var piece = pieces[index];
      if (!_spaces.TryGetValue(piece.SpaceId, out var work)) continue;
      var shape = _boxes.ShapeOf(piece);
      if (shape == EnPieceShape.None) continue;
      var isNear = work.Changed.Reaches(_boxes.RangeOf(piece, Neighbor)!.Value); // every other shape has a range
      if (shape != EnPieceShape.RimStrip) (isNear && shape != EnPieceShape.Opening ? work.Asked : work.Others).Add((index, shape));
      else if (isNear && !work.Strips.TryAdd((piece.Source, DataOf(piece)), piece)) _obsolete.Add(piece);
    }
    foreach (var space in _context.Map.Spaces)
      if (_spaces.TryGetValue(space.Id, out var work)) Update(space, work);

    if (_obsolete.Count > 0)
    {
      var obsolete = new HashSet<LilPiece>(_obsolete, ReferenceComparer.Instance);
      _context.Editor.RemovePieces(obsolete.Contains);
    }
    foreach (var (piece, spaceId, source) in _missing) _context.Add(piece, spaceId, source);
  }

  /// <summary>Find and write the hidden sides of the asked pieces of one space, and compare the strips.</summary>
  private void Update(LilSpace space, SpaceWork work)
  {
    var pieces = _context.Map.Pieces;
    var sides = new HiddenSides(work.Asked.Count + work.Others.Count);
    var needed = new ChunkSet();
    foreach (var (index, shape) in work.Asked)
    {
      needed.Add(_boxes.RangeOf(pieces[index], Neighbor)!.Value);
      AddBox(sides, pieces[index], shape);
    }
    foreach (var (index, shape) in work.Others)
    {
      if (!needed.Reaches(_boxes.RangeOf(pieces[index], 0)!.Value)) continue;
      if (shape != EnPieceShape.Opening) AddBox(sides, pieces[index], shape);
      else _boxes.AddFrame(sides, _context.LayoutOf(_context.Map.Openings[pieces[index].Source.Id - 1]));
    }
    foreach (var key in needed.Keys)
      if (space.Geometry.TryGet(key, out var chunk)) AddMass(sides, chunk);

    // The asked pieces were added first, so their boxes have their numbers.
    for (var at = 0; at < work.Asked.Count; at++)
    {
      var (index, shape) = work.Asked[at];
      var hidden = sides.Of(at);
      if (shape != EnPieceShape.Filler)
      {
        CompareStrips(work, pieces[index], shape, hidden);
        PanelFrame.TryRead(pieces[index].Rotation, out var normal, out var isTurned);
        hidden = PanelFrame.ToLocal(hidden, normal, isTurned) | Rims;
      }
      _context.Editor.SetPieceHiddenSides(index, hidden);
    }
    _obsolete.AddRange(work.Strips.Values);
  }

  /// <summary>Add the box of a panel, half panel or filler.</summary>
  private void AddBox(HiddenSides sides, LilPiece piece, EnPieceShape shape)
  {
    var (min, max, role) = _boxes.BoxOf(piece, shape);
    sides.Add(min, max, role, piece.Materials);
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

  #region Strips

  /// <summary>Keep the strips a panel's visible rims already have and note those that are missing.</summary>
  /// <param name="work">The space's work, with the strips it has.</param>
  /// <param name="piece">The panel or half panel.</param>
  /// <param name="shape">Its shape.</param>
  /// <param name="hidden">Its hidden sides along the world axes.</param>
  private void CompareStrips(SpaceWork work, LilPiece piece, EnPieceShape shape, EnPieceSides hidden)
  {
    var rect = _boxes.RectOf(piece.Source)!.Value; // panels have one
    var (u, v) = (rect.Axis.GetU(), rect.Axis.GetV());
    var visible = ~hidden & (SidesAlong(u) | SidesAlong(v));
    if (visible == EnPieceSides.None) return;

    var (min, max, _) = _boxes.BoxOf(piece, shape);
    PanelFrame.TryRead(piece.Rotation, out _, out var isTurned);
    var front = PanelFrame.FrontOf(rect.Axis, isTurned);
    // Wall fill may span several faces, but all of one look.
    var (_, minU, minV) = PanelFrame.FromWorld(rect.Axis, min);
    var (_, maxU, maxV) = PanelFrame.FromWorld(rect.Axis, max);
    var at = rect.GetFace((int)MathF.Floor((minU + maxU) / 2), (int)MathF.Floor((minV + maxV) / 2));
    var face = _context.Map.Spaces[piece.SpaceId - 1].GetFace(at);
    var isSeeThrough = (_context.Map.BoundaryTypes[face.BoundaryType].Flags & EnBoundaryFlags.BlocksSight) == 0;
    var half = _context.Map.BoundaryTypes[face.BoundaryType].Thickness / 2;
    if (half < MapTolerances.PositionEpsilon) return;
    var looks = _context.FacesOf(piece.SpaceId);
    var around = looks.Around(at);
    foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B })
    {
      if (shape == EnPieceShape.HalfPanel && side != front) continue;
      var look = looks.Side(around, face, side);
      if (look.Panels.Fill is null && isSeeThrough) continue;
      var material = look.Material != 0 ? look.Material : looks.Side(around, face, side.Opposite()).Material;
      var depth = side == EnFaceSide.A ? (rect.Plane - half, (float)rect.Plane) : (rect.Plane, rect.Plane + half);
      foreach (var axis in new[] { u, v })
      {
        foreach (var toward in new[] { EnFaceSide.A, EnFaceSide.B })
        {
          var rim = (EnPieceSides)((toward == EnFaceSide.A ? 1 : 2) << (2 * (int)axis));
          if ((visible & rim) == 0) continue;
          (float Min, float Max) Along(EnDimension along) => along == rect.Axis ? depth : along == u ? (minU, maxU) : (minV, maxV);
          var ((fromU, toU), (fromV, toV)) = (Along(axis.GetU()), Along(axis.GetV()));
          var end = Along(axis);
          var strip = _context.HalfPanel(axis, toward, toward == EnFaceSide.A ? end.Min : end.Max, new PlaneSpan(fromU, toU, fromV, toV), look.Panels.Fill,
            look.Scope, PieceContext.SourceOf(piece.SpaceId, piece.Position, 2 * (int)rim + (int)side), material);
          if (!work.Strips.Remove((piece.Source, strip))) _missing.Add((strip, piece.SpaceId, piece.Source));
        }
      }
    }
  }

  /// <summary>Both sides along a world axis.</summary>
  private static EnPieceSides SidesAlong(EnDimension axis) => (EnPieceSides)(3 << (2 * (int)axis));

  /// <summary>What a piece is besides its space, source and marks.</summary>
  private static PieceData DataOf(LilPiece piece) =>
    new(piece.AssetKey, piece.Variant, piece.Position, piece.Rotation, piece.Scale, piece.Materials, piece.ColorSeed);

  /// <summary>Compares pieces as objects, not by their values.</summary>
  private sealed class ReferenceComparer : IEqualityComparer<LilPiece>
  {
    /// <summary>The only one.</summary>
    public static readonly ReferenceComparer Instance = new();

    /// <inheritdoc/>
    public bool Equals(LilPiece? x, LilPiece? y) => ReferenceEquals(x, y);

    /// <inheritdoc/>
    public int GetHashCode(LilPiece obj) => RuntimeHelpers.GetHashCode(obj);
  }

  #endregion

  /// <summary>What to look at in one space.</summary>
  private sealed class SpaceWork
  {
    /// <summary>Chunks in which something that covers may have changed.</summary>
    public ChunkSet Changed { get; } = new();

    /// <summary>Pieces whose sides must be found, by index.</summary>
    public List<(int Index, EnPieceShape Shape)> Asked { get; } = new();

    /// <summary>The space's other pieces with boxes, by index.</summary>
    public List<(int Index, EnPieceShape Shape)> Others { get; } = new();

    /// <summary>The strips of the asked sources that nothing has asked for yet.</summary>
    public Dictionary<(LilPieceSource Source, PieceData Piece), LilPiece> Strips { get; } = new();
  }
}
