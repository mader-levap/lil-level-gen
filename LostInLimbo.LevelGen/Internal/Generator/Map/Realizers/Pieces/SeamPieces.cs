using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Seams: strips on the edges where a floor, ceiling or wall goes on in another look, such as a hall's floor meeting a
/// bathroom's tiles. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// Each side of a plane counts by itself. Two faces that share an edge get a seam on a side when their materials or panels
/// differ there; looks drawn for a panel don't count, as they may differ from piece to piece. The faces must be walls or slabs
/// one can't see through, with surfaces at the same height (a step already divides them), and open cells before both.
/// Nothing may stand on the edge on that side: a wall there covers it, and so does an opening's frame, but not a plain hole,
/// nor a door without a threshold: the floors meet below it, whether its clear area starts on them or a little above.
/// </para>
/// <para>
/// A face with an opening counts where wall fill reaches the edge. The asset is the one the dominant of the two dressing paths
/// names for that kind of surface; when it names none, there is no seam.
/// </para>
/// <para>
/// Within one zone, materials of a kind that its look lists (<see cref="Data.Theme.Themes.ThmSeamDefaults.Seamless"/>), such as two
/// kinds of tiles, meet without a seam when their panels are the same. Where two zones meet there is one, whatever the materials.
/// </para>
/// <para>
/// A threshold that continues the floors on both sides of a door (<see cref="AssetRules.ContinuesFloors"/>) has the floors' seam
/// across it, in the middle of the wall. One with a material of its own divides them itself.
/// </para>
/// <para>
/// A seam depends on the cells on both sides of its two faces and on all that the openings around its edge depend on. That
/// box is its source, and it is added exactly when the box touches a dirty chunk, so when an old one was removed.
/// </para>
/// </remarks>
internal sealed class SeamPieces
{
  /// <summary>The axes, in order.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public SeamPieces(PieceContext context) => _context = context;

  /// <summary>
  /// Add the seams that depend on a dirty chunk: per space those away from openings, by chunk and face; then those around
  /// each opening and on its threshold, by id.
  /// </summary>
  public void Add()
  {
    foreach (var space in _context.Map.Spaces)
      if (_context.Dirty.TryGet(space.Id, out var chunks)) AddBetweenFaces(space, chunks);
    foreach (var opening in _context.Map.Openings)
    {
      if (opening.Removed || !_context.Dirty.HasAny(opening.SpaceId)) continue;
      AddAround(opening);
      if (OpeningPieces.IsDirty(_context.Dirty, opening)) AddOnThreshold(opening);
    }
  }

  #region Edges

  /// <summary>
  /// Add the seams of edges with no opening around them. An edge belongs to the cell after it along both other axes, which may be
  /// one past a dirty chunk.
  /// </summary>
  private void AddBetweenFaces(LilSpace space, DirtySet dirty)
  {
    var keys = new HashSet<LilPoint>();
    foreach (var key in dirty.Ordered)
      for (var dz = 0; dz <= 1; dz++)
      for (var dy = 0; dy <= 1; dy++)
      for (var dx = 0; dx <= 1; dx++)
        keys.Add(new LilPoint(key.X + dx, key.Y + dy, key.Z + dz));
    var ordered = new List<LilPoint>(keys);
    ordered.Sort(ChunkAddressing.KeyComparer);

    var accessor = space.CreateAccessor();
    foreach (var key in ordered)
    {
      if (!space.Geometry.TryGet(key, out var chunk)) continue;
      var isDirty = dirty.Lookup.Contains(key);
      for (var index = 0; index < chunk.Faces.Length; index++)
      {
        var second = chunk.Faces[index];
        if (second.BoundaryType == 0 || second.Opening != 0) continue;
        var at = chunk.FaceRefAt(index);
        foreach (var across in Axes)
        {
          if (across == at.Axis) continue;
          var first = accessor.GetFace(at with { Cell = at.Cell.Move(across, -1) });
          if (first.BoundaryType == 0 || first.Opening != 0 || first == second && HasSameCells(ref accessor, at, across)) continue;
          var edge = new SeamEdge(at.Cell, PanelOutline.Third(at.Axis, across), at.Axis);
          if (accessor.GetFace(edge.Standing(EnFaceSide.A)).Opening != 0 || accessor.GetFace(edge.Standing(EnFaceSide.B)).Opening != 0) continue;
          if (isDirty || _context.Dirty.Touches(space.Id, edge.Cells)) AddOn(space.Id, ref accessor, edge, edge.Cells);
        }
      }
    }
  }

