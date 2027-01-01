using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>
/// Pieces of stairs and ladders. The asset is the default of the area owning the cell where one steps on, by shape, then by
/// kind; the map gives place and size. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// The middle of the lower edge of the model's box on its −Y side is put on the feature's point, with local +Y along the climb
/// of stairs and away from a ladder's wall. Stairs: the middle of the near end's lower edge, on the lower floor's top, as wide
/// as their outer box fitted between the walls beside them (<see cref="DrawnFit"/>), as long as their box, up to the upper
/// floor; none without a floor at either end. A ladder: the lower middle of its outer box's side at the wall, on the wall's
/// surface (of its minimum-Y side when free-standing), from the floor's top to the floor above its box, or the box's planes
/// without floors.
/// </para>
/// <para>
/// The model is scaled to that size along the axes it stretches; along the others its box must have that size. Without a
/// default, or with one that doesn't fit, a stand-in fills the space.
/// </para>
/// </remarks>
internal sealed class FeaturePieces
{
  /// <summary>Most a model's size may differ from the space along an axis it doesn't stretch, meters.</summary>
  private const float SizeTolerance = 0.01f;

  /// <summary>What the realization knows.</summary>
  private readonly PieceContext _context;

  /// <summary>Create for a realization.</summary>
  /// <param name="context">What it knows.</param>
  public FeaturePieces(PieceContext context) => _context = context;

  /// <summary>Add the piece of every live feature that touches a dirty chunk.</summary>
  public void Add()
  {
    foreach (var feature in _context.Map.Features)
    {
      if (feature.Removed || !IsDirty(_context.Dirty, feature)) continue;
      if (feature.Kind == EnFeatureKind.Stairs) AddStairs(feature);
      else if (feature.Kind == EnFeatureKind.Ladder) AddLadder(feature);
    }
  }

  /// <summary>
  /// Whether a feature must be redone: a dirty chunk touches the cells its fit reads, which hold the floors at its ends too (at most
  /// one cell outside its box, see <see cref="StairRules.Ends"/> and <see cref="StairRules.FloorTop"/>).
  /// </summary>
  /// <param name="dirty">The dirty chunks.</param>
  /// <param name="feature">A live feature.</param>
  /// <returns>True when it must.</returns>
  public static bool IsDirty(DirtyChunks dirty, LilFeature feature) => dirty.Touches(feature.SpaceId, DrawnFit.DependencyCells(feature.Box));

  /// <summary>Add the piece of stairs, when both their floors exist.</summary>
  private void AddStairs(LilFeature feature)
  {
    var map = _context.Map;
    if (feature.Direction is not { } direction || !direction.IsCardinal() || feature.Shape == EnFeatureShape.None
      || StairRules.Rise(map, feature) is not { } rise) return;
    var space = map.Spaces[feature.SpaceId - 1];
    var (lower, _) = StairRules.Ends(feature.Box, direction, feature.Shape);
    var (length, _) = StairRules.Extents(feature.Box, direction);
    var (dx, dy) = direction.GetOffset();
    // As wide as its outer box, fitted across its direction between the walls beside it.
    var (drawnMin, drawnMax) = DrawnFit.DrawnBox(map, feature);
    var width = dx != 0 ? drawnMax.Y - drawnMin.Y : drawnMax.X - drawnMin.X;
    // The near end's outer edge, across the middle of the width, at the lower floor's top.
    var bottom = StairRules.FloorTop(map, space, lower.Min) ?? lower.Min.Z;
    var x = dx != 0 ? (dx > 0 ? lower.Min.X : lower.Max.X) : (drawnMin.X + drawnMax.X) / 2;
    var y = dy != 0 ? (dy > 0 ? lower.Min.Y : lower.Max.Y) : (drawnMin.Y + drawnMax.Y) / 2;
    Add(feature, lower.Min, new Vector3(x, y, bottom), MapRules.YawToward(direction), new Vector3(width, length, rise));
  }

