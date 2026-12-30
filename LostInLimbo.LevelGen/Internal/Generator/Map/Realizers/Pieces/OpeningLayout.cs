using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Which asset an opening is drawn with and where it stands: the clear area, the outline of the frame around it, and the way
/// it faces. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// Models have a fixed size. The clear area is the asset's, centered in the opening's own along U and standing on its lower
/// edge; for an asset picked with the opening the two are the same. An asset's frame, joined parts and closed edges count as
/// seen from the opening's front, so they swap sides in an opening whose front makes the model turn round.
/// </para>
/// <para>
/// In depth, a piece centered in the wall or going through it has its local Y = 0 at the middle of the wall. One on a surface
/// has it on that surface: its model starts <see cref="ThmAsset.FrameProtrusion"/> of the opening's asset in front of it and
/// reaches back by its own <see cref="ThmAsset.Depth"/>. On the back it is turned round, to face away from the wall. A part with
/// a <see cref="ThmHinge"/> has its pivot there instead, and its box says where it is.
/// </para>
/// </remarks>
internal sealed class OpeningLayout
{
  /// <summary>Create for an opening.</summary>
  private OpeningLayout(LilOpening opening, JoinedSides joined, PieceAsset? threshold) =>
    (Opening, Joined, ThresholdAsset) = (opening, joined, threshold);

  /// <summary>Create from another layout, to change what the initializer names.</summary>
  private OpeningLayout(OpeningLayout other) : this(other.Opening, other.Joined, other.ThresholdAsset) =>
    (Half, Area, Clear, Outline) = (other.Half, other.Area, other.Clear, other.Outline);

  /// <summary>The opening.</summary>
  public LilOpening Opening { get; }

  /// <summary>Sides on which it is joined to others.</summary>
  public JoinedSides Joined { get; }

  /// <summary>Normal of its plane.</summary>
  public EnDimension Normal => Opening.Rect.Axis;

  /// <summary>Half the thickness of its wall or slab, meters.</summary>
  public float Half { get; private init; }

  /// <summary>How the area whose theme decides looks; null when none has a theme.</summary>
  public AreaLook? Area { get; private init; }

  /// <summary>The asset drawn; the stand-in for a missing one; null for a plain hole, which draws nothing.</summary>
  public PieceAsset? Asset { get; private init; }

  /// <summary>Its description; null for a plain hole and a missing asset.</summary>
  public ThmAsset? Model { get; private init; }

  /// <summary>
  /// What each component of <see cref="Model"/> is, in their order: its own asset or the alternative drawn. Not checked to be a part.
  /// </summary>
  public IReadOnlyList<PieceAsset> Parts { get; private init; } = [];

  /// <summary>Look drawn for the opening's asset, which all its pieces share.</summary>
  public int Look { get; private init; }

  /// <summary>The passable part of its rect, as drawn.</summary>
  public PlaneSpan Clear { get; private init; }

  /// <summary>The clear area and the frame around it. May reach beyond the rect when the asset wasn't picked for the opening.</summary>
  public PlaneSpan Outline { get; private init; }

  /// <summary>Whether the frame has no lower edge, so what lies below it is the floor's edge and not wall.</summary>
  public bool IsFrameless { get; private init; }

  /// <summary>
  /// What a threshold covers below a frame without a lower edge in a wall, through the whole wall: as wide as the outline, from
  /// the lowest floor beside it up to the frame. Null when there is no gap, no floor on either side or no asset for it: then the floors meet below the frame as
  /// if no door stood there.
  /// </summary>
  public PlaneSpan? Threshold { get; private init; }

  /// <summary>
  /// What fills <see cref="Threshold"/>: the seam the opening's asset names, otherwise the one of the area that decides; the
  /// stand-in when what they name is unknown or no seam. Null when neither names one, or the asset says there is none
  /// (<see cref="ThmSeamDefaults.NoThreshold"/>).
  /// </summary>
  public PieceAsset? ThresholdAsset { get; }

  /// <summary>Whether models seen from its front are turned round.</summary>
  public bool IsTurned => PanelFrame.IsTurned(Normal, Opening.Front);

  #region Creation

