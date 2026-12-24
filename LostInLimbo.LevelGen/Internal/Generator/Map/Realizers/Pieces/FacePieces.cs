using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Pieces of walls, slabs and railings without an opening, and of the bare surfaces of solid cells. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// A face whose sides get the same two-sided panel in the same look is one piece, scaled in depth to the boundary's
/// thickness; otherwise each side gets its half panel on its own surface. A see-through face is always one piece. A face
/// between two solid cells has none, and one with no theme on either side a stand-in for a missing asset.
/// </para>
/// <para>
/// A face without a boundary between a solid and an open cell gets the default panel for solid mass, on the grid plane
/// and facing the open cell.
/// </para>
/// </remarks>
internal sealed class FacePieces
{
  /// <summary>The axes of the faces of a cell, in order.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>The space being realized.</summary>
  private LilSpace _space = null!; // set by Add before anything reads it

  /// <summary>Looks of its faces.</summary>
  private FaceLooks _looks = null!; // set by Add before anything reads it

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public FacePieces(PieceContext context) => _context = context;

  /// <summary>Whether a face must be redone: the cell on one of its sides lies in a dirty chunk.</summary>
  /// <param name="dirty">The dirty chunks.</param>
  /// <param name="spaceId">Id of its space.</param>
  /// <param name="rect">The rect of the face.</param>
  /// <returns>True when it must.</returns>
  public static bool IsDirty(DirtyChunks dirty, int spaceId, LilFaceRect rect) =>
    dirty.Touches(spaceId, rect.GetCells(EnFaceSide.B)) || dirty.Touches(spaceId, rect.GetCells(EnFaceSide.A));

  /// <summary>
  /// Add the pieces of every face of a space with a cell in a dirty chunk on either side: per dirty chunk its own faces, then
  /// those of the next chunks along +X, +Y and +Z that touch it, unless they are dirty too.
  /// </summary>
  /// <param name="space">The space.</param>
  /// <param name="dirty">Its dirty chunks.</param>
  public void Add(LilSpace space, DirtySet dirty)
  {
    (_space, _looks) = (space, _context.FacesOf(space.Id));
    foreach (var key in dirty.Ordered)
    {
      AddChunk(key);
      foreach (var axis in Axes)
      {
        var next = key.Move(axis, 1);
        if (!dirty.Lookup.Contains(next)) AddFirstLayer(next, axis);
      }
    }
  }

  #region Faces of a chunk

  /// <summary>Add the pieces of all faces of a chunk.</summary>
  private void AddChunk(LilPoint key)
  {
    if (!_space.Geometry.TryGet(key, out var chunk))
    {
      // Nothing is in it, but solid cells before it may show their surface here.
      foreach (var axis in Axes) AddFirstLayer(key, axis);
      return;
    }
    var before = new LilGeometryChunk?[Axes.Length];
    foreach (var axis in Axes) before[(int)axis] = _space.Geometry.TryGet(key.Move(axis, -1), out var found) ? found : null;
    for (var cell = 0; cell < ChunkAddressing.CellsPerChunk; cell++)
    {
      foreach (var axis in Axes)
      {
        var index = LilGeometryChunk.FaceIndex(cell, axis);
        var face = chunk.Faces[index];
        if (face.BoundaryType != 0)
        {
          if (face.Opening == 0) AddPanels(chunk.FaceRefAt(index), face);
          continue;
        }
        var isBeforeSolid = IsSolidBefore(chunk, before[(int)axis], cell, axis);
        if (isBeforeSolid != (chunk.Cells[cell].Fill == EnCellFill.Solid)) AddMass(chunk.FaceRefAt(index), face);
      }
    }
  }

  /// <summary>Add the pieces of a chunk's faces across an axis that touch the chunk before it along that axis.</summary>
  private void AddFirstLayer(LilPoint key, EnDimension axis)
  {
    var hasChunk = _space.Geometry.TryGet(key, out var chunk);
    var hasBefore = _space.Geometry.TryGet(key.Move(axis, -1), out var before);
    if (!hasChunk && !hasBefore) return;
    var origin = ChunkAddressing.OriginOf(key);
    for (var cell = 0; cell < ChunkAddressing.CellsPerChunk; cell++)
    {
      var at = new LilFaceRef(ChunkAddressing.CellAt(origin, cell), axis);
      if (LocalOf(at.Cell, origin, axis) != 0) continue;
      var face = hasChunk ? chunk!.Faces[LilGeometryChunk.FaceIndex(cell, axis)] : default;
      if (face.BoundaryType != 0)
      {
        if (face.Opening == 0) AddPanels(at, face);
        continue;
      }
      var isBeforeSolid = hasBefore && before!.Cells[ChunkAddressing.LocalIndex(at.Cell.Move(axis, -1))].Fill == EnCellFill.Solid;
      if (isBeforeSolid != (hasChunk && chunk!.Cells[cell].Fill == EnCellFill.Solid)) AddMass(at, face);
    }
  }

  /// <summary>Whether the cell before one of a chunk's cells along an axis is solid.</summary>
  private static bool IsSolidBefore(LilGeometryChunk chunk, LilGeometryChunk? before, int cell, EnDimension axis)
  {
    var (stride, size) = axis switch
    {
      EnDimension.X => (1, ChunkAddressing.ChunkSizeX),
      EnDimension.Y => (ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY),
      _ => (ChunkAddressing.ChunkSizeX * ChunkAddressing.ChunkSizeY, ChunkAddressing.ChunkSizeZ),
    };
    return cell / stride % size != 0
      ? chunk.Cells[cell - stride].Fill == EnCellFill.Solid
      : before is not null && before.Cells[cell + (size - 1) * stride].Fill == EnCellFill.Solid;
  }

