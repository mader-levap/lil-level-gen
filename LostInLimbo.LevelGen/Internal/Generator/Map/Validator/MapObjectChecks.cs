using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Stage 3 of map validation, second part: rules about map objects: openings, features, passages, portals, the
/// area tree, ownership, entities and their collision, object links, pieces and the order of id lists. Runs
/// after <see cref="MapGeometryChecks"/>, only on maps that passed stages 1 and 2 (<see cref="MapIntegrity"/>),
/// so references may be indexed without checks.
/// </summary>
/// <remarks>
/// Live objects are checked. An object with an undefined enum value is reported once
/// (<see cref="EnIssueCode.MapEnumUndefined"/>) and skipped by the rules that depend on that value. Scans run
/// in canonical order (objects by id, spaces by id, chunks in (Z, Y, X) key order, faces in chunk index
/// order), so the issues and which survive the per-code cap are the same for the same map. Read-only and
/// deterministic.
/// </remarks>
internal static partial class MapObjectChecks
{
  /// <summary>Runs every object check.</summary>
  /// <param name="map">Map that passed stages 1 and 2 without errors.</param>
  /// <param name="options">Validator options (the minimum opening and stairs sizes).</param>
  /// <param name="isFinished">Whether nothing is built anymore, so every required passage must be there.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked between checks, once per chunk and once per object in scans.</param>
  /// <exception cref="OperationCanceledException">The token was canceled.</exception>
  public static void Check(LilMap map, CnfValidMapOpt options, bool isFinished, IssueCollector issues, CancellationToken cancellationToken)
  {
    MapChecks.RunChecks(
      map,
      issues,
      cancellationToken,
      CheckOpeningValues,
      CheckOpeningRects,
      CheckOpeningInsetCover,
      (m, i, c) => CheckOpeningClearance(m, options, i, c),
      CheckOpeningFaceReferences,
      CheckFeatures,
      (m, i, c) => CheckFeatureFits(m, options, i, c),
      (m, i, c) => CheckPassages(m, isFinished, i, c),
      CheckPassageLinks,
      CheckPassageOpeningPlaces,
      CheckPortals,
      CheckPortalPassages,
      CheckAreaTree,
      CheckDegeneration,
      CheckWear,
      CheckAreaContents,
      CheckAreaBounds,
      CheckOwnership,
      CheckEntities,
      CheckEntityCollisions,
      CheckObjectLinks,
      CheckPieces,
      CheckIdListOrder);
  }

  #region Openings

