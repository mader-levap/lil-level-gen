using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Pieces of openings (<see cref="OpeningLayout"/>): the asset's own model, its components in order, its dressing on the front
/// and back, the threshold below a frame without a lower edge, then the wall fill around the frame (<see cref="OpeningFillers"/>)
/// as fill panels on the wall's surfaces. A plain hole has only its dressing. Deterministic.
/// </summary>
internal sealed class OpeningPieces
{
  /// <summary>First part number of the dressings; the opening's own model is 0.</summary>
  private const int DressingPart = 1;

  /// <summary>Part number of the threshold, after both dressings.</summary>
  private const int ThresholdPart = 3;

  /// <summary>First part number of the wall fill.</summary>
  private const int FillPart = 4;

  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Looks of the wall fill of one opening, by number.</summary>
  private readonly List<(PieceAsset? Panel, LookScope? Scope, ushort Material)> _fillLooks = new();

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public OpeningPieces(PieceContext context) => _context = context;

  /// <summary>Add the pieces of every live opening that touches a dirty chunk.</summary>
  public void Add()
  {
    foreach (var opening in _context.Map.Openings)
      if (!opening.Removed && IsDirty(_context.Dirty, opening)) Add(opening);
  }

  /// <summary>Whether an opening must be redone: a dirty chunk touches the cells it depends on (<see cref="DoorFloors.DependencyCells"/>).</summary>
  /// <param name="dirty">The dirty chunks.</param>
  /// <param name="opening">A live opening.</param>
  /// <returns>True when it must.</returns>
  public static bool IsDirty(DirtyChunks dirty, LilOpening opening) =>
    dirty.Touches(opening.SpaceId, DoorFloors.DependencyCells(opening.Rect));

  /// <summary>Add the pieces of an opening.</summary>
  private void Add(LilOpening opening)
  {
    var layout = _context.LayoutOf(opening);
    var source = new LilPieceSource(EnPieceSource.Opening, null, null, opening.Id);
    if (layout.Asset is { } asset)
    {
      _context.Add(layout.Model is { } model ? OwnModel(layout, asset, model) : Missing(layout), opening.SpaceId, source);
      for (var index = 0; index < (layout.Model?.Components.Count ?? 0); index++)
        _context.Add(Component(layout, layout.Model!.Components[index], index), opening.SpaceId, source);
    }
    if (opening.DressingFront != 0) _context.Add(Dressing(layout, opening.DressingFront, isBack: false), opening.SpaceId, source);
    if (opening.DressingBack != 0) _context.Add(Dressing(layout, opening.DressingBack, isBack: true), opening.SpaceId, source);
    if (layout.Threshold is { } gap) _context.Add(Threshold(layout, gap), opening.SpaceId, source);
    if (layout.Asset is not null) AddFills(layout, source);
  }

  #region Models

  /// <summary>The asset's own model: on the outline, never scaled.</summary>
  private static PieceData OwnModel(OpeningLayout layout, PieceAsset asset, ThmAsset model) =>
    new(asset.KeyId, layout.Look, layout.PositionAt(model.Place, null), PanelFrame.Rotation(layout.Normal, layout.IsTurnedAt(model.Place)), Vector3.One, default);

  /// <summary>What stands in for a missing asset: a box in the clear area, as deep as the wall.</summary>
  private PieceData Missing(OpeningLayout layout) => Missing(layout, layout.DepthAt(EnOpeningPlace.Middle), layout.IsTurned, 2 * layout.Half);

  /// <summary>A stand-in box over the clear area.</summary>
  private PieceData Missing(OpeningLayout layout, float n, bool isTurned, float depth) => new(_context.Assets.Missing.KeyId, 0,
    PanelFrame.Corner(layout.Normal, isTurned, n, layout.Clear), PanelFrame.Rotation(layout.Normal, isTurned),
    new Vector3(layout.Clear.SizeU, MathF.Max(depth, PieceContext.MinDepth), layout.Clear.SizeV), default);

  /// <summary>A component: only one going through the wall is scaled, to its thickness. One that moves is placed closed.</summary>
  private PieceData Component(OpeningLayout layout, ThmOpeningComponent component, int index)
  {
    var isTurned = layout.IsTurnedAt(component.Place);
    var isThrough = component.Place == EnOpeningPlace.Through;
    var part = _context.Assets.Of(component.Asset);
    if (part.Asset is not { Kind: EnThmAssetKind.OpeningPart } asset)
      return Missing(layout, layout.DepthAt(component.Place), isTurned, isThrough ? 2 * layout.Half : PieceContext.MinDepth);
    var look = layout.Area is { } area ? _context.Variants.OfComponent(asset, layout.Look, area.Leaf, layout.Opening.Id, index) : 0;
    var scale = isThrough ? Vector3.One with { Y = MathF.Max(2 * layout.Half, PieceContext.MinDepth) } : Vector3.One;
    return new PieceData(part.KeyId, look, layout.PositionAt(component.Place, component.Anchor), PanelFrame.Rotation(layout.Normal, isTurned), scale, default);
  }