  /// <summary>Coordinate of a cell inside its chunk along an axis.</summary>
  private static int LocalOf(LilPoint cell, LilPoint origin, EnDimension axis) => cell.Get(axis) - origin.Get(axis);

  #endregion

  #region Pieces of a face

  /// <summary>Add the panel or half panels of a face with a boundary.</summary>
  private void AddPanels(LilFaceRef at, LilFace face)
  {
    var around = _looks.Around(at);
    if (around is { IsSolidA: true, IsSolidB: true }) return;
    var type = _context.Map.BoundaryTypes[face.BoundaryType];
    var rect = LilFaceRect.FromFace(at);
    if (around.DominantSide(face) is not { } dominant)
    {
      AddWhole(rect, type, null, 0, face.FinishA, face.FinishB);
      return;
    }

    var (a, b) = (_looks.Side(around, face, EnFaceSide.A), _looks.Side(around, face, EnFaceSide.B));
    if ((type.Flags & EnBoundaryFlags.BlocksSight) == 0)
    {
      AddWhole(rect, type, a.Panels.TwoSided, a.Panels.TwoSided is { } panel ? LookOf(at, dominant, panel, a) : 0, a.Material, b.Material);
      return;
    }
    if (a.Panels.TwoSided is { } both && ReferenceEquals(both, b.Panels.TwoSided))
    {
      var isPerPiece = both.Asset?.VariantScope == EnVariantScope.Piece;
      var look = LookOf(at, dominant, both, dominant == EnFaceSide.A ? a : b);
      // Sides of different areas may wear differently. Without half panels to show that, the dominant side decides.
      if (isPerPiece || a.Panels.Half is null || b.Panels.Half is null || LookOf(at, dominant, both, a) == LookOf(at, dominant, both, b))
      {
        AddWhole(rect, type, both, look, a.Material, b.Material);
        return;
      }
    }
    if (around.BuriedSide != EnFaceSide.A) AddHalf(rect, at, type, EnFaceSide.A, a);
    if (around.BuriedSide != EnFaceSide.B) AddHalf(rect, at, type, EnFaceSide.B, b);
  }

  /// <summary>Look of a two-sided panel as the area behind one side draws it.</summary>
  private int LookOf(LilFaceRef at, EnFaceSide dominant, PieceAsset panel, SideLook side) =>
    _context.LookOf(panel, side.Scope, PieceContext.SourceOf(_space.Id, at, dominant));

  /// <summary>Add one piece for both sides; without a panel, what stands in for a missing one.</summary>
  private void AddWhole(LilFaceRect rect, LilBoundaryType type, PieceAsset? panel, int look, ushort finishA, ushort finishB)
  {
    // The first material belongs to the model's −Y side.
    var materials = PanelFrame.FrontOf(rect.Axis, false) == EnFaceSide.B
      ? new LilPieceMaterials(finishA, finishB, 0)
      : new LilPieceMaterials(finishB, finishA, 0);
    var scale = new Vector3(1f, MathF.Max(type.Thickness, PieceContext.MinDepth), 1f);
    _context.Add(new PieceData((panel ?? _context.Assets.Missing).KeyId, look, PanelFrame.Corner(rect.Axis, false, rect.Plane, PlaneSpan.Of(rect)),
      PanelFrame.Rotation(rect.Axis), scale, materials), _space.Id, SourceOf(rect));
  }

  /// <summary>Add the half panel of one side.</summary>
  private void AddHalf(LilFaceRect rect, LilFaceRef at, LilBoundaryType type, EnFaceSide side, SideLook look) =>
    _context.Add(_context.HalfPanel(rect.Axis, side, rect.Plane + PanelFrame.SignOf(side) * type.Thickness / 2, PlaneSpan.Of(rect), look.Panels.Half,
      look.Scope, PieceContext.SourceOf(_space.Id, at, side), look.Material), _space.Id, SourceOf(rect));

  /// <summary>
  /// Add the bare surface of a solid cell: from the solid cell's area, or the open one's when that has no theme. The face's finish
  /// comes before the solid cell's material.
  /// </summary>
  private void AddMass(LilFaceRef at, LilFace face)
  {
    var around = _looks.Around(at);
    if (around.BuriedSide is not { } solid) return;
    var open = solid.Opposite();
    if ((around.Of(solid) ?? around.Of(open)) is not { } area) return; // solid ground in free void
    var rect = LilFaceRect.FromFace(at);
    var material = face.GetFinish(open);
    if (material == 0) material = _space.GetCell(at.GetCell(solid)).Material;
    if (material == 0) material = area.Look.FinishOf(EnSurfaceRole.Mass);
    _context.Add(_context.HalfPanel(at.Axis, open, rect.Plane, PlaneSpan.Of(rect), area.Look.Mass, area.Leaf,
      PieceContext.SourceOf(_space.Id, at, open), material), _space.Id, SourceOf(rect));
  }

  /// <summary>The source of a face's pieces.</summary>
  private static LilPieceSource SourceOf(LilFaceRect rect) => new(EnPieceSource.Faces, null, rect, 0);

  #endregion
}
