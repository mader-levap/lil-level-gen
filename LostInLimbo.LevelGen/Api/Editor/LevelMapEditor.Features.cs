using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Features: creation with rules, and removal.</summary>
public sealed partial class LevelMapEditor
{
  #region Add features

  /// <summary>
  /// Place a feature: writes a feature cell into every cell of the box (space bounds grow) and clears every
  /// face between two cells of the box to the default (no boundary, no finishes).
  /// </summary>
  /// <remarks>
  /// <para>
  /// Every cell of the box must be <see cref="EnCellFill.Empty"/> (carve first; a feature never replaces a
  /// solid or another feature), and no face inside the box may carry an opening (an opening is never cut
  /// silently).
  /// </para>
  /// <para>
  /// A mounted ladder or rope needs support, by the same rule as wall and ceiling mounts of entities: a
  /// boundary type with <see cref="EnBoundaryFlags.Mountable"/> on the named face, or a solid cell behind it.
  /// A ladder needs it at every cell of the box on the mounted side; a rope at every cell of the box's top
  /// layer. Openings are not considered.
  /// </para>
  /// <para>
  /// Stairs need a shape (<see cref="FeatureKinds.AllowsShape"/>) that suits the box: the direction along its long side, a
  /// U-turn of even width, a spiral on 2 × 2, a straight flight at least 2 layers high. Whether the box fits the rise
  /// between its floors is not checked here, since floors may be written later; the validator reports it
  /// (<see cref="Data.Status.EnIssueCode.MapFeatureRiseUnfit"/>).
  /// </para>
  /// <para>With a passage, the new id is appended to the passage's <c>FeatureIds</c>.</para>
  /// </remarks>
  /// <param name="spec">The feature's caller-set fields.</param>
  /// <returns>The new feature's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or passage is unknown or removed; the box is invalid or outside the coordinate limits; the
  /// kind or mount is undefined or the mount not allowed for the kind (<see cref="FeatureKinds.AllowsMount"/>);
  /// a direction is missing on stairs or ramps, set on another kind, undefined or not cardinal; the shape is undefined or
  /// doesn't suit the kind or the box; the inner box (when given) has a corner not finite, min above max on an axis, or a
  /// corner outside <c>[0, box size]</c>.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// A cell of the box is not empty; an opening has faces inside the box; a mounted ladder or rope has no support;
  /// as drawn (staircases are fitted across their direction between the walls beside them, see <c>DrawnFit</c>), the
  /// feature doesn't fit (<see cref="Data.Status.EnIssueCode.MapFeatureTooNarrow"/>), overlaps a live feature
  /// (<see cref="Data.Status.EnIssueCode.MapFeatureHitsFeature"/>), or overlaps a live entity whose footprint misses its
  /// box (<see cref="Data.Status.EnIssueCode.MapEntityHitsFeature"/>), or spills out of its box into a live reservation's
  /// box (see <c>ReservationRules</c>). Walls written later aren't refused; the
  /// validator reports them.
  /// </exception>
  public int AddFeature(LilFeatureSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var space = GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckFeatureInput(spec);
    var passage = GetLinkedPassage(spec.PassageId, nameof(spec));
    var innerRects = InnerRects(spec.Box);
    CheckFeatureState(space, spec, innerRects);
    var feature = new LilFeature
    {
      Id = Map.Features.Count + 1,
      SpaceId = spec.SpaceId,
      Kind = spec.Kind,
      Box = spec.Box,
      Direction = spec.Direction,
      Mount = spec.Mount,
      Shape = spec.Shape,
      InnerMin = InnerMinOf(spec),
      InnerMax = InnerMaxOf(spec),
    };
    CheckFeatureFit(space, feature);

    // Everything is checked; from here on the call only writes.
    var cellValue = LilCell.OfFeature(feature.Id);
    WriteCells(space, spec.Box, cellValue, null);
    foreach (var rect in innerRects)
    {
      space.FillFaces(rect, default);
      TouchFaces(space, rect);
    }
    Map.Features.Add(feature);
    passage?.FeatureIds.Add(feature.Id);
    return feature.Id;
  }