  /// <summary>Lay out an opening.</summary>
  /// <param name="context">What the realization knows.</param>
  /// <param name="opening">A live opening.</param>
  /// <param name="joined">Sides on which it is joined to others.</param>
  /// <returns>Its layout.</returns>
  public static OpeningLayout Of(PieceContext context, LilOpening opening, JoinedSides joined)
  {
    var map = context.Map;
    var rect = opening.Rect;
    var at = rect.GetFace(rect.MinU, rect.MinV);
    var face = map.Spaces[opening.SpaceId - 1].GetFace(at);
    var type = map.BoundaryTypes[face.BoundaryType];
    var around = context.FacesOf(opening.SpaceId).Around(at);
    var area = around.Dominant(face);
    var isPlainHole = OpeningTrims.IsHole(opening);
    var chosen = isPlainHole ? null : ChosenAsset(context, opening, type, around, area);
    var clear = ClearOf(opening);
    var threshold = AssetRules.IsNoThreshold(chosen?.Asset?.Threshold) ? null : context.Assets.OfOptional(chosen?.Asset?.Threshold) ?? area?.Look.Threshold;
    if (threshold is not null and not { Asset.Kind: EnThmAssetKind.Seam }) threshold = context.Assets.Missing;
    var layout = new OpeningLayout(opening, joined, threshold) { Half = type.Thickness / 2, Area = area, Clear = clear, Outline = clear };
    if (isPlainHole) return layout;

    var isTurned = layout.IsTurned;
    var drawn = chosen is null ? null : context.Assets.Standing(chosen, joined, isTurned, opening.Mirrored);
    if (drawn is not { Asset: { Kind: EnThmAssetKind.Opening, Clear: { } size, Frame: { } ownFrame } model })
    {
      var isDoor = opening.Kind is EnOpeningKind.Doorway or EnOpeningKind.Arch;
      return new OpeningLayout(layout) { Asset = context.Assets.Missing, IsFrameless = isDoor, Threshold = isDoor ? layout.GapBelow(map, clear) : null };
    }

    var middle = (clear.MinU + clear.MaxU) / 2;
    var modelClear = new PlaneSpan(middle - size.Width / 2, middle + size.Width / 2, clear.MinV, clear.MinV + size.Height);
    var frame = OpeningParts.FrameInPlane(ownFrame, isTurned);
    var outline = new PlaneSpan(modelClear.MinU - frame.MinU, modelClear.MaxU + frame.MaxU, modelClear.MinV - frame.MinV, modelClear.MaxV + frame.MaxV);
    return new OpeningLayout(layout)
    {
      Asset = drawn, Model = model, Clear = modelClear, Outline = outline,
      IsFrameless = frame.MinV <= 0, Threshold = frame.MinV <= 0 ? layout.GapBelow(map, outline) : null,
      Look = PieceVariants.Shared(model, context.LookOf(chosen!, area?.Leaf, PieceContext.SourceOf(opening.Id, 0))),
      Parts = model.Components.Select((component, index) => context.Assets.Of(area is null ? component.Asset
        : context.Alternatives.KeyOf(component, index, opening.Id, area.Leaf, area.Unit))).ToArray(),
    };
  }

  /// <summary>The asset an opening names, otherwise the default of the area that decides; null when there is none.</summary>
  private static PieceAsset? ChosenAsset(PieceContext context, LilOpening opening, LilBoundaryType type, FaceSurroundings around, AreaLook? area)
  {
    if (opening.Asset != 0) return context.Assets.Of(opening.Asset);
    return type.Kind == EnBoundaryKind.None ? null
      : area?.Look.OpeningOf(opening.Kind, ThemeBorders.RoleOf(type.Kind, around.A?.Path, around.B?.Path), opening.Secret);
  }

  /// <summary>What a threshold covers below a frame without a lower edge; see <see cref="Threshold"/>.</summary>
  private PlaneSpan? GapBelow(LilMap map, PlaneSpan outline)
  {
    var rect = Opening.Rect;
    if (ThresholdAsset is null || rect.Axis == EnDimension.Z) return null;
    var faces = map.Spaces[Opening.SpaceId - 1].CreateAccessor();
    if (DoorFloors.LowestTop(map, ref faces, rect) is not { } bottom) return null;
    var span = new PlaneSpan(MathF.Max(outline.MinU, rect.MinU), MathF.Min(outline.MaxU, rect.MaxU), bottom, outline.MinV);
    return span.SizeU >= MapTolerances.PositionEpsilon && span.SizeV >= MapTolerances.PositionEpsilon ? span : null;
  }