  /// <summary>Add the piece of a ladder.</summary>
  private void AddLadder(LilFeature feature)
  {
    var map = _context.Map;
    var space = map.Spaces[feature.SpaceId - 1];
    var box = feature.Box;
    var cell = box.Min;
    var bottom = StairRules.FloorTop(map, space, cell) ?? box.Min.Z;
    var top = StairRules.FloorTop(map, space, new LilPoint(cell.X, cell.Y, box.Max.Z)) ?? box.Max.Z;
    var (drawnMin, drawnMax) = DrawnFit.DrawnBox(map, feature);
    var size = drawnMax - drawnMin;
    var position = ((drawnMin + drawnMax) / 2) with { Z = bottom };
    var rotation = Quaternion.Identity;
    if (feature.Mount.IsWall())
    {
      // On the wall's surface: a ladder that fills its box isn't moved off the wall by its fit, but its piece is.
      var outward = DrawnFit.Outward(feature.Mount);
      var axis = DrawnFit.MountAxis(feature.Mount);
      float plane = DrawnFit.IsPositive(feature.Mount) ? DrawnFit.Get(box.Max, axis) : DrawnFit.Get(box.Min, axis);
      position = DrawnFit.With(position, axis, plane + DrawnFit.Get(DrawnFit.MountShift(map, feature), axis));
      rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(outward.X, -outward.Y));
      if (axis == EnDimension.X) size = new Vector3(size.Y, size.X, size.Z);
    }
    else
    {
      position = position with { Y = drawnMin.Y };
    }
    Add(feature, cell, position, rotation, new Vector3(size.X, size.Y, top - bottom));
  }

  /// <summary>Add a feature's piece.</summary>
  /// <param name="feature">The feature.</param>
  /// <param name="baseCell">The cell whose area decides the asset.</param>
  /// <param name="point">Where the middle of the lower edge of the model's −Y side goes.</param>
  /// <param name="rotation">Rotation.</param>
  /// <param name="size">Size to fill, along the local axes, meters.</param>
  private void Add(LilFeature feature, LilPoint baseCell, Vector3 point, Quaternion rotation, Vector3 size)
  {
    var area = _context.FacesOf(feature.SpaceId).AreaAt(baseCell);
    var piece = new PieceData(_context.Assets.Missing.KeyId, 0, point, rotation, size, default);
    if (area?.Look.FeatureOf(feature.Kind, feature.Shape) is { Asset: { Box: { } box } model } asset
      && IsFitting(model, feature) && ScaleOf(model, box.Max - box.Min, size) is { } scale)
    {
      var pivot = new Vector3((box.Min.X + box.Max.X) / 2, box.Min.Y, box.Min.Z);
      var look = _context.LookOf(asset, area.Leaf, PieceContext.SourceOf(feature.Id, 0));
      var position = pivot == Vector3.Zero ? point : point - Vector3.Transform(pivot * scale, rotation);
      piece = piece with { KeyId = asset.KeyId, Variant = look, Position = position, Scale = scale,
        ColorSeed = _context.ColorSeedOf(asset, look, area.Leaf, PieceContext.SourceOf(feature.Id, 0)) };
    }
    _context.Add(piece, feature.SpaceId, new LilPieceSource(EnPieceSource.Feature, null, null, feature.Id));
  }

  /// <summary>Whether an asset can be a feature of this kind and shape.</summary>
  private static bool IsFitting(ThmAsset asset, LilFeature feature) => asset.Kind == EnThmAssetKind.Feature
    && (feature.Kind == EnFeatureKind.Stairs ? AssetRules.FitsStairShape(asset, feature.Shape) : AssetRules.FitsFeatureKind(asset, feature.Kind));

  /// <summary>Scale that makes a model fill a size; null when it can't.</summary>
  private static Vector3? ScaleOf(ThmAsset asset, Vector3 box, Vector3 size)
  {
    if (ScaleAlong(EnThmAxes.X, box.X, size.X) is { } x && ScaleAlong(EnThmAxes.Y, box.Y, size.Y) is { } y && ScaleAlong(EnThmAxes.Z, box.Z, size.Z) is { } z)
      return new Vector3(x, y, z);
    return null;

    float? ScaleAlong(EnThmAxes axis, float own, float wanted) =>
      (asset.Stretch & axis) != 0 ? wanted / own : MathF.Abs(own - wanted) <= SizeTolerance ? 1f : null;
  }
}