  /// <summary>Checks of a feature spec that need nothing from the map.</summary>
  private static void CheckFeatureInput(LilFeatureSpec spec)
  {
    const string param = nameof(spec);
    CheckBox(spec.Box, param);
    CheckDefined(spec.Kind, "Feature kind", param);
    CheckDefined(spec.Mount, "Mount", param);
    CheckDefined(spec.Shape, "Feature shape", param);
    if (spec.Direction is { } direction) CheckDefined(direction, "Direction", param);
    if (!MapRules.IsValidFeatureDirection(spec.Kind, spec.Direction))
      throw new ArgumentException(
        $"A {spec.Kind} {(spec.Kind.NeedsDirection() ? "needs a cardinal" : "takes no")} direction; got {spec.Direction?.ToString() ?? "none"}.", param);
    if (!spec.Kind.AllowsMount(spec.Mount))
      throw new ArgumentException($"A {spec.Kind} can't have mount {spec.Mount}.", param);
    if (StairRules.ShapeProblem(spec.Kind, spec.Shape, spec.Box, spec.Direction) is { } problem)
      throw new ArgumentException($"Shape {spec.Shape} doesn't suit the {spec.Kind}: {problem}.", param);
    if (!MapRules.IsValidFeatureInner(spec.Box, InnerMinOf(spec), InnerMaxOf(spec)))
      throw new ArgumentException(
        $"Feature inner box {InnerMinOf(spec)}..{InnerMaxOf(spec)} is invalid: corners must be finite, min at most max on every axis, and within [0, {spec.Box.Size}].",
        param);
  }

  /// <summary>A feature spec's inner minimum corner: as given, or zero (the whole box).</summary>
  private static Vector3 InnerMinOf(LilFeatureSpec spec) => spec.InnerMin ?? Vector3.Zero;

  /// <summary>A feature spec's inner maximum corner: as given, or the box's size (the whole box).</summary>
  private static Vector3 InnerMaxOf(LilFeatureSpec spec) => spec.InnerMax ?? new Vector3(spec.Box.Size.X, spec.Box.Size.Y, spec.Box.Size.Z);

  /// <summary>Empty cells, no opening inside the box, support of a mounted ladder or rope.</summary>
  private void CheckFeatureState(LilSpace space, LilFeatureSpec spec, List<LilFaceRect> innerRects)
  {
    foreach (var cell in spec.Box.Cells())
    {
      var fill = space.GetCell(cell).Fill;
      if (fill != EnCellFill.Empty)
        throw new InvalidOperationException($"Cell {cell} is {fill}; a feature needs empty cells (carve first).");
    }
    foreach (var rect in innerRects)
    {
      foreach (var face in rect.Faces())
      {
        var opening = space.GetFace(face).Opening;
        if (opening != 0) throw new InvalidOperationException($"Opening {opening} has face {face} inside the feature's box.");
      }
    }

    if (spec.Mount == EnMount.None) return;
    foreach (var cell in MapRules.MountedLayer(spec.Box, spec.Mount).Cells())
    {
      if (!MapRules.HasSupport(Map, space, cell, spec.Mount))
        throw new InvalidOperationException($"The {spec.Kind} has no support at mount {spec.Mount} of cell {cell}.");
    }
  }