  /// <summary>
  /// A dressing on one side: on the wall's surface, facing away from it, stretched over the clear area or standing at its anchor
  /// in it.
  /// </summary>
  private PieceData Dressing(OpeningLayout layout, int keyId, bool isBack)
  {
    var opening = layout.Opening;
    var isTurned = layout.IsTurned != isBack;
    var n = layout.SurfaceAt(isBack ? opening.Front.Opposite() : opening.Front);
    var chosen = _context.Assets.Of(keyId);
    var drawn = _context.Assets.Standing(chosen, layout.Joined, isTurned, opening.Mirrored);
    if (!IsFitting(chosen, opening.Kind) || !IsFitting(drawn, opening.Kind)) return Missing(layout, n, isTurned, PieceContext.MinDepth);

    var asset = drawn.Asset!; // a fitting one exists
    var (isWide, isHigh) = ((asset.Stretch & EnThmAxes.X) != 0, (asset.Stretch & EnThmAxes.Z) != 0);
    var size = asset is { BoxMin: { } min, BoxMax: { } max } ? max - min : Vector3.One;
    var low = asset.BoxMin ?? Vector3.Zero;
    var scale = new Vector3(isWide ? layout.Clear.SizeU / size.X : 1f, 1f, isHigh ? layout.Clear.SizeV / size.Z : 1f);
    // Along a stretched axis its box starts at the clear area's edge, wherever the pivot is.
    var anchor = asset.Anchor ?? new Vector2(0.5f, 0.5f);
    var share = new Vector2(isWide ? -low.X * scale.X / layout.Clear.SizeU : anchor.X, isHigh ? -low.Z * scale.Z / layout.Clear.SizeV : anchor.Y);
    var look = _context.LookOf(chosen, layout.Area?.Leaf, PieceContext.SourceOf(opening.Id, isBack ? DressingPart + 1 : DressingPart));
    return new PieceData(drawn.KeyId, PieceVariants.Shared(asset, look), layout.PositionAt(n, isTurned, share),
      PanelFrame.Rotation(layout.Normal, isTurned), scale, default);
  }

  /// <summary>Whether an asset can dress an opening of a kind.</summary>
  private static bool IsFitting(PieceAsset asset, EnOpeningKind kind) =>
    asset.Asset is { Kind: EnThmAssetKind.Dressing } dressing && AssetRules.FitsDressing(dressing, kind);

  #endregion

  #region Threshold

  /// <summary>
  /// The threshold below a door: a seam scaled along all axes to fill the gap through the whole wall, turned like the door's
  /// model. Its materials are those of the floors on its two sides.
  /// </summary>
  private PieceData Threshold(OpeningLayout layout, PlaneSpan gap)
  {
    var threshold = layout.Area?.Look.Threshold is { Asset.Kind: EnThmAssetKind.Seam } seam ? seam : _context.Assets.Missing;
    var front = PanelFrame.FrontOf(layout.Normal, layout.IsTurned);
    var (atBack, atFront) = (FloorMaterial(layout.Opening, front.Opposite()), FloorMaterial(layout.Opening, front));
    var materials = new LilPieceMaterials(atBack != 0 ? atBack : atFront, atFront != 0 ? atFront : atBack, 0);
    var look = _context.LookOf(threshold, layout.Area?.Leaf, PieceContext.SourceOf(layout.Opening.Id, ThresholdPart));
    return new PieceData(threshold.KeyId, look, PanelFrame.Corner(layout.Normal, layout.IsTurned, layout.Opening.Rect.Plane, gap),
      PanelFrame.Rotation(layout.Normal, layout.IsTurned), new Vector3(gap.SizeU, MathF.Max(2 * layout.Half, PieceContext.MinDepth), gap.SizeV), materials);
  }

  /// <summary>Material of the floor beside an opening's bottom row, of the first column that has one; 0 for none.</summary>
  private ushort FloorMaterial(LilOpening opening, EnFaceSide side)
  {
    var (map, rect) = (_context.Map, opening.Rect);
    var faces = map.Spaces[opening.SpaceId - 1].CreateAccessor();
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      if (DoorFloors.TopAt(map, ref faces, rect, side, column) is null) continue;
      var cell = DoorFloors.CellAt(rect, side, column);
      var at = new LilFaceRef(cell, EnDimension.Z);
      var floor = faces.GetFace(at);
      return floor.BoundaryType != 0
        ? _context.FacesOf(opening.SpaceId).FinishOf(at, floor, EnFaceSide.B)
        : faces.GetCell(cell.Move(EnDimension.Z, -1)).Material;
    }
    return 0;
  }

  #endregion

  #region Wall fill

  /// <summary>Add the wall fill around an opening's frame.</summary>
  private void AddFills(OpeningLayout layout, LilPieceSource source)
  {
    var opening = layout.Opening;
    var faces = _context.FacesOf(opening.SpaceId);
    _fillLooks.Clear();
    var fills = OpeningFillers.For(_context.Map, _context.Map.Spaces[opening.SpaceId - 1], opening, layout.Outline, layout.IsFrameless, LookOf);
    for (var index = 0; index < fills.Count; index++)
    {
      var (side, span, look) = fills[index];
      var (panel, scope, material) = _fillLooks[look];
      _context.Add(_context.HalfPanel(layout.Normal, side, layout.SurfaceAt(side), span, panel, scope, PieceContext.SourceOf(opening.Id, FillPart + index), material),
        opening.SpaceId, source);
    }

    int LookOf(LilFaceRef at, LilFace face, EnFaceSide side)
    {
      var look = faces.Side(faces.Around(at), face, side);
      var entry = (look.Panels.Fill, look.Scope, look.Material);
      var known = _fillLooks.IndexOf(entry);
      if (known >= 0) return known;
      _fillLooks.Add(entry);
      return _fillLooks.Count - 1;
    }
  }

  #endregion
}
