using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using static System.FormattableString;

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
  /// <para>
  /// With a passage, the new id is appended to the passage's <c>FeatureIds</c>. On a passage already
  /// <see cref="EnPassageState.Realized"/>, the feature must fit the passage's kind (see
  /// <see cref="MarkPassageRealized"/>); a planned passage takes any.
  /// </para>
  /// </remarks>
  /// <param name="spec">The feature's caller-set fields.</param>
  /// <returns>The new feature's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space or passage is unknown or removed; the box is invalid or outside the coordinate limits; the
  /// kind or mount is undefined or the mount not allowed for the kind (<see cref="FeatureKinds.AllowsMount"/>);
  /// a direction is missing on stairs or ramps, set on another kind, undefined or not cardinal; the shape is undefined or
  /// doesn't suit the kind or the box; the outer box is invalid (see <see cref="LilFeatureSpec.OuterMin"/>); the
  /// inner box has a corner not finite, min above max on an axis, or a corner outside the outer box.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// <see cref="FindFeatureConflicts"/> reports something: the feature doesn't fit its realized passage; a cell of the
  /// box is not empty; an opening has faces inside the box; a mounted ladder or rope has no support; as drawn
  /// (staircases are fitted across their direction between the walls beside them, wall ladders with a size of their own
  /// off their wall and along it, see <c>DrawnFit</c>), the feature doesn't fit, overlaps a live feature, overlaps a
  /// live entity whose footprint misses its box, or spills out of its box into a live reservation's box. The message
  /// joins every issue's message. Walls written later aren't refused; the validator reports them.
  /// </exception>
  public int AddFeature(LilFeatureSpec spec)
  {
    var (space, feature, passage) = CheckFeatureSpec(spec);
    var conflicts = CollectFeatureConflicts(space, feature, passage);
    if (conflicts.Count > 0)
      throw new InvalidOperationException(string.Join(" ", conflicts.Select(issue => issue.Message)));

    // Everything is checked; from here on the call only writes.
    var cellValue = LilCell.OfFeature(feature.Id);
    WriteCells(space, feature.Box, cellValue, null);
    foreach (var rect in InnerRects(feature.Box))
    {
      space.FillFaces(rect, default);
      TouchFaces(space, rect);
    }
    Map.Features.Add(feature);
    passage?.FeatureIds.Add(feature.Id);
    return feature.Id;
  }

  /// <summary>
  /// The reasons <see cref="AddFeature"/> would refuse a spec with valid input, as issues with the validator's codes,
  /// without changing the map. Lets builders try a spot without exceptions. Empty exactly when <see cref="AddFeature"/>
  /// would succeed. Deterministic.
  /// </summary>
  /// <remarks>
  /// In this order (the proposed feature has no id, so it is never a subject):
  /// <list type="number">
  /// <item><see cref="EnIssueCode.MapPassageRealizationMismatch"/>: its passage is realized and the feature doesn't fit
  /// the passage's kind (subject: the passage);</item>
  /// <item><see cref="EnIssueCode.MapFeatureBoxNotFilled"/>: the first cell of the box, in (Z, Y, X) order, that isn't
  /// empty (subject: the cell);</item>
  /// <item><see cref="EnIssueCode.MapFeatureInnerFaceNotEmpty"/>: the first face inside the box that carries an
  /// opening (subjects: the opening, the face);</item>
  /// <item><see cref="EnIssueCode.MapFeatureMountUnsupported"/>: for a mounted ladder or rope, the first cell of its
  /// mounted layer without support (subject: the cell);</item>
  /// <item><see cref="EnIssueCode.MapFeatureTooNarrow"/>: it can't be drawn between the walls beside it (subject: the
  /// limiting side's face, when known); the list ends here, as there is no drawn box;</item>
  /// <item><see cref="EnIssueCode.MapFeatureHitsFeature"/>: one per live feature its drawn box overlaps, ascending id
  /// (subject: that feature);</item>
  /// <item><see cref="EnIssueCode.MapEntityHitsFeature"/>: one per live entity, ascending id (subject: that entity): a
  /// non-reservation entity whose drawn box it overlaps, the entity's root's footprint missing its box; or a
  /// reservation whose box its drawn box spills into, out of its own box.</item>
  /// </list>
  /// The first five are independent, so each is reported when it applies (the fit reads only faces outside the box).
  /// Not checked, as for <see cref="AddFeature"/>: the rise between floors
  /// (<see cref="EnIssueCode.MapFeatureRiseUnfit"/>), which the validator reports.
  /// </remarks>
  /// <param name="spec">The feature's caller-set fields.</param>
  /// <returns>The issues, in the order above; empty when the feature can be added.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The input is invalid, as for <see cref="AddFeature"/>.</exception>
  public IReadOnlyList<LilIssue> FindFeatureConflicts(LilFeatureSpec spec)
  {
    var (space, feature, passage) = CheckFeatureSpec(spec);
    return CollectFeatureConflicts(space, feature, passage);
  }

  /// <summary>
  /// Check a feature spec's input (throwing <see cref="ArgumentException"/>s as <see cref="AddFeature"/> documents) and
  /// build the feature it would add, with the next id.
  /// </summary>
  private (LilSpace Space, LilFeature Feature, LilPassage? Passage) CheckFeatureSpec(LilFeatureSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    var space = GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckFeatureInput(spec);
    var passage = GetLinkedPassage(spec.PassageId, nameof(spec));
    var outerMin = spec.OuterMin ?? Vector3.Zero;
    var outerMax = spec.OuterMax ?? DrawnFit.ToVector(spec.Box.Size);
    var feature = new LilFeature
    {
      Id = Map.Features.Count + 1,
      SpaceId = spec.SpaceId,
      Kind = spec.Kind,
      Box = spec.Box,
      Direction = spec.Direction,
      Mount = spec.Mount,
      Shape = spec.Shape,
      OuterMin = outerMin,
      OuterMax = outerMax,
      InnerMin = spec.InnerMin ?? outerMin,
      InnerMax = spec.InnerMax ?? outerMax,
    };
    if (!MapRules.IsValidFeatureOuter(feature))
      throw new ArgumentException($"The {spec.Kind} has an invalid {MapText.DescribeOuter(feature)}.", nameof(spec));
    if (!MapRules.IsValidFeatureInner(feature))
      throw new ArgumentException(
        Invariant($"Feature inner box {feature.InnerMin}..{feature.InnerMax} is invalid: corners must be finite, min at most max on every axis, and ") +
          Invariant($"within the outer box {outerMin}..{outerMax}."),
        nameof(spec));
    return (space, feature, passage);
  }

  /// <summary>The reasons a checked feature can't be added, in <see cref="FindFeatureConflicts"/>'s order.</summary>
  private IReadOnlyList<LilIssue> CollectFeatureConflicts(LilSpace space, LilFeature feature, LilPassage? passage)
  {
    var issues = new IssueCollector();
    if (passage is { State: EnPassageState.Realized } && PassageRealization.FindFeatureProblem(passage, feature) is { } misfit)
      issues.Error(EnIssueCode.MapPassageRealizationMismatch, DescribeMisfit(passage, misfit), LilIssueSubject.Passage(passage.Id));
    CollectFeatureState(space, feature, issues);
    CollectFeatureFit(space, feature, issues);
    return issues.ToResult().Issues;
  }

  /// <summary>
  /// Checks of a feature spec that need nothing from the map; its outer and inner boxes aside, which are checked on the
  /// feature built from it.
  /// </summary>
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
  }

  /// <summary>
  /// The first non-empty cell of the box, the first face inside it with an opening, and the first unsupported cell of a
  /// mounted ladder's or rope's mounted layer: one issue each.
  /// </summary>
  private void CollectFeatureState(LilSpace space, LilFeature feature, IssueCollector issues)
  {
    foreach (var cell in feature.Box.Cells())
    {
      var fill = space.GetCell(cell).Fill;
      if (fill == EnCellFill.Empty) continue;
      issues.Error(EnIssueCode.MapFeatureBoxNotFilled, $"Cell {MapText.Format(cell)} is {fill}; a feature needs empty cells (carve first).",
        LilIssueSubject.Cell(space.Id, cell));
      break;
    }
    if (FirstOpeningInside(space, feature.Box) is var (opening, face))
      issues.Error(EnIssueCode.MapFeatureInnerFaceNotEmpty, Invariant($"Opening {opening} has face {MapText.Describe(face)} inside the feature's box."),
        LilIssueSubject.Opening(opening), LilIssueSubject.Face(space.Id, face));

    if (feature.Mount == EnMount.None) return;
    foreach (var cell in MapRules.MountedLayer(feature.Box, feature.Mount).Cells())
    {
      if (MapRules.HasSupport(Map, space, cell, feature.Mount)) continue;
      issues.Error(EnIssueCode.MapFeatureMountUnsupported, $"The {feature.Kind} has no support at mount {feature.Mount} of cell {MapText.Format(cell)}.",
        LilIssueSubject.Cell(space.Id, cell));
      break;
    }
  }

  /// <summary>The first face inside a box (<see cref="InnerRects"/> order) that carries an opening, with the opening's id; null when none.</summary>
  private static (int Opening, LilFaceRef Face)? FirstOpeningInside(LilSpace space, LilBox box)
  {
    foreach (var rect in InnerRects(box))
      foreach (var face in rect.Faces())
      {
        var opening = space.GetFace(face).Opening;
        if (opening != 0) return (opening, face);
      }
    return null;
  }

  /// <summary>
  /// The feature as drawn (<see cref="FeatureFitRules"/>, <see cref="ReservationRules"/>): an infeasible fit
  /// (<see cref="EnIssueCode.MapFeatureTooNarrow"/>, which ends the checks), then one
  /// <see cref="EnIssueCode.MapFeatureHitsFeature"/> per live feature it overlaps, then one
  /// <see cref="EnIssueCode.MapEntityHitsFeature"/> per live entity it overlaps (an entity whose footprint misses its box)
  /// or spills into (a reservation), each ascending id. Its fit reads only faces outside its box, which adding it
  /// doesn't change.
  /// </summary>
  private void CollectFeatureFit(LilSpace space, LilFeature feature, IssueCollector issues)
  {
    var fit = DrawnFit.OfFeature(Map, feature);
    if (!fit.Feasible)
    {
      var message = $"The {feature.Kind} doesn't fit between the walls beside it at face " +
        $"{(fit.LimitingFace is { } limit ? MapText.Describe(limit) : "?")}: its drawn piece would cross a wall's plane, or its inner box reach into a wall.";
      if (fit.LimitingFace is { } face) issues.Error(EnIssueCode.MapFeatureTooNarrow, message, LilIssueSubject.Face(space.Id, face));
      else issues.Error(EnIssueCode.MapFeatureTooNarrow, message);
      return;
    }
    var drawn = DrawnFit.DrawnBox(feature, fit);
    var search = FeatureFitRules.SearchCells(feature.Box, drawn.Min, drawn.Max);
    foreach (var id in FeatureFitRules.FeaturesIn(space, search))
    {
      var other = Map.Features[id - 1];
      if (FeatureFitRules.DrawnBoxOf(Map, other) is { } otherDrawn && FeatureFitRules.BoxesOverlap(drawn, otherDrawn))
        issues.Error(EnIssueCode.MapFeatureHitsFeature,
          Invariant($"The {feature.Kind} would be drawn into feature {id} ({other.Kind})."), LilIssueSubject.Feature(id));
    }

    // Entities and reservations in one ascending list: (id, whether a reservation).
    var hits = new SortedDictionary<int, bool>();
    var candidates = _occupancy.FindCandidates(space.Id, search);
    foreach (var id in candidates.ToArray())
      if (Map.Entities[id - 1].Support == 0) candidates.UnionWith(CarriedOn(id));
    foreach (var id in candidates)
    {
      if (ParticipantOf(id) is not { } participant) continue;
      if (FeatureFitRules.EntityHits(participant, feature, drawn)) hits.Add(id, false);
    }
    foreach (var id in _occupancy.FindReservationHolders(space.Id, EntityPlacementRules.DrawnCells(feature.Box, drawn.Min, drawn.Max)))
    {
      var reservation = Map.Entities[id - 1];
      if (ReservationRules.Of(reservation, Map.EntityTypes[reservation.Type]) is { } keep
          && ReservationRules.SpillHit(keep, feature.Box, drawn.Min, drawn.Max) is not null)
        hits[id] = true;
    }
    foreach (var (id, isReservation) in hits)
      issues.Error(EnIssueCode.MapEntityHitsFeature,
        isReservation
          ? Invariant($"The {feature.Kind} would be drawn into reservation {id}.")
          : Invariant($"The {feature.Kind} would be drawn into live entity {id}."),
        LilIssueSubject.Entity(id));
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