  /// <summary>Whether the cells on each side of two neighboring faces have the same owner and are both solid or not.</summary>
  private static bool HasSameCells(ref SpaceAccessor cells, LilFaceRef second, EnDimension across)
  {
    foreach (var side in Sides)
    {
      var after = second.GetCell(side);
      var before = after.Move(across, -1);
      if (cells.GetOwner(before) != cells.GetOwner(after) || IsSolid(ref cells, before) != IsSolid(ref cells, after)) return false;
    }
    return true;
  }

  /// <summary>
  /// Add the seams of the grid edges of an opening's rect, in its own plane and in those across it. An edge with several openings
  /// around it is left to the one with the lowest id.
  /// </summary>
  private void AddAround(LilOpening opening)
  {
    var (rect, accessor) = (opening.Rect, _context.Map.Spaces[opening.SpaceId - 1].CreateAccessor());
    var (u, v) = (rect.Axis.GetU(), rect.Axis.GetV());
    for (var row = rect.MinV; row <= rect.MaxV; row++)
    for (var column = rect.MinU; column <= rect.MaxU; column++)
    {
      var start = FaceAddressing.ToPoint(rect.Axis, rect.Plane, column, row);
      if (column < rect.MaxU) AddBoth(ref accessor, u, v);
      if (row < rect.MaxV) AddBoth(ref accessor, v, u);

      void AddBoth(ref SpaceAccessor faces, EnDimension along, EnDimension other)
      {
        AddNear(opening, ref faces, new SeamEdge(start, along, rect.Axis));
        AddNear(opening, ref faces, new SeamEdge(start, along, other));
      }
    }
  }

  /// <summary>Add the seams of an edge next to an opening, when the opening has the lowest id of those there.</summary>
  private void AddNear(LilOpening opening, ref SpaceAccessor faces, SeamEdge edge)
  {
    if (faces.GetFace(edge.First).BoundaryType == 0 || faces.GetFace(edge.Second).BoundaryType == 0) return;
    var cells = edge.Cells;
    foreach (var at in new[] { edge.First, edge.Second, edge.Standing(EnFaceSide.A), edge.Standing(EnFaceSide.B) })
    {
      if (OpeningOf(faces.GetFace(at)) is not { } other) continue;
      if (other.Id < opening.Id) return;
      cells = Union(cells, DoorFloors.DependencyCells(other.Rect));
    }
    if (_context.Dirty.Touches(opening.SpaceId, cells)) AddOn(opening.SpaceId, ref faces, edge, cells);
  }

  #endregion

  #region Seams on thresholds