  /// <summary>Enums, kind vs axis, who may pass, locks, inset, frame and dressings of every live opening.</summary>
  private static void CheckOpeningValues(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      var subject = LilIssueSubject.Opening(opening.Id);
      var kindDefined = CheckEnum(opening.Kind, new FieldName("Opening", opening.Id, "Kind"), subject, issues);
      var passDefined = CheckEnum(opening.PassableFrom, new FieldName("Opening", opening.Id, "PassableFrom"), subject, issues);
      CheckEnum(opening.Front, new FieldName("Opening", opening.Id, "Front"), subject, issues);

      if (kindDefined && opening.Rect.IsWithinLimits && !opening.Kind.FitsAxis(opening.Rect.Axis))
        issues.Error(EnIssueCode.MapOpeningKindAxisMismatch,
          Invariant($"Opening {opening.Id} is a {opening.Kind} on {opening.Rect.Axis} faces."), subject, LilIssueSubject.Faces(opening.SpaceId, opening.Rect));

      CheckLocks(opening, subject, issues);
      if (kindDefined && passDefined
          && MapRules.FindPassProblem(opening.Kind, opening.PassableFrom, opening.Locks.Count > 0, opening.Secret) is { } passProblem)
        issues.Error(EnIssueCode.MapOpeningPassInvalid, Invariant($"Opening {opening.Id}: {passProblem}"), subject);

      // A non-finite inset, frame, frame protrusion or dressing depth is reported as MapFloatNotFinite; a rect outside the limits as MapGeometryOutOfLimits.
      var inset = opening.Inset;
      var finite = FloatChecks.IsFinite(inset);
      if (finite && opening.Rect.IsValid && !inset.IsValidFor(opening.Rect))
        issues.Error(EnIssueCode.MapOpeningInsetInvalid,
          Invariant($"Opening {opening.Id} Inset {inset} has a negative margin or leaves no clear area in {opening.Rect}."), subject);
      else if (finite && FloatChecks.IsFinite(opening.Frame) && !MapRules.IsValidFrame(opening.Frame, inset)) // against a sound inset only
        issues.Error(EnIssueCode.MapOpeningFrameInvalid,
          Invariant($"Opening {opening.Id} Frame {opening.Frame} must be at least 0 and at most its Inset {inset} on every side."), subject);
      if (float.IsFinite(opening.FrameProtrusion) && !MapRules.IsValidFrameProtrusion(opening.FrameProtrusion))
        issues.Error(EnIssueCode.MapOpeningFrameInvalid,
          Invariant($"Opening {opening.Id} FrameProtrusion {opening.FrameProtrusion} must be at least 0 and below {MapRules.MaxFrameProtrusion} m."), subject);
      if (opening.Secret && (opening.DressingFront != 0 || opening.DressingBack != 0))
        issues.Error(EnIssueCode.MapOpeningDressingInvalid,
          Invariant($"Opening {opening.Id} is secret, but has a dressing; its disguise is the opening asset."), subject);
      CheckDressingDepth(opening, opening.DressingFront, opening.DressingFrontDepth, "DressingFrontDepth", subject, issues);
      CheckDressingDepth(opening, opening.DressingBack, opening.DressingBackDepth, "DressingBackDepth", subject, issues);
    }
  }

  /// <summary>The depth of a dressing lies in its range, and is 0 without one (a non-finite one is reported by the geometry checks).</summary>
  private static void CheckDressingDepth(LilOpening opening, int dressing, float depth, string field, LilIssueSubject subject, IssueCollector issues)
  {
    if (!float.IsFinite(depth) || MapRules.IsValidDressingDepth(depth, hasDressing: dressing != 0)) return;
    issues.Error(EnIssueCode.MapOpeningDressingInvalid,
      Invariant($"Opening {opening.Id} {field} {depth} must be at least 0 and below {MapRules.MaxDressingDepth} m, and 0 without a dressing."), subject);
  }

  /// <summary>Lock types defined; locks strictly ascending by type, then POI (sorted, no duplicates).</summary>
  private static void CheckLocks(LilOpening opening, LilIssueSubject subject, IssueCollector issues)
  {
    var locks = opening.Locks;
    for (var index = 0; index < locks.Count; index++)
    {
      CheckEnum(locks[index].Type, new FieldName("Opening", opening.Id, Invariant($"lock {index} Type")), subject, issues);
      if (index == 0 || MapRules.CompareLocks(locks[index - 1], locks[index]) < 0) continue;
      issues.Error(EnIssueCode.MapOpeningLocksNotSorted,
        Invariant($"Opening {opening.Id} lock {index} ({locks[index].Type} on {locks[index].RequiresPoi}) does not follow ") +
          Invariant($"lock {index - 1} ({locks[index - 1].Type} on {locks[index - 1].RequiresPoi}); locks are sorted by type, then POI, without repeats."),
        subject);
      return; // one issue per opening
    }
  }

  /// <summary>
  /// Every live opening's rect lies within its space's bounds, and its faces reference it, block movement and
  /// share one boundary type (one issue per rule and opening, naming the first bad face).
  /// </summary>
  private static void CheckOpeningRects(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var rect = opening.Rect;
      if (!rect.IsWithinLimits) continue; // reported by the geometry checks
      var space = map.Spaces[opening.SpaceId - 1];
      var subject = LilIssueSubject.Opening(opening.Id);
      var rectSubject = LilIssueSubject.Faces(space.Id, rect);
      var name = Invariant($"Opening {opening.Id}");

      // A space without bounds is reported by the geometry checks.
      if (space.Bounds is { } bounds && !MapRules.IsRectInBounds(rect, bounds))
        issues.Error(EnIssueCode.MapOpeningOutsideSpaceBounds,
          Invariant($"{name} Rect {rect} lies outside the bounds of space {space.Id} ({bounds})."), subject, rectSubject);

      var accessor = space.CreateAccessor();
      LilFaceRef? unreferenced = null, notBlocking = null, mixed = null;
      ushort? firstBoundary = null;
      foreach (var faceRef in rect.Faces())
      {
        var face = accessor.GetFace(faceRef);
        if (face.Opening != opening.Id) unreferenced ??= faceRef;
        if ((map.BoundaryTypes[face.BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) == 0) notBlocking ??= faceRef;
        if (firstBoundary is { } first && first != face.BoundaryType) mixed ??= faceRef;
        firstBoundary ??= face.BoundaryType;
      }

      if (unreferenced is { } missing)
        issues.Error(EnIssueCode.MapOpeningFaceMismatch,
          Invariant($"Face {Describe(missing)} of {name}'s rect references opening {accessor.GetFace(missing).Opening} instead."),
          subject, rectSubject, LilIssueSubject.Face(space.Id, missing));
      if (notBlocking is { } open)
        issues.Error(EnIssueCode.MapOpeningFaceNotBlocking,
          $"Face {Describe(open)} of {name} has boundary type {accessor.GetFace(open).BoundaryType}, which does not block movement.",
          subject, rectSubject, LilIssueSubject.Face(space.Id, open));
      if (mixed is { } other)
        issues.Error(EnIssueCode.MapOpeningMixedBoundaryTypes,
          $"Face {Describe(other)} of {name} has boundary type {accessor.GetFace(other).BoundaryType}; the rect's first face has {firstBoundary}.",
          subject, rectSubject, LilIssueSubject.Face(space.Id, other));
    }
  }

  /// <summary>
  /// Every live opening's inset reaches at least past what perpendicular boundaries cover of its rect
  /// (<see cref="OpeningTrims"/>), within <see cref="MapTolerances.PositionEpsilon"/>; a warning naming the short edges
  /// otherwise. A plain hole has no frame (it is the missing face), so it is skipped; so is a doorway's bottom, its threshold,
  /// which may lie below the higher of two floors by design. Openings with a rect outside the limits or an invalid inset
  /// are reported elsewhere and skipped.
  /// </summary>
  private static void CheckOpeningInsetCover(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var (rect, inset) = (opening.Rect, opening.Inset);
      if (OpeningTrims.IsHole(opening) || !rect.IsWithinLimits || !rect.IsValid || !inset.IsValidFor(rect)) continue;
      var space = map.Spaces[opening.SpaceId - 1];
      var trim = OpeningTrims.Of(map, space, rect);
      var shortEdges = new List<string>(4);
      AddShortEdge(shortEdges, "MinU", inset.MinU, trim.MinU);
      AddShortEdge(shortEdges, "MaxU", inset.MaxU, trim.MaxU);
      if (opening.Kind != EnOpeningKind.Doorway) AddShortEdge(shortEdges, "MinV", inset.MinV, trim.MinV);
      AddShortEdge(shortEdges, "MaxV", inset.MaxV, trim.MaxV);
      if (shortEdges.Count == 0) continue;
      issues.Warn(EnIssueCode.MapOpeningInsetCovered,
        Invariant($"Opening {opening.Id} Inset {inset} is smaller than what perpendicular boundaries cover of its rect {rect}: ") +
          $"{string.Join(", ", shortEdges)}.",
        LilIssueSubject.Opening(opening.Id), LilIssueSubject.Faces(space.Id, rect));
    }
  }

  /// <summary>
  /// Every run of measured openings (<see cref="OpeningClearance"/>) has at least the clear size its kind needs
  /// (<see cref="MinimumSize"/>); one error per run that falls short.
  /// </summary>
  private static void CheckOpeningClearance(LilMap map, CnfValidMapOpt options, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var run in OpeningClearance.Runs(map))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var first = run[0].Opening;
      var (minWidth, minHeight) = MinimumSize(options, first.Kind, first.Rect.SizeV);
      if (minWidth <= 0 && minHeight <= 0) continue; // disabled
      var (width, height) = OpeningClearance.Of(run);
      if (width >= minWidth - MapTolerances.PositionEpsilon && height >= minHeight - MapTolerances.PositionEpsilon) continue;
      var ids = string.Join(", ", run.Select(part => part.Opening.Id));
      var what = run.Count == 1 ? $"Opening {ids} ({first.Kind})" : $"Openings {ids} ({first.Kind}, joined)";
      var subjects = new List<LilIssueSubject>(run.Count * 2);
      foreach (var part in run) subjects.Add(LilIssueSubject.Opening(part.Opening.Id));
      foreach (var part in run) subjects.Add(LilIssueSubject.Faces(part.Opening.SpaceId, part.Opening.Rect));
      issues.Error(EnIssueCode.MapOpeningTooSmall,
        Invariant($"{what}: clear {width:0.00} × {height:0.00} m is below {minWidth:0.00} × {minHeight:0.00} m."),
        subjects.ToArray());
    }
  }

  /// <summary>
  /// The least clear width and height of an opening kind: glass for a window; a walking size for a doorway or arch
  /// two or more rows high; a crawling size for one a row high (a crawlspace), a hatch, a vent or a hole.
  /// </summary>
  /// <param name="options">Options with the minimums.</param>
  /// <param name="kind">Opening kind.</param>
  /// <param name="rows">Height of the opening's rect in rows.</param>
  /// <returns>Width and height, meters.</returns>
  internal static (float Width, float Height) MinimumSize(CnfValidMapOpt options, EnOpeningKind kind, int rows) => kind switch
  {
    EnOpeningKind.Window => (options.MinWindowGlass, options.MinWindowGlass),
    EnOpeningKind.Doorway or EnOpeningKind.Arch when rows > 1 => (options.MinWalkWidth, options.MinWalkHeight),
    _ => (options.MinCrawlSize, options.MinCrawlSize),
  };

  /// <summary>Add an edge's description when its margin falls short of its trim by more than the position epsilon.</summary>
  private static void AddShortEdge(List<string> edges, string name, float margin, float trim)
  {
    if (margin < trim - MapTolerances.PositionEpsilon) edges.Add(Invariant($"{name} {margin} < {trim}"));
  }

  /// <summary>No face outside an opening's rect, or in another space, references the opening.</summary>
  private static void CheckOpeningFaceReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        for (var faceIndex = 0; faceIndex < ChunkAddressing.FacesPerChunk; faceIndex++)
        {
          var openingId = chunk.Faces[faceIndex].Opening;
          if (openingId == 0) continue;
          var opening = map.Openings[openingId - 1];
          var faceRef = chunk.FaceRefAt(faceIndex);
          if (opening.SpaceId == space.Id && opening.Rect.Contains(faceRef)) continue;
          issues.Error(EnIssueCode.MapOpeningFaceMismatch,
            Invariant($"Face {Describe(faceRef)} of space {space.Id} references opening {openingId}, whose rect {opening.Rect} ") +
              Invariant($"lies in space {opening.SpaceId}."),
            LilIssueSubject.Opening(openingId), LilIssueSubject.Face(space.Id, faceRef));
        }
      }
    }
  }

  #endregion

  #region Features

  /// <summary>
  /// Enums, outer and inner box, direction, mount and mount support of every live feature; its shape against its kind
  /// and box, and for a staircase whose direction and shape are sound, the rise between its floors
  /// (<see cref="StairRules"/>).
  /// </summary>
  private static void CheckFeatures(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var feature in MapObjects.Live(map.Features))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Feature(feature.Id);
      var kindDefined = CheckEnum(feature.Kind, new FieldName("Feature", feature.Id, "Kind"), subject, issues);
      var mountDefined = CheckEnum(feature.Mount, new FieldName("Feature", feature.Id, "Mount"), subject, issues);
      var directionDefined = feature.Direction is not { } direction
        || CheckEnum(direction, new FieldName("Feature", feature.Id, "Direction"), subject, issues);
      var shapeDefined = CheckEnum(feature.Shape, new FieldName("Feature", feature.Id, "Shape"), subject, issues);
      if (!kindDefined) continue;
      if (!MapRules.IsValidFeatureOuter(feature))
        issues.Error(EnIssueCode.MapFeatureOuterInvalid,
          Invariant($"Feature {feature.Id} ({feature.Kind}) has an invalid {MapText.DescribeOuter(feature)}."), subject);
      else if (!MapRules.IsValidFeatureInner(feature))
        issues.Error(EnIssueCode.MapFeatureInnerInvalid,
          Invariant($"Feature {feature.Id} has inner box {feature.InnerMin}..{feature.InnerMax}; corners must be finite, min at most max on every axis, and ") +
            Invariant($"within its outer box {feature.OuterMin}..{feature.OuterMax}."), subject);

      var directionValid = false;
      if (directionDefined)
      {
        var needs = feature.Kind.NeedsDirection();
        directionValid = MapRules.IsValidFeatureDirection(feature.Kind, feature.Direction);
        if (!directionValid)
          issues.Error(EnIssueCode.MapFeatureDirectionInvalid,
            Invariant($"Feature {feature.Id} ({feature.Kind}) has Direction {feature.Direction?.ToString() ?? "null"}; ") +
              $"{(needs ? "stairs and ramps need a cardinal direction" : "only stairs and ramps take a direction")}.", subject);
      }
      if (shapeDefined) CheckFeatureShape(map, feature, directionValid, subject, issues);

      if (!mountDefined) continue;
      if (!feature.Kind.AllowsMount(feature.Mount))
      {
        issues.Error(EnIssueCode.MapFeatureMountInvalid, Invariant($"Feature {feature.Id} ({feature.Kind}) can't have mount {feature.Mount}."), subject);
        continue;
      }
      if (feature.Mount != EnMount.None && feature.Box.IsWithinLimits)
        CheckFeatureSupport(map, feature, subject, issues);
    }
  }

  /// <summary>
  /// Every live feature as drawn (<see cref="FeatureFitRules"/>; those that can't be fitted are skipped):
  /// <see cref="EnIssueCode.MapFeatureTooNarrow"/> when it doesn't fit between the walls beside it (subjects: the
  /// feature, the face of the limiting side), else <see cref="EnIssueCode.MapFeatureHitsFeature"/> with each earlier
  /// feature that takes part, has a cell in its drawn cells grown by one cell and whose drawn box overlaps its own
  /// (subjects: the feature, the earlier one). In id order, so each pair is reported once, at the later id. A staircase
  /// that fits, with a shape that suits it, also has flights wide enough to walk on
  /// (<see cref="EnIssueCode.MapFeatureWidthTooSmall"/>, <see cref="CnfValidMapOpt.MinWalkWidth"/>).
  /// </summary>
  private static void CheckFeatureFits(LilMap map, CnfValidMapOpt options, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var feature in MapObjects.Live(map.Features))
    {
      cancellationToken.ThrowIfCancellationRequested();
      if (!FeatureFitRules.IsFittable(map, feature)) continue;
      var subject = LilIssueSubject.Feature(feature.Id);
      var fit = DrawnFit.OfFeature(map, feature);
      if (!fit.Feasible)
      {
        var faceSubjects = fit.LimitingFace is { } face ? new[] { LilIssueSubject.Face(feature.SpaceId, face) } : [];
        issues.Error(EnIssueCode.MapFeatureTooNarrow,
          Invariant($"Feature {feature.Id} ({feature.Kind}) doesn't fit between the walls beside it: its drawn piece would cross a wall's plane, or its ") +
            "inner box reach into a wall.",
          [subject, .. faceSubjects]);
        continue;
      }

      if (DrawnFit.VisibleFlightWidth(feature, fit) is { } width && width < options.MinWalkWidth - MapTolerances.PositionEpsilon
          && EnumBytes.IsDefined(feature.Shape) && StairRules.ShapeProblem(feature.Kind, feature.Shape, feature.Box, feature.Direction) is null)
        issues.Error(EnIssueCode.MapFeatureWidthTooSmall,
          Invariant($"Feature {feature.Id} ({feature.Shape} stairs) shows {width:0.###} m of width per flight between the walls beside it; at least ") +
            Invariant($"{options.MinWalkWidth:0.###} m is needed."), subject);

      var drawn = DrawnFit.DrawnBox(feature, fit);
      var space = map.Spaces[feature.SpaceId - 1];
      foreach (var id in FeatureFitRules.FeaturesIn(space, FeatureFitRules.SearchCells(feature.Box, drawn.Min, drawn.Max)))
      {
        if (id >= feature.Id) continue;
        var other = map.Features[id - 1];
        if (FeatureFitRules.DrawnBoxOf(map, other) is { } otherDrawn && FeatureFitRules.BoxesOverlap(drawn, otherDrawn))
          issues.Error(EnIssueCode.MapFeatureHitsFeature, Invariant($"Feature {feature.Id} ({feature.Kind}) would be drawn into feature {id} ({other.Kind})."),
            subject, LilIssueSubject.Feature(id));
      }
    }
  }

  /// <summary>
  /// The shape suits the kind and the box (<see cref="EnIssueCode.MapFeatureShapeInvalid"/>); then a staircase with a
  /// valid direction and a box within the limits fits the rise between its floors
  /// (<see cref="EnIssueCode.MapFeatureRiseUnfit"/>). One issue each at most.
  /// </summary>
  private static void CheckFeatureShape(LilMap map, LilFeature feature, bool directionValid, LilIssueSubject subject, IssueCollector issues)
  {
    if (StairRules.ShapeProblem(feature.Kind, feature.Shape, feature.Box, feature.Direction) is { } shapeProblem)
    {
      issues.Error(EnIssueCode.MapFeatureShapeInvalid, Invariant($"Feature {feature.Id} ({feature.Kind}, {feature.Shape}): {shapeProblem}."), subject);
      return;
    }
    if (feature.Kind != EnFeatureKind.Stairs || !directionValid || !feature.Box.IsWithinLimits) return;
    if (StairRules.RiseProblem(map, feature) is { } riseProblem)
      issues.Error(EnIssueCode.MapFeatureRiseUnfit, Invariant($"Feature {feature.Id} ({feature.Shape} stairs): {riseProblem}."), subject);
  }

  /// <summary>A mounted ladder or rope has support at every cell of its mounted layer (one issue, naming the first bad cell).</summary>
  private static void CheckFeatureSupport(LilMap map, LilFeature feature, LilIssueSubject subject, IssueCollector issues)
  {
    var space = map.Spaces[feature.SpaceId - 1];
    foreach (var cell in MapRules.MountedLayer(feature.Box, feature.Mount).Cells())
    {
      if (MapRules.HasSupport(map, space, cell, feature.Mount)) continue;
      issues.Error(EnIssueCode.MapFeatureMountUnsupported,
        Invariant($"Feature {feature.Id} ({feature.Kind}) has no support at mount {feature.Mount} of cell {Format(cell)}."),
        subject, LilIssueSubject.Cell(space.Id, cell));
      return;
    }
  }

  #endregion

  #region Passages

  /// <summary>
  /// Enums, direction, secrecy, opening sides and realization of every live passage; in a finished map, a required one must be
  /// realized.
  /// </summary>
  private static void CheckPassages(LilMap map, bool isFinished, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Passage(passage.Id);
      var kindDefined = CheckEnum(passage.Kind, new FieldName("Passage", passage.Id, "Kind"), subject, issues);
      var directionDefined = CheckEnum(passage.Direction, new FieldName("Passage", passage.Id, "Direction"), subject, issues);
      CheckEnum(passage.State, new FieldName("Passage", passage.Id, "State"), subject, issues);

      if (kindDefined && directionDefined && !passage.Kind.AllowsDirection(passage.Direction))
        issues.Error(EnIssueCode.MapPassageDirectionInvalid,
          Invariant($"Passage {passage.Id} is a {passage.Direction} {passage.Kind}, which that kind doesn't allow."), subject);

      foreach (var openingId in passage.OpeningIds)
      {
        var opening = map.Openings[openingId - 1];
        var openingSubject = LilIssueSubject.Opening(openingId);
        if (passage.Secret && !opening.Secret)
          issues.Error(EnIssueCode.MapPassageSecretOpeningVisible,
            Invariant($"Passage {passage.Id} is secret, but its opening {openingId} is not."), subject, openingSubject);
        if (kindDefined && directionDefined && opening.Rect.IsWithinLimits && EnumBytes.IsDefined(opening.PassableFrom)
            && MapRules.FindOpeningSideProblem(map, map.Spaces[opening.SpaceId - 1], opening.Rect, opening.PassableFrom, passage) is { } sideProblem)
          issues.Error(EnIssueCode.MapPassageOpeningWrongSide, Invariant($"Opening {openingId}: {sideProblem}"), subject, openingSubject);
      }

      // A Region outside the limits is reported by the geometry checks; realization would walk its faces.
      if (kindDefined && passage.State == EnPassageState.Realized && passage.Region is not { IsWithinLimits: false }
          && PassageRealization.FindProblem(map, passage) is { } problem)
        issues.Error(EnIssueCode.MapPassageRealizationMismatch, Invariant($"Passage {passage.Id} ({passage.Kind}) is Realized, but: {problem}"), subject);
      if (isFinished && passage.Required && passage.State == EnPassageState.Planned)
        issues.Error(EnIssueCode.MapPassageRequiredNotRealized,
          Invariant($"Passage {passage.Id} ({passage.Kind}) between areas {passage.AreaA} and {passage.AreaB} is required, but was never built."),
          subject, LilIssueSubject.Area(passage.AreaA), LilIssueSubject.Area(passage.AreaB));
    }
  }

  /// <summary>
  /// Opening ↔ passage links agree both ways (<c>PassageId</c> and <c>OpeningIds</c>); no opening, feature or
  /// portal is listed by two passages.
  /// </summary>
  private static void CheckPassageLinks(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      if (opening.PassageId == 0 || map.Passages[opening.PassageId - 1].OpeningIds.Contains(opening.Id)) continue;
      issues.Error(EnIssueCode.MapPassageLinkMismatch, Invariant($"Opening {opening.Id} names passage {opening.PassageId}, which does not list it."),
        LilIssueSubject.Opening(opening.Id), LilIssueSubject.Passage(opening.PassageId));
    }

    var openingLister = new Dictionary<int, int>();
    var featureLister = new Dictionary<int, int>();
    var portalLister = new Dictionary<int, int>();
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      cancellationToken.ThrowIfCancellationRequested();
      foreach (var openingId in passage.OpeningIds)
      {
        var named = map.Openings[openingId - 1].PassageId;
        if (named != passage.Id)
          issues.Error(EnIssueCode.MapPassageLinkMismatch, Invariant($"Passage {passage.Id} lists opening {openingId}, whose PassageId is {named}."),
            LilIssueSubject.Passage(passage.Id), LilIssueSubject.Opening(openingId));
        CheckSingleLister(openingLister, openingId, passage.Id, "Opening", LilIssueSubject.Opening, issues);
      }
      foreach (var featureId in passage.FeatureIds)
        CheckSingleLister(featureLister, featureId, passage.Id, "Feature", LilIssueSubject.Feature, issues);
      foreach (var portalId in passage.PortalIds)
        CheckSingleLister(portalLister, portalId, passage.Id, "Portal", LilIssueSubject.Portal, issues);
    }
  }

  /// <summary>Reports an element listed by a second passage (a repeat within one passage is an ordering issue).</summary>
  private static void CheckSingleLister(Dictionary<int, int> listers, int elementId, int passageId, string what,
    Func<int, LilIssueSubject> subjectOf, IssueCollector issues)
  {
    if (!listers.TryGetValue(elementId, out var first))
    {
      listers.Add(elementId, passageId);
      return;
    }
    if (first == passageId) return;
    issues.Error(EnIssueCode.MapPassageLinkMismatch, Invariant($"{what} {elementId} is listed by passages {first} and {passageId}."),
      subjectOf(elementId), LilIssueSubject.Passage(first), LilIssueSubject.Passage(passageId));
  }

  /// <summary>
  /// Every opening of a passage lies between cells under <c>AreaA</c> and <c>AreaB</c> (across the portal for an
  /// opening at a portal end), and within <c>Region</c> when it lies in <c>AreaA</c>'s space.
  /// </summary>
  private static void CheckPassageOpeningPlaces(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var portalEnds = PortalEndsByRect(map);
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Passage(passage.Id);
      var spaceA = map.Areas[passage.AreaA - 1].SpaceId;
      foreach (var openingId in passage.OpeningIds)
      {
        var opening = map.Openings[openingId - 1];
        if (!opening.Rect.IsWithinLimits) continue; // reported by the geometry checks
        var openingSubject = LilIssueSubject.Opening(openingId);
        var rectSubject = LilIssueSubject.Faces(opening.SpaceId, opening.Rect);

        if (portalEnds.TryGetValue((opening.SpaceId, opening.Rect), out var atPortal))
        {
          if (!AreEndSidesBetween(map, atPortal.End, atPortal.Other, passage))
            issues.Error(EnIssueCode.MapPassageOpeningOutsideAreas,
              Invariant($"Opening {openingId} at an end of portal {atPortal.PortalId}: the cells on the two ends' sides are not under areas ") +
                Invariant($"{passage.AreaA} and {passage.AreaB}, one each."),
              subject, openingSubject, rectSubject);
        }
        else if (FirstFaceNotBetween(map, opening, passage) is { } face)
        {
          issues.Error(EnIssueCode.MapPassageOpeningOutsideAreas,
            Invariant($"Face {Describe(face)} of opening {openingId} does not lie between a cell under area {passage.AreaA} ") +
              Invariant($"and a cell under area {passage.AreaB}."),
            subject, openingSubject, LilIssueSubject.Face(opening.SpaceId, face));
        }

        if (passage.Region is { } region && opening.SpaceId == spaceA && !region.Contains(opening.Rect))
          issues.Error(EnIssueCode.MapPassageOpeningOutsideRegion,
            Invariant($"Opening {openingId} Rect {opening.Rect} lies outside passage {passage.Id}'s Region {region}."),
            subject, openingSubject, rectSubject);
      }
    }
  }

  /// <summary>The first face of an opening whose two cells are not under <c>AreaA</c> and <c>AreaB</c>, one each.</summary>
  private static LilFaceRef? FirstFaceNotBetween(LilMap map, LilOpening opening, LilPassage passage)
  {
    var accessor = map.Spaces[opening.SpaceId - 1].CreateAccessor();
    foreach (var face in opening.Rect.Faces())
    {
      var ownerA = accessor.GetOwner(face.GetCell(EnFaceSide.A));
      var ownerB = accessor.GetOwner(face.Cell);
      if (MapRules.AreOwnersBetween(map, ownerA, ownerB, passage)) continue;
      return face;
    }
    return null;
  }

  /// <summary>Whether the cells on one portal end's side lie under one of the passage's areas and those on the other end's side under the other.</summary>
  private static bool AreEndSidesBetween(LilMap map, LilPortalEnd end, LilPortalEnd other, LilPassage passage)
  {
    var endSpace = map.Spaces[end.SpaceId - 1];
    var otherSpace = map.Spaces[other.SpaceId - 1];
    var endCells = end.Rect.GetCells(end.Side);
    var otherCells = other.Rect.GetCells(other.Side);
    return (MapRules.AreAllCellsUnder(map, endSpace, endCells, passage.AreaA) && MapRules.AreAllCellsUnder(map, otherSpace, otherCells, passage.AreaB))
      || (MapRules.AreAllCellsUnder(map, endSpace, endCells, passage.AreaB) && MapRules.AreAllCellsUnder(map, otherSpace, otherCells, passage.AreaA));
  }

  /// <summary>Live portal ends with a usable rect and side, by (space, rect); the lowest portal id wins.</summary>
  private static Dictionary<(int SpaceId, LilFaceRect Rect), (int PortalId, LilPortalEnd End, LilPortalEnd Other)> PortalEndsByRect(LilMap map)
  {
    var ends = new Dictionary<(int, LilFaceRect), (int, LilPortalEnd, LilPortalEnd)>();
    foreach (var portal in MapObjects.Live(map.Portals))
    {
      if (!IsUsable(portal.From) || !IsUsable(portal.To)) continue;
      if (!ends.ContainsKey((portal.From.SpaceId, portal.From.Rect))) ends.Add((portal.From.SpaceId, portal.From.Rect), (portal.Id, portal.From, portal.To));
      if (!ends.ContainsKey((portal.To.SpaceId, portal.To.Rect))) ends.Add((portal.To.SpaceId, portal.To.Rect), (portal.Id, portal.To, portal.From));
    }
    return ends;
  }

  #endregion

  #region Portals

  /// <summary>Enums, sizes under the turn, passable ends, cells on each end's side, shared face sides.</summary>
  private static void CheckPortals(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var claimed = new Dictionary<LilFaceSideRef, int>();
    foreach (var portal in MapObjects.Live(map.Portals))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Portal(portal.Id);
      var turnDefined = CheckEnum(portal.Turn, new FieldName("Portal", portal.Id, "Turn"), subject, issues);
      CheckEnum(portal.Direction, new FieldName("Portal", portal.Id, "Direction"), subject, issues);
      CheckEnum(portal.From.Side, new FieldName("Portal", portal.Id, "From.Side"), subject, issues);
      CheckEnum(portal.To.Side, new FieldName("Portal", portal.Id, "To.Side"), subject, issues);

      if (turnDefined && portal.From.Rect.IsWithinLimits && portal.To.Rect.IsWithinLimits
          && !MapRules.PortalSizesMatch(portal.From.Rect, portal.To.Rect, portal.Turn))
        issues.Error(EnIssueCode.MapPortalEndSizeMismatch,
          Invariant($"Portal {portal.Id} ends {portal.From.Rect.SizeU}×{portal.From.Rect.SizeV} and {portal.To.Rect.SizeU}×{portal.To.Rect.SizeV} don't match ") +
            $"under {portal.Turn}.",
          subject, LilIssueSubject.Faces(portal.From.SpaceId, portal.From.Rect), LilIssueSubject.Faces(portal.To.SpaceId, portal.To.Rect));

      CheckPortalEnd(map, portal, portal.From, "From", claimed, issues);
      CheckPortalEnd(map, portal, portal.To, "To", claimed, issues);
    }
  }

  /// <summary>One end: passable faces, non-solid owned cells on its side, face sides not claimed by an earlier end.</summary>
  private static void CheckPortalEnd(LilMap map, LilPortal portal, LilPortalEnd end, string endName,
    Dictionary<LilFaceSideRef, int> claimed, IssueCollector issues)
  {
    if (!IsUsable(end)) return; // reported by the geometry checks or as an undefined side
    var space = map.Spaces[end.SpaceId - 1];
    var subject = LilIssueSubject.Portal(portal.Id);
    var name = Invariant($"Portal {portal.Id} {endName}");

    if (MapRules.FindPortalEndBlock(map, space, end) is { } block)
      issues.Error(EnIssueCode.MapPortalEndBlocked, $"{name}: {block}", subject, LilIssueSubject.Faces(end.SpaceId, end.Rect));
    if (MapRules.FindPortalEndCellProblem(space, end) is { } cellProblem)
      issues.Error(EnIssueCode.MapPortalEndCellInvalid, $"{name}: {cellProblem.Problem}", subject, LilIssueSubject.Cell(end.SpaceId, cellProblem.Cell));

    LilFaceRef? shared = null;
    var sharedWith = 0;
    foreach (var key in end.FaceSides())
    {
      if (claimed.TryGetValue(key, out var owner))
      {
        if (shared is null) (shared, sharedWith) = (key.Face, owner);
        continue;
      }
      claimed.Add(key, portal.Id);
    }
    if (shared is not { } sharedFace) return;
    LilIssueSubject[] subjects = sharedWith == portal.Id
      ? [subject, LilIssueSubject.Face(end.SpaceId, sharedFace)]
      : [LilIssueSubject.Portal(sharedWith), subject, LilIssueSubject.Face(end.SpaceId, sharedFace)];
    issues.Error(EnIssueCode.MapPortalEndFaceShared,
      Invariant($"{name}: face {Describe(sharedFace)} side {end.Side} is already used by an end of portal {sharedWith}."), subjects);
  }

  /// <summary>Direction agreement of every listed portal with its passage, and the area sides of one-way passages.</summary>
  private static void CheckPortalPassages(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      cancellationToken.ThrowIfCancellationRequested();
      foreach (var portalId in passage.PortalIds)
      {
        var portal = map.Portals[portalId - 1];
        var subjects = new[] { LilIssueSubject.Portal(portalId), LilIssueSubject.Passage(passage.Id) };
        if (portal.Direction != passage.Direction)
        {
          issues.Error(EnIssueCode.MapPortalDirectionMismatch,
            Invariant($"Portal {portalId} is {portal.Direction} but passage {passage.Id} is {passage.Direction}."), subjects);
          continue;
        }
        if (passage.Direction != EnPassageDirection.OneWay || !IsUsable(portal.From) || !IsUsable(portal.To)) continue;
        var fromUnderA = MapRules.AreAllCellsUnder(map, map.Spaces[portal.From.SpaceId - 1], portal.From.Rect.GetCells(portal.From.Side), passage.AreaA);
        var toUnderB = MapRules.AreAllCellsUnder(map, map.Spaces[portal.To.SpaceId - 1], portal.To.Rect.GetCells(portal.To.Side), passage.AreaB);
        if (!fromUnderA || !toUnderB)
          issues.Error(EnIssueCode.MapPortalDirectionMismatch,
            Invariant($"Portal {portalId} of one-way passage {passage.Id}: ") +
              (fromUnderA
                ? Invariant($"To's side is not all under AreaB {passage.AreaB}.")
                : Invariant($"From's side is not all under AreaA {passage.AreaA}.")),
            subjects);
      }
    }
  }

  /// <summary>Whether a portal end can be read: rect within the limits and side defined.</summary>
  private static bool IsUsable(LilPortalEnd end) => end.Rect.IsWithinLimits && EnumBytes.IsDefined(end.Side);

  #endregion

  #region Helpers

  /// <summary>Reports an undefined enum value; returns whether it is defined.</summary>
  private static bool CheckEnum<T>(T value, FieldName field, LilIssueSubject subject, IssueCollector issues) where T : struct, Enum
  {
    var defined = EnumBytes.IsDefined(value);
    if (!defined) issues.Error(EnIssueCode.MapEnumUndefined, $"{field} {value} is not a defined {typeof(T).Name}.", subject);
    return defined;
  }

  #endregion
}
