using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>What a piece is to the search for hidden sides (see <see cref="PieceBoxes"/>).</summary>
internal enum EnPieceShape : byte
{
  /// <summary>Nothing that covers or can be covered: a feature, an entity, a part of an opening, a seam, a stand-in for a missing asset.</summary>
  None = 0,

  /// <summary>Both sides of a wall or slab: its face by the boundary's thickness.</summary>
  Panel = 1,

  /// <summary>One side of a wall or slab, or of the wall fill of an opening: half the thickness.</summary>
  HalfPanel = 2,

  /// <summary>A notch filler: its position and scale.</summary>
  Filler = 3,

  /// <summary>An opening's own model, which stands for its whole frame.</summary>
  Opening = 4,

  /// <summary>A strip on a visible rim: drawn because of what covers, but covering nothing itself.</summary>
  RimStrip = 5,
}

/// <summary>
/// The boxes the realizer's pieces fill, for <see cref="HiddenSides"/>. Tells what a piece is by its source, its asset's kind
/// and its rotation, so it works for those of earlier realizations too. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// Walls, slabs and wall fill count by the boundary's thickness, whatever relief stands out of them. An opening counts by
/// its frame, from the outline to the clear area, inside the wall: its own model and the fixed components on the outline as
/// deep as they are, and the edges a component closes through the whole wall. What moves, stands in the clear area or
/// stands out of the wall covers nothing.
/// </para>
/// <para>Bare surfaces of solid cells have no box: the solid cells themselves do.</para>
/// </remarks>
internal sealed class PieceBoxes
{
  /// <summary>How far a wall or slab may reach to each side of its plane, meters: boundaries are under 1 m thick.</summary>
  private const float MaxHalfDepth = 0.5f;

  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Kinds of the assets by key id; none for one the catalog lacks.</summary>
  private readonly Dictionary<int, EnThmAssetKind> _kinds = new();

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public PieceBoxes(PieceContext context) => _context = context;

  #region Pieces

  /// <summary>What a piece is.</summary>
  /// <param name="piece">A piece whose source is up to date.</param>
  /// <returns>Its shape.</returns>
  public EnPieceShape ShapeOf(LilPiece piece)
  {
    switch (piece.Source.Kind)
    {
      case EnPieceSource.Cells:
        return KindOf(piece.AssetKey) == EnThmAssetKind.Filler && piece.Rotation == Quaternion.Identity ? EnPieceShape.Filler : EnPieceShape.None;
      case EnPieceSource.Faces or EnPieceSource.Opening:
        if (RectOf(piece.Source) is not { } rect || !PanelFrame.TryRead(piece.Rotation, out var normal, out _)) return EnPieceShape.None;
        if (normal != rect.Axis) return EnPieceShape.RimStrip;
        if (BoundaryOf(piece.SpaceId, rect) is null) return EnPieceShape.None; // the surface of a solid cell
        var isFace = piece.Source.Kind == EnPieceSource.Faces;
        return KindOf(piece.AssetKey) switch
        {
          EnThmAssetKind.Panel when isFace => EnPieceShape.Panel,
          EnThmAssetKind.HalfPanel => EnPieceShape.HalfPanel,
          EnThmAssetKind.Opening when !isFace => EnPieceShape.Opening,
          _ => EnPieceShape.None,
        };
      default:
        return EnPieceShape.None;
    }
  }

  /// <summary>
  /// The chunks what comes from a piece's source may reach: the same for every piece of the source, so they are always looked
  /// at together.
  /// </summary>
  /// <param name="piece">A piece; its source may be gone.</param>
  /// <param name="grow">Cells to add on every side.</param>
  /// <returns>The range; null for a piece that covers nothing and can't be covered.</returns>
  public ChunkRange? RangeOf(LilPiece piece, int grow)
  {
    if (piece.Source.Kind == EnPieceSource.Cells && KindOf(piece.AssetKey) == EnThmAssetKind.Seam) return null;
    if (piece.Source.Kind == EnPieceSource.Cells) return ChunkRange.Of(piece.Position, piece.Position + piece.Scale, grow);
    if (RectOf(piece.Source) is not { } rect) return null;
    return ChunkRange.Of(PanelFrame.ToWorld(rect.Axis, rect.Plane - MaxHalfDepth, rect.MinU, rect.MinV),
      PanelFrame.ToWorld(rect.Axis, rect.Plane + MaxHalfDepth, rect.MaxU, rect.MaxV), grow);
  }

  /// <summary>The rect of a face or opening source, also of an opening that is gone; null for other sources.</summary>
  /// <param name="source">The source.</param>
  /// <returns>The rect.</returns>
  public LilFaceRect? RectOf(LilPieceSource source) => source.Kind switch
  {
    EnPieceSource.Faces => source.Rect,
    EnPieceSource.Opening when source.Id >= 1 && source.Id <= _context.Map.Openings.Count => _context.Map.Openings[source.Id - 1].Rect,
    _ => null,
  };