  /// <summary>
  /// Add the seams across a threshold that continues two floors of different material: the same as between the floors where no
  /// door stands, but on top of the threshold. One per column of the opening that the threshold reaches into.
  /// </summary>
  private void AddOnThreshold(LilOpening opening)
  {
    var layout = _context.LayoutOf(opening);
    if (layout.Threshold is not { } gap || layout.ThresholdAsset?.Asset is not { } threshold || !AssetRules.ContinuesFloors(threshold)) return;
    var (a, b) = (FloorLook.Of(_context, opening, EnFaceSide.A), FloorLook.Of(_context, opening, EnFaceSide.B));
    if (a.Area is null || b.Area is null || a.Material == 0 || b.Material == 0 || a.Material == b.Material) return;
    var area = ThemeBorders.DominantSide(a.Area.Path, b.Area.Path) == EnFaceSide.B ? b.Area : a.Area;
    if (area.Look.SeamOf(EnDimension.Z, EnFaceSide.B) is not { } asset || IsSeamless(a.Area, a.Material, b.Area, b.Material)) return;

    var rect = opening.Rect;
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      if (MathF.Min(gap.MaxU, column + 1) - MathF.Max(gap.MinU, column) < MapTolerances.PositionEpsilon) continue;
      var edge = new SeamEdge(FaceAddressing.ToPoint(rect.Axis, rect.Plane, column, rect.MinV), rect.Axis.GetU(), EnDimension.Z);
      AddSeam(opening.SpaceId, edge, EnFaceSide.B, gap.MaxV - rect.MinV, asset, area, a.Material, b.Material, DoorFloors.DependencyCells(rect));
    }
  }

  #endregion

  #region Seams of an edge

  /// <summary>Both sides of a plane.</summary>
  private static readonly EnFaceSide[] Sides = [EnFaceSide.A, EnFaceSide.B];

  /// <summary>Add the seams of an edge on both sides of its plane.</summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="edge">The edge; both its faces have a boundary.</param>
  /// <param name="cells">Cells the seams depend on.</param>
  private void AddOn(int spaceId, ref SpaceAccessor faces, SeamEdge edge, LilBox cells)
  {
    var (first, second) = (faces.GetFace(edge.First), faces.GetFace(edge.Second));
    var (type, other) = (_context.Map.BoundaryTypes[first.BoundaryType], _context.Map.BoundaryTypes[second.BoundaryType]);
    if (!IsSurface(type) || !IsSurface(other) || type.Kind != other.Kind) return;
    if (MathF.Abs(type.Thickness - other.Thickness) / 2 > MapTolerances.PositionEpsilon) return;
    if (first.Opening != 0 || second.Opening != 0)
    {
      if (first.Opening == second.Opening || !ReachesEdge(first, edge, isFirst: true) || !ReachesEdge(second, edge, isFirst: false)) return;
    }

    var looks = _context.FacesOf(spaceId);
    var (aroundFirst, aroundSecond) = (looks.Around(edge.First), looks.Around(edge.Second));
    foreach (var side in Sides)
    {
      if (aroundFirst.IsSolid(side) || aroundSecond.IsSolid(side) || IsCovered(ref faces, edge, side)) continue;
      var (a, b) = (looks.Side(aroundFirst, first, side), looks.Side(aroundSecond, second, side));
      if (a.Material == b.Material && a.Panels.IsSameAs(b.Panels)) continue;
      var area = ThemeBorders.DominantSide(a.Area?.Path, b.Area?.Path) == EnFaceSide.B ? b.Area : a.Area;
      if (area?.Look.SeamOf(edge.Normal, side) is not { } asset || a.Panels.IsSameAs(b.Panels) && IsSeamless(a.Area, a.Material, b.Area, b.Material)) continue;
      AddSeam(spaceId, edge, side, type.Thickness / 2, asset, area, a.Material, b.Material, cells);
    }
  }

  /// <summary>Whether two different materials meet without a seam: in one zone, and of a kind that its look lists.</summary>
  private bool IsSeamless(AreaLook? first, ushort firstMaterial, AreaLook? second, ushort secondMaterial)
  {
    if (first is null || second is null || first.Path.Path != second.Path.Path || first.Look.Seamless.Count == 0) return false;
    var (tags, others) = (_context.Assets.TagsOf(firstMaterial), _context.Assets.TagsOf(secondMaterial));
    foreach (var tag in first.Look.Seamless)
      if (tags.Contains(tag) && others.Contains(tag)) return true;
    return false;
  }

  /// <summary>Add one seam.</summary>
  private void AddSeam(int spaceId, SeamEdge edge, EnFaceSide side, float half, PieceAsset asset, AreaLook area, ushort first, ushort second, LilBox cells)
  {
    var isFitting = asset.Asset?.Kind == EnThmAssetKind.Seam;
    var used = isFitting ? asset : _context.Assets.Missing;
    var position = edge.PositionAt(side, half);
    var materials = edge.IsFirstAtMinusZ(side) ? new LilPieceMaterials(first, second, 0) : new LilPieceMaterials(second, first, 0);
    var look = _context.LookOf(used, area.Leaf, PieceContext.SourceOf(spaceId, position, 0));
    // What stands in for a missing asset is a unit box.
    var scale = isFitting ? Vector3.One : new Vector3(1f, PieceContext.MinDepth, PieceContext.MinDepth);
    _context.Add(new PieceData(used.KeyId, look, position, PanelFrame.EdgeRotation(edge.Along, edge.Normal, side), scale, materials), spaceId,
      new LilPieceSource(EnPieceSource.Cells, WithinLimits(cells), null, 0));
  }

  /// <summary>Whether a boundary has surfaces that seams may join: a wall or slab one can't see through.</summary>
  /// <param name="type">The boundary type.</param>
  /// <returns>True when they may.</returns>
  public static bool IsSurface(LilBoundaryType type) =>
    type.Kind is EnBoundaryKind.Wall or EnBoundaryKind.Slab && (type.Flags & EnBoundaryFlags.BlocksSight) != 0;

  /// <summary>Whether a face shows its surface at the edge: always without an opening, otherwise when wall fill reaches the edge.</summary>
  private bool ReachesEdge(LilFace face, SeamEdge edge, bool isFirst)
  {
    if (face.Opening == 0) return true;
    if (OpeningOf(face) is not { } opening || OpeningTrims.IsHole(opening)) return false;
    var (rect, outline) = (opening.Rect, _context.LayoutOf(opening).Outline);
    var at = edge.Start.Get(edge.Across);
    var isAlongU = edge.Across == rect.Axis.GetU();
    var margin = isFirst
      ? isAlongU ? rect.MaxU - outline.MaxU : rect.MaxV - outline.MaxV
      : isAlongU ? outline.MinU - rect.MinU : outline.MinV - rect.MinV;
    var border = isFirst ? isAlongU ? rect.MaxU : rect.MaxV : isAlongU ? rect.MinU : rect.MinV;
    return at == border && margin >= MapTolerances.PositionEpsilon;
  }

  /// <summary>
  /// Whether something stands on an edge on a side: a boundary with a thickness, unless its opening is a plain hole or a door on
  /// this floor without a threshold.
  /// </summary>
  private bool IsCovered(ref SpaceAccessor faces, SeamEdge edge, EnFaceSide side)
  {
    var standing = faces.GetFace(edge.Standing(side));
    if (NotchFillers.PanelHalf(_context.Map, standing) < MapTolerances.PositionEpsilon) return false;
    if (edge.Normal != EnDimension.Z || side != EnFaceSide.B || OpeningOf(standing) is not { } opening) return true;
    return edge.Start.Z != opening.Rect.MinV || _context.LayoutOf(opening) is not { IsFrameless: true, Threshold: null };
  }

  #endregion

  #region Helpers

  /// <summary>The live opening of a face; null for none.</summary>
  private LilOpening? OpeningOf(LilFace face)
  {
    var openings = _context.Map.Openings;
    return face.Opening > 0 && face.Opening <= openings.Count && !openings[face.Opening - 1].Removed ? openings[face.Opening - 1] : null;
  }

  /// <summary>Whether a cell is solid.</summary>
  private static bool IsSolid(ref SpaceAccessor cells, LilPoint cell) => cells.GetCell(cell).Fill == EnCellFill.Solid;

  /// <summary>The smallest box that holds two boxes.</summary>
  private static LilBox Union(LilBox a, LilBox b)
  {
    var min = new LilPoint(Math.Min(a.Min.X, b.Min.X), Math.Min(a.Min.Y, b.Min.Y), Math.Min(a.Min.Z, b.Min.Z));
    var max = new LilPoint(Math.Max(a.Max.X, b.Max.X), Math.Max(a.Max.Y, b.Max.Y), Math.Max(a.Max.Z, b.Max.Z));
    return new LilBox(min, new LilPoint(max.X - min.X, max.Y - min.Y, max.Z - min.Z));
  }

  /// <summary>A box cut to the coordinate limits, beyond which no cell can change: a face on the outermost plane has none behind it.</summary>
  private static LilBox WithinLimits(LilBox box)
  {
    static int Low(int value) => Math.Max(value, CoordinateLimits.MinCell);
    static int High(int value) => Math.Min(value, CoordinateLimits.MaxCell + 1);
    var (min, max) = (new LilPoint(Low(box.Min.X), Low(box.Min.Y), Low(box.Min.Z)), new LilPoint(High(box.Max.X), High(box.Max.Y), High(box.Max.Z)));
    return new LilBox(min, new LilPoint(max.X - min.X, max.Y - min.Y, max.Z - min.Z));
  }

  #endregion
}