  /// <summary>
  /// Refuse a feature that, as drawn, doesn't fit between the walls beside it, overlaps a live feature, or overlaps a
  /// live entity whose footprint misses its box (<see cref="FeatureFitRules"/>), or spills into a live reservation's box
  /// (<see cref="ReservationRules"/>), in that order. Its fit reads only faces
  /// outside its box, which adding it doesn't change.
  /// </summary>
  private void CheckFeatureFit(LilSpace space, LilFeature feature)
  {
    var fit = DrawnFit.OfFeature(Map, feature);
    if (!fit.Feasible)
      throw new InvalidOperationException(
        $"The {feature.Kind} doesn't fit between the walls beside it at face {(fit.LimitingFace is { } face ? MapText.Describe(face) : "?")}: its drawn piece would cross a wall's plane, or its inner box reach into a wall.");
    var drawn = (DrawnFit.ToVector(feature.Box.Min) + fit.Shift, DrawnFit.ToVector(feature.Box.Max) + fit.Shift);
    var search = FeatureFitRules.SearchCells(feature.Box, drawn.Item1, drawn.Item2);
    foreach (var id in FeatureFitRules.FeaturesIn(space, search))
    {
      if (FeatureFitRules.DrawnBoxOf(Map, Map.Features[id - 1]) is { } other && FeatureFitRules.BoxesOverlap(drawn, other))
        throw new InvalidOperationException($"The {feature.Kind} would be drawn into feature {id} ({Map.Features[id - 1].Kind}).");
    }

    var candidates = _occupancy.FindCandidates(space.Id, search);
    foreach (var id in candidates.ToArray())
      if (Map.Entities[id - 1].Support == 0) candidates.UnionWith(CarriedOn(id));
    foreach (var id in candidates)
    {
      var entity = Map.Entities[id - 1];
      if (StackingRules.RootOf(Map, entity) is not { } root) continue;
      if (DrawnOverlapRules.Of(Map, entity, Map.EntityTypes[entity.Type], root) is not { } participant) continue;
      if (FeatureFitRules.EntityHits(participant, feature, drawn))
        throw new InvalidOperationException($"The {feature.Kind} would be drawn into live entity {id}.");
    }

    foreach (var id in _occupancy.FindReservationHolders(space.Id, EntityPlacementRules.DrawnCells(feature.Box, drawn.Item1, drawn.Item2)))
    {
      var reservation = Map.Entities[id - 1];
      if (ReservationRules.Of(reservation, Map.EntityTypes[reservation.Type]) is { } keep
          && ReservationRules.SpillHit(keep, feature.Box, drawn.Item1, drawn.Item2) is not null)
        throw new InvalidOperationException($"The {feature.Kind} would be drawn into reservation {id}.");
    }
  }

  /// <summary>The faces between two cells of a box, one rect per inner plane (none along an axis of size 1).</summary>
  private static List<LilFaceRect> InnerRects(LilBox box)
  {
    var rects = new List<LilFaceRect>();
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      var (plane, minU, minV) = FaceAddressing.FromPoint(axis, box.Min);
      var (depth, sizeU, sizeV) = FaceAddressing.FromPoint(axis, box.Size);
      for (var offset = 1; offset < depth; offset++) rects.Add(new LilFaceRect(axis, plane + offset, minU, minV, sizeU, sizeV));
    }
    return rects;
  }

  #endregion

  #region Del features

  /// <summary>
  /// Remove a feature together with every object connected to it through <see cref="EnObjectLinkKind.Bound"/> links
  /// (see <see cref="RemoveBoundGroup"/>). Each removed feature: turns its cells back to <see cref="EnCellFill.Empty"/>
  /// (space bounds shrink; the faces inside its box stay empty, so a builder rebuilds a slab there if it wants one),
  /// drops it from the passage listing it and deletes the pieces sourced from it. A passage that loses an element goes
  /// back to <see cref="EnPassageState.Planned"/>.
  /// </summary>
  /// <param name="id">Id of a live feature.</param>
  /// <returns>The removed objects, sorted by kind, then id; always contains the feature.</returns>
  /// <exception cref="ArgumentException">No such feature, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">A bound opening cannot be removed (a portal lies in it); nothing changed.</exception>
  public IReadOnlyList<LilMapObjectRef> RemoveFeature(int id)
  {
    GetLive(Map.Features, id, "Feature", nameof(id));
    return RemoveBoundGroup(LilMapObjectRef.Feature(id));
  }

  /// <summary>Remove one live feature; links are left to the caller.</summary>
  private void RemoveSingleFeature(LilFeature feature)
  {
    var id = feature.Id;
    var space = Map.Spaces[feature.SpaceId - 1];
    var cellValue = LilCell.OfFeature(id);
    WriteCells(space, feature.Box, LilCell.Empty, cellValue);
    UnlinkFromListingPassage(passage => passage.FeatureIds, id);
    DeletePieces(EnPieceSource.Feature, id);
    feature.Removed = true;
  }

  #endregion
}