  /// <summary>The boundary type of a rect's first face (all faces of a panel or opening share one).</summary>
  /// <param name="spaceId">Id of its space.</param>
  /// <param name="rect">The rect.</param>
  /// <returns>The type; null without a boundary.</returns>
  public LilBoundaryType? BoundaryOf(int spaceId, LilFaceRect rect)
  {
    var type = _context.Map.Spaces[spaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
    return type == 0 ? null : _context.Map.BoundaryTypes[type];
  }

  /// <summary>Kind of the asset a key names.</summary>
  private EnThmAssetKind KindOf(int keyId)
  {
    if (_kinds.TryGetValue(keyId, out var kind)) return kind;
    kind = _context.Assets.Of(keyId).Asset?.Kind ?? EnThmAssetKind.None;
    _kinds.Add(keyId, kind);
    return kind;
  }

  #endregion

  #region Boxes

  /// <summary>The box of a panel, half panel or filler.</summary>
  /// <param name="piece">A piece of one of those shapes.</param>
  /// <param name="shape">Its shape.</param>
  /// <returns>Its box and what it covers.</returns>
  public (Vector3 Min, Vector3 Max, EnCoverRole Role) BoxOf(LilPiece piece, EnPieceShape shape)
  {
    if (shape == EnPieceShape.Filler) return (piece.Position, piece.Position + piece.Scale, EnCoverRole.Opaque);
    var rect = RectOf(piece.Source)!.Value; // both other shapes have a rect and a boundary
    var type = BoundaryOf(piece.SpaceId, rect)!;
    PanelFrame.TryRead(piece.Rotation, out _, out var isTurned);
    var half = type.Thickness / 2;
    var (_, u, v) = PanelFrame.FromWorld(rect.Axis, piece.Position);
    var span = new PlaneSpan(isTurned ? u - piece.Scale.X : u, isTurned ? u : u + piece.Scale.X, v, v + piece.Scale.Z);
    var isWhole = shape == EnPieceShape.Panel;
    var front = PanelFrame.FrontOf(rect.Axis, isTurned);
    var min = isWhole || front == EnFaceSide.A ? rect.Plane - half : rect.Plane;
    var max = isWhole || front == EnFaceSide.B ? rect.Plane + half : rect.Plane;
    var role = (type.Flags & EnBoundaryFlags.BlocksSight) != 0 ? EnCoverRole.Opaque : EnCoverRole.SeeThrough;
    return (PanelFrame.ToWorld(rect.Axis, min, span.MinU, span.MinV), PanelFrame.ToWorld(rect.Axis, max, span.MaxU, span.MaxV), role);
  }

  /// <summary>Add the frame of an opening to the boxes; nothing for a plain hole or a missing asset.</summary>
  /// <param name="boxes">Receives the boxes.</param>
  /// <param name="layout">Layout of the opening.</param>
  public void AddFrame(HiddenSides boxes, OpeningLayout layout)
  {
    if (layout.Model is not { } model) return;
    AddRing(boxes, layout, model.Place, model.Depth);
    for (var index = 0; index < model.Components.Count; index++)
    {
      var component = model.Components[index];
      if (component.Moves) continue;
      if (component.Place == EnOpeningPlace.Through) AddClosed(boxes, layout, component.Closes);
      else if (component.Anchor is null) AddRing(boxes, layout, component.Place, layout.Parts[index].Asset?.Depth);
    }
  }

  /// <summary>Add the frame at one depth: jambs over the full height, sill and lintel between them.</summary>
  private static void AddRing(HiddenSides boxes, OpeningLayout layout, EnOpeningPlace place, float? depth)
  {
    if (depth is not { } deep) return;
    var (min, max) = layout.DepthRange(place, deep);
    var (outline, clear) = (layout.Outline, layout.Clear);
    AddBand(boxes, layout, min, max, outline with { MaxU = clear.MinU });
    AddBand(boxes, layout, min, max, outline with { MinU = clear.MaxU });
    AddBand(boxes, layout, min, max, clear with { MinV = outline.MinV, MaxV = clear.MinV });
    AddBand(boxes, layout, min, max, clear with { MinV = clear.MaxV, MaxV = outline.MaxV });
  }

  /// <summary>
  /// Add the edges closed through the whole wall, named as seen from the opening's front. They are as wide as the frame there, but
  /// never too thin to count.
  /// </summary>
  private static void AddClosed(HiddenSides boxes, OpeningLayout layout, EnOpeningEdges edges)
  {
    const float thin = PieceContext.MinDepth;
    var (outline, clear) = (layout.Outline, layout.Clear);
    var (atMinU, atMaxU) = layout.IsTurned ? (EnOpeningEdges.MaxU, EnOpeningEdges.MinU) : (EnOpeningEdges.MinU, EnOpeningEdges.MaxU);
    if ((edges & atMinU) != 0) Add(outline with { MaxU = MathF.Max(clear.MinU, outline.MinU + thin) });
    if ((edges & atMaxU) != 0) Add(outline with { MinU = MathF.Min(clear.MaxU, outline.MaxU - thin) });
    if ((edges & EnOpeningEdges.MinV) != 0) Add(outline with { MaxV = MathF.Max(clear.MinV, outline.MinV + thin) });
    if ((edges & EnOpeningEdges.MaxV) != 0) Add(outline with { MinV = MathF.Min(clear.MaxV, outline.MaxV - thin) });

    void Add(PlaneSpan band) => AddBand(boxes, layout, float.NegativeInfinity, float.PositiveInfinity, band);
  }

  /// <summary>Add one side of a frame, cut to the wall and the opening's rect.</summary>
  private static void AddBand(HiddenSides boxes, OpeningLayout layout, float min, float max, PlaneSpan band)
  {
    var rect = layout.Opening.Rect;
    (min, max) = (MathF.Max(min, rect.Plane - layout.Half), MathF.Min(max, rect.Plane + layout.Half));
    var (minU, maxU) = (MathF.Max(band.MinU, rect.MinU), MathF.Min(band.MaxU, rect.MaxU));
    var (minV, maxV) = (MathF.Max(band.MinV, rect.MinV), MathF.Min(band.MaxV, rect.MaxV));
    if (max <= min || maxU <= minU || maxV <= minV) return;
    boxes.Add(PanelFrame.ToWorld(rect.Axis, min, minU, minV), PanelFrame.ToWorld(rect.Axis, max, maxU, maxV), EnCoverRole.Frame);
  }

  #endregion
}