  /// <summary>The clear area an opening's insets leave; the whole rect when they leave none.</summary>
  private static PlaneSpan ClearOf(LilOpening opening)
  {
    var (rect, inset) = (opening.Rect, opening.Inset);
    return inset.IsValidFor(rect)
      ? new PlaneSpan(rect.MinU + inset.MinU, rect.MaxU - inset.MaxU, rect.MinV + inset.MinV, rect.MaxV - inset.MaxV)
      : PlaneSpan.Of(rect);
  }

  #endregion

  #region Places

  /// <summary>Whether a piece at a place is turned round.</summary>
  /// <param name="place">The place.</param>
  /// <returns>As models seen from the front, but the other way on the back.</returns>
  public bool IsTurnedAt(EnOpeningPlace place) => IsTurned != (place == EnOpeningPlace.Back);

  /// <summary>Position of a piece.</summary>
  /// <param name="place">Its place in the wall.</param>
  /// <param name="anchor">
  /// Where its pivot sits in the clear area, as fractions of its size, seen from the piece's own front; null for the lower corner
  /// of the outline at the piece's −X end.
  /// </param>
  /// <returns>The position, meters.</returns>
  public Vector3 PositionAt(EnOpeningPlace place, Vector2? anchor) => PositionAt(DepthAt(place), IsTurnedAt(place), anchor);

  /// <summary>Position of a component: that of its pivot, moved to its hinge.</summary>
  /// <param name="component">A component of the asset drawn.</param>
  /// <returns>The position, meters.</returns>
  public Vector3 PositionOf(ThmOpeningComponent component)
  {
    var position = PositionAt(component.Place, component.Anchor);
    return component.Hinge is { } hinge ? position + PanelFrame.StepToWorld(Normal, IsTurnedAt(component.Place), hinge.Offset) : position;
  }

  /// <summary>Position of a piece with a pivot at some depth.</summary>
  /// <param name="n">Coordinate along the normal, meters.</param>
  /// <param name="isTurned">Whether the piece is turned round.</param>
  /// <param name="anchor">As for <see cref="PositionAt(EnOpeningPlace, Vector2?)"/>.</param>
  /// <returns>The position, meters.</returns>
  public Vector3 PositionAt(float n, bool isTurned, Vector2? anchor)
  {
    if (anchor is not { } share) return PanelFrame.Corner(Normal, isTurned, n, Outline);
    var u = isTurned ? Clear.MaxU - share.X * Clear.SizeU : Clear.MinU + share.X * Clear.SizeU;
    return PanelFrame.ToWorld(Normal, n, u, Clear.MinV + share.Y * Clear.SizeV);
  }

  /// <summary>Where the pivot of a piece lies along the normal, meters.</summary>
  /// <param name="place">Its place in the wall.</param>
  /// <returns>The middle of the wall, or its surface on the front or back.</returns>
  public float DepthAt(EnOpeningPlace place) => place switch
  {
    EnOpeningPlace.Front => SurfaceAt(Opening.Front),
    EnOpeningPlace.Back => SurfaceAt(Opening.Front.Opposite()),
    _ => Opening.Rect.Plane,
  };

  /// <summary>Coordinate of the wall's surface on a side along the normal, meters.</summary>
  /// <param name="side">The side.</param>
  /// <returns>The coordinate.</returns>
  public float SurfaceAt(EnFaceSide side) => Opening.Rect.Plane + PanelFrame.SignOf(side) * Half;

  /// <summary>What a piece of a fixed depth takes along the normal, meters.</summary>
  /// <param name="place">Its place in the wall; not <see cref="EnOpeningPlace.Through"/>.</param>
  /// <param name="depth">Its depth.</param>
  /// <returns>Its lower and upper end.</returns>
  public (float Min, float Max) DepthRange(EnOpeningPlace place, float depth)
  {
    var middle = DepthAt(place);
    if (place == EnOpeningPlace.Middle) return (middle - depth / 2, middle + depth / 2);
    var sign = PanelFrame.SignOf(place == EnOpeningPlace.Front ? Opening.Front : Opening.Front.Opposite());
    var outer = middle + sign * (Model?.FrameProtrusion ?? 0f);
    var inner = outer - sign * depth;
    return (MathF.Min(inner, outer), MathF.Max(inner, outer));
  }

  #endregion
}
