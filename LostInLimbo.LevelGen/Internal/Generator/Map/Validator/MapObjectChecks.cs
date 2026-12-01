using System;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Stage 3 of map validation, second part: rules about map objects (openings and features so far). Runs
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
internal static class MapObjectChecks
{
  /// <summary>Runs every object check.</summary>
  /// <param name="map">Map that passed stages 1 and 2 without errors.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked between checks, once per chunk and once per object in scans.</param>
  /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
  public static void Check(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    Action<LilMap, IssueCollector, CancellationToken>[] checks =
    [
      CheckOpeningValues,
      CheckOpeningRects,
      CheckOpeningFaceReferences,
      CheckFeatures,
    ];
    foreach (var check in checks)
    {
      cancellationToken.ThrowIfCancellationRequested();
      check(map, issues, cancellationToken);
    }
  }

  #region Openings

  /// <summary>Enums, kind vs axis, locks and inset of every live opening.</summary>
  private static void CheckOpeningValues(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      var subject = LilIssueSubject.Opening(opening.Id);
      var name = $"Opening {opening.Id}";
      var kindDefined = CheckEnum(EnumBytes<EnOpeningKind>.IsDefined((byte)opening.Kind), $"{name} Kind", opening.Kind, subject, issues);
      CheckEnum(EnumBytes<EnOpeningPass>.IsDefined((byte)opening.PassableFrom), $"{name} PassableFrom", opening.PassableFrom, subject, issues);

      if (kindDefined && opening.Rect.IsWithinLimits && !opening.Kind.FitsAxis(opening.Rect.Axis))
        issues.Error(EnIssueCode.MapOpeningKindAxisMismatch, $"{name} is a {opening.Kind} on {opening.Rect.Axis} faces.", subject, LilIssueSubject.Faces(opening.SpaceId, opening.Rect));

      CheckLocks(opening, subject, issues);

      // A non-finite inset is reported as MapFloatNotFinite; a rect outside the limits as MapGeometryOutOfLimits.
      var inset = opening.Inset;
      var finite = IsFinite(inset.MinU) && IsFinite(inset.MinV) && IsFinite(inset.MaxU) && IsFinite(inset.MaxV);
      if (finite && opening.Rect.IsValid && !inset.IsValidFor(opening.Rect))
        issues.Error(EnIssueCode.MapOpeningInsetInvalid, $"{name} Inset {inset} has a negative margin or leaves no clear area in {opening.Rect}.", subject);
    }
  }

  /// <summary>Lock types defined; locks strictly ascending by type, then POI (sorted, no duplicates).</summary>
  private static void CheckLocks(LilOpening opening, LilIssueSubject subject, IssueCollector issues)
  {
    var locks = opening.Locks;
    for (var index = 0; index < locks.Count; index++)
    {
      CheckEnum(EnumBytes<EnConditionType>.IsDefined((byte)locks[index].Type), $"Opening {opening.Id} lock {index} Type", locks[index].Type, subject, issues);
      if (index == 0 || MapRules.CompareLocks(locks[index - 1], locks[index]) < 0) continue;
      issues.Error(EnIssueCode.MapOpeningLocksNotSorted,
        $"Opening {opening.Id} lock {index} ({locks[index].Type} on {locks[index].RequiresPoi}) does not follow lock {index - 1} ({locks[index - 1].Type} on {locks[index - 1].RequiresPoi}); locks are sorted by type, then POI, without repeats.",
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
      var name = $"Opening {opening.Id}";

      // A space without bounds is reported by the geometry checks.
      if (space.Bounds is { } bounds && !MapRules.IsRectInBounds(rect, bounds))
        issues.Error(EnIssueCode.MapOpeningOutsideSpaceBounds, $"{name} Rect {rect} lies outside the bounds of space {space.Id} ({bounds}).", subject, rectSubject);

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
        issues.Error(EnIssueCode.MapOpeningFaceMismatch, $"Face {Describe(missing)} of {name}'s rect references opening {accessor.GetFace(missing).Opening} instead.",
          subject, rectSubject, LilIssueSubject.Face(space.Id, missing));
      if (notBlocking is { } open)
        issues.Error(EnIssueCode.MapOpeningFaceNotBlocking, $"Face {Describe(open)} of {name} has boundary type {accessor.GetFace(open).BoundaryType}, which does not block movement.",
          subject, rectSubject, LilIssueSubject.Face(space.Id, open));
      if (mixed is { } other)
        issues.Error(EnIssueCode.MapOpeningMixedBoundaryTypes, $"Face {Describe(other)} of {name} has boundary type {accessor.GetFace(other).BoundaryType}; the rect's first face has {firstBoundary}.",
          subject, rectSubject, LilIssueSubject.Face(space.Id, other));
    }
  }

  /// <summary>No face outside an opening's rect, or in another space, references the opening.</summary>
  private static void CheckOpeningFaceReferences(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      foreach (var key in space.Geometry.SortedKeys)
      {
        cancellationToken.ThrowIfCancellationRequested();
        if (!space.Geometry.TryGet(key, out var chunk)) continue;
        for (var faceIndex = 0; faceIndex < ChunkAddressing.FacesPerChunk; faceIndex++)
        {
          var openingId = chunk.Faces[faceIndex].Opening;
          if (openingId == 0) continue;
          var opening = map.Openings[openingId - 1];
          var faceRef = new LilFaceRef(ChunkAddressing.CellAt(chunk.Origin, faceIndex / 3), (EnDimension)(faceIndex % 3));
          if (opening.SpaceId == space.Id && opening.Rect.Contains(faceRef)) continue;
          issues.Error(EnIssueCode.MapOpeningFaceMismatch,
            $"Face {Describe(faceRef)} of space {space.Id} references opening {openingId}, whose rect {opening.Rect} lies in space {opening.SpaceId}.",
            LilIssueSubject.Opening(openingId), LilIssueSubject.Face(space.Id, faceRef));
        }
      }
    }
  }

  #endregion

  #region Features

  /// <summary>Enums, direction, mount and mount support of every live feature.</summary>
  private static void CheckFeatures(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var feature in MapObjects.Live(map.Features))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Feature(feature.Id);
      var name = $"Feature {feature.Id}";
      var kindDefined = CheckEnum(EnumBytes<EnFeatureKind>.IsDefined((byte)feature.Kind), $"{name} Kind", feature.Kind, subject, issues);
      var mountDefined = CheckEnum(EnumBytes<EnMount>.IsDefined((byte)feature.Mount), $"{name} Mount", feature.Mount, subject, issues);
      var directionDefined = feature.Direction is not { } direction
        || CheckEnum(EnumBytes<EnDir>.IsDefined((byte)direction), $"{name} Direction", direction, subject, issues);
      if (!kindDefined) continue;

      if (directionDefined)
      {
        var needs = feature.Kind.NeedsDirection();
        if (needs != feature.Direction.HasValue || feature.Direction is { } set && !set.IsCardinal())
          issues.Error(EnIssueCode.MapFeatureDirectionInvalid,
            $"{name} ({feature.Kind}) has Direction {feature.Direction?.ToString() ?? "null"}; {(needs ? "stairs and ramps need a cardinal direction" : "only stairs and ramps take a direction")}.", subject);
      }

      if (!mountDefined) continue;
      if (!feature.Kind.AllowsMount(feature.Mount))
      {
        issues.Error(EnIssueCode.MapFeatureMountInvalid, $"{name} ({feature.Kind}) can't have mount {feature.Mount}.", subject);
        continue;
      }
      if (feature.Mount != EnMount.None && feature.Box.IsWithinLimits)
        CheckFeatureSupport(map, feature, subject, issues);
    }
  }

  /// <summary>A mounted ladder or rope has support at every cell of its mounted layer (one issue, naming the first bad cell).</summary>
  private static void CheckFeatureSupport(LilMap map, LilFeature feature, LilIssueSubject subject, IssueCollector issues)
  {
    var space = map.Spaces[feature.SpaceId - 1];
    var layer = MapRules.MountedLayer(feature.Box, feature.Mount);
    var max = layer.Max;
    for (var z = layer.Min.Z; z < max.Z; z++)
      for (var y = layer.Min.Y; y < max.Y; y++)
        for (var x = layer.Min.X; x < max.X; x++)
        {
          var cell = new LilPoint(x, y, z);
          if (MapRules.HasSupport(map, space, cell, feature.Mount)) continue;
          issues.Error(EnIssueCode.MapFeatureMountUnsupported, $"Feature {feature.Id} ({feature.Kind}) has no support at mount {feature.Mount} of cell {Format(cell)}.",
            subject, LilIssueSubject.Cell(space.Id, cell));
          return;
        }
  }

  #endregion

  #region Helpers

  /// <summary>Reports an undefined enum value; returns whether it is defined.</summary>
  private static bool CheckEnum<T>(bool defined, string field, T value, LilIssueSubject subject, IssueCollector issues)
  {
    if (!defined) issues.Error(EnIssueCode.MapEnumUndefined, $"{field} {value} is not a defined {typeof(T).Name}.", subject);
    return defined;
  }

  /// <summary>Whether a float is neither NaN nor an infinity.</summary>
  private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

  /// <summary>Formats a face as <c>((x, y, z), axis)</c> for messages.</summary>
  private static string Describe(LilFaceRef face) => $"({Format(face.Cell)}, {face.Axis})";

  /// <summary>Formats a point as <c>(x, y, z)</c> for messages.</summary>
  private static string Format(LilPoint point) => $"({point.X}, {point.Y}, {point.Z})";

  #endregion
}
