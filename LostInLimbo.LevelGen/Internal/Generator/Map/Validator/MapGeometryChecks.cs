using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>
/// Stage 3 of map validation, first part: structural checks on tables, values, the grid and space bounds.
/// Runs only on maps that passed stages 1 and 2 (<see cref="MapIntegrity"/>), so references may be
/// indexed without checks.
/// </summary>
/// <remarks>
/// Live objects are checked, plus the rules that name removed objects. Scans run in canonical order
/// (lists by id, spaces by id, chunks in (Z, Y, X) key order, cells and faces in chunk index order), so the
/// issues and which survive the per-code cap are the same for the same map. Read-only and deterministic.
/// </remarks>
internal static class MapGeometryChecks
{
  /// <summary>Runs every geometry check.</summary>
  /// <param name="map">Map that passed stages 1 and 2 without errors.</param>
  /// <param name="issues">Collector receiving the issues.</param>
  /// <param name="cancellationToken">Token checked between checks and once per chunk.</param>
  /// <exception cref="OperationCanceledException">The token was canceled.</exception>
  public static void Check(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    MapChecks.RunChecks(
      map,
      issues,
      cancellationToken,
      CheckStrings,
      CheckTableKeys,
      CheckBoundaryTypes,
      CheckEntityTypes,
      CheckFloats,
      CheckLimits,
      CheckCells,
      CheckFeatureBoxes,
      CheckFaces,
      CheckSpaceBounds,
      CheckRemovedSpaces);
  }

  #region Tables

  /// <summary>String 0 is empty; no string appears twice.</summary>
  private static void CheckStrings(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    if (map.Strings[0].Length != 0)
      issues.Error(EnIssueCode.MapStringZeroNotEmpty, $"String 0 is \"{map.Strings[0]}\"; it must be empty.", LilIssueSubject.String(0));

    var first = new Dictionary<string, int>(map.Strings.Count, StringComparer.Ordinal);
    for (var index = 0; index < map.Strings.Count; index++)
    {
      var value = map.Strings[index];
      if (first.TryGetValue(value, out var earlier))
        issues.Error(EnIssueCode.MapStringDuplicate,
          Invariant($"String {index} \"{value}\" repeats string {earlier}."), LilIssueSubject.String(earlier), LilIssueSubject.String(index));
      else
        first.Add(value, index);
    }
  }

  /// <summary>Entry 0 has key 0, other entries a non-zero key, no key twice; for boundary types, finishes and entity types.</summary>
  private static void CheckTableKeys(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    CheckKeys(map, map.BoundaryTypes, entry => entry.Key, "Boundary type", LilIssueSubject.BoundaryType, issues);
    CheckKeys(map, map.Finishes, entry => entry.Key, "Finish", LilIssueSubject.Finish, issues);
    CheckKeys(map, map.EntityTypes, entry => entry.Key, "Entity type", LilIssueSubject.EntityType, issues);
  }

  /// <summary>Key rules of one table.</summary>
  private static void CheckKeys<T>(LilMap map, List<T> table, Func<T, int> keyOf, string what, Func<int, LilIssueSubject> subjectOf, IssueCollector issues)
  {
    var first = new Dictionary<string, int>(CatalogKeys.Comparer);
    for (var index = 0; index < table.Count; index++)
    {
      var key = keyOf(table[index]);
      if (index == 0 ? key != 0 : key == 0)
      {
        issues.Error(EnIssueCode.MapTableKeyInvalid, index == 0
          ? Invariant($"{what} 0 has key {key}; entry 0 has key 0.")
          : Invariant($"{what} {index} has key 0; only entry 0 may."), subjectOf(index));
        continue;
      }
      if (index == 0) continue;
      if (first.TryGetValue(map.Strings[key], out var earlier))
        issues.Error(EnIssueCode.MapTableKeyDuplicate,
          Invariant($"{what} {index} repeats the key of {what.ToLowerInvariant()} {earlier}."), subjectOf(earlier), subjectOf(index));
      else
        first.Add(map.Strings[key], index);
    }
  }

  /// <summary>Kind, flags and thickness of every boundary type.</summary>
  private static void CheckBoundaryTypes(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    for (var index = 0; index < map.BoundaryTypes.Count; index++)
    {
      var entry = map.BoundaryTypes[index];
      var subject = LilIssueSubject.BoundaryType(index);
      var isNone = index == 0;
      if (!MapRules.IsValidBoundaryKind(entry.Kind, isNone))
        issues.Error(EnIssueCode.MapBoundaryTypeKindInvalid, isNone
          ? $"Boundary type 0 has kind {entry.Kind}; entry 0 is None."
          : Invariant($"Boundary type {index} has kind {entry.Kind}; only entry 0 is None, and the kind must be defined."), subject);
      if (!MapRules.IsValidBoundaryFlags(entry.Flags, isNone))
        issues.Error(EnIssueCode.MapBoundaryTypeFlagsInvalid,
          Invariant($"Boundary type {index} has flags {entry.Flags}; {(isNone ? "entry 0 has none" : "undefined bits are set")}."), subject);
      var thickness = entry.Thickness;
      if (!MapRules.IsValidBoundaryThickness(thickness, isNone))
        issues.Error(EnIssueCode.MapBoundaryTypeThicknessInvalid, isNone
          ? Invariant($"Boundary type 0 has thickness {thickness}; entry 0 has 0.")
          : Invariant($"Boundary type {index} has thickness {thickness}; it must be finite with 0 < thickness < 1 m."), subject);
    }
  }

  /// <summary>Occupancy, box, inner box, map collision box and stacking data (surfaces, rest faces) of every entity type.</summary>
  private static void CheckEntityTypes(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    for (var index = 0; index < map.EntityTypes.Count; index++)
    {
      var entry = map.EntityTypes[index];
      var subject = LilIssueSubject.EntityType(index);
      var isNone = index == 0;
      if (!MapRules.IsValidOccupancy(entry.Occupancy, isNone))
        issues.Error(EnIssueCode.MapEntityTypeOccupancyInvalid,
          Invariant($"Entity type {index} has occupancy {entry.Occupancy}; ") +
            (isNone ? "entry 0 has none." : "undefined bits are set, or Exact is not with Body alone."), subject);
      if (!MapRules.IsValidEntityTypeBox(entry.BoxMin, entry.BoxMax, entry.Occupancy, isNone))
        issues.Error(EnIssueCode.MapEntityTypeBoxInvalid, isNone
          ? Invariant($"Entity type 0 has box {entry.BoxMin}..{entry.BoxMax}; entry 0 has a zero box.")
          : Invariant($"Entity type {index} has box {entry.BoxMin}..{entry.BoxMax}; corners must be finite and within the coordinate limits, min at most max ") +
            "on every axis, and a Body box needs volume.",
          subject);
      else if (!MapRules.IsValidInnerBox(entry.BoxMin, entry.BoxMax, entry.InnerMin, entry.InnerMax, isNone))
        issues.Error(EnIssueCode.MapEntityTypeBoxInvalid, isNone
          ? Invariant($"Entity type 0 has inner box {entry.InnerMin}..{entry.InnerMax}; entry 0 has a zero inner box.")
          : Invariant($"Entity type {index} has inner box {entry.InnerMin}..{entry.InnerMax}; corners must be finite, min at most max on every axis, and ") +
            Invariant($"within the box {entry.BoxMin}..{entry.BoxMax}."),
          subject);
      else if (!MapRules.IsValidMapCollisionBox(entry.BoxMin, entry.BoxMax, entry.MapCollisionMin, entry.MapCollisionMax, isNone))
        issues.Error(EnIssueCode.MapEntityTypeBoxInvalid, isNone
          ? Invariant($"Entity type 0 has map collision box {entry.MapCollisionMin}..{entry.MapCollisionMax}; entry 0 has a zero one.")
          : Invariant($"Entity type {index} has map collision box {entry.MapCollisionMin}..{entry.MapCollisionMax}; corners must be finite, hold the ") +
            Invariant($"box {entry.BoxMin}..{entry.BoxMax} and reach at most {MapRules.MaxMapCollisionReach} m past it."),
          subject);
      if (StackingRules.TypeProblem(entry.BoxMin, entry.BoxMax, entry.Occupancy, entry.Surfaces, entry.RestFaces, isNone) is { } problem)
        issues.Error(EnIssueCode.MapEntityTypeStackingInvalid, Invariant($"Entity type {index} has invalid stacking data: {problem}."), subject);
    }
  }

  #endregion

  #region Values

  /// <summary>Finite positions, rotations, scales, insets and opening frames; unit rotations.</summary>
  private static void CheckFloats(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var entity in MapObjects.Live(map.Entities))
    {
      var subject = LilIssueSubject.Entity(entity.Id);
      CheckVector(entity.Position, new FieldName("Entity", entity.Id, "Position"), subject, issues);
      CheckRotation(entity.Rotation, new FieldName("Entity", entity.Id, "Rotation"), subject, issues);
    }

    for (var index = 0; index < map.Pieces.Count; index++)
    {
      var piece = map.Pieces[index];
      var subject = LilIssueSubject.Piece(index);
      CheckVector(piece.Position, new FieldName("Piece", index, "Position"), subject, issues);
      CheckRotation(piece.Rotation, new FieldName("Piece", index, "Rotation"), subject, issues);
      CheckVector(piece.Scale, new FieldName("Piece", index, "Scale"), subject, issues);
    }

    foreach (var opening in MapObjects.Live(map.Openings))
    {
      if (!float.IsFinite(opening.FrameProtrusion))
        issues.Error(EnIssueCode.MapFloatNotFinite,
          Invariant($"Opening {opening.Id} FrameProtrusion {opening.FrameProtrusion} is not finite."), LilIssueSubject.Opening(opening.Id));
      CheckDepth(opening, opening.DressingFrontDepth, "DressingFrontDepth");
      CheckDepth(opening, opening.DressingBackDepth, "DressingBackDepth");
      var inset = opening.Inset;
      if (!FloatChecks.IsFinite(inset))
        issues.Error(EnIssueCode.MapFloatNotFinite, Invariant($"Opening {opening.Id} Inset {inset} is not finite."), LilIssueSubject.Opening(opening.Id));
      if (!FloatChecks.IsFinite(opening.Frame))
        issues.Error(EnIssueCode.MapFloatNotFinite,
          Invariant($"Opening {opening.Id} Frame {opening.Frame} is not finite."), LilIssueSubject.Opening(opening.Id));
    }

    void CheckDepth(LilOpening opening, float depth, string field)
    {
      if (!float.IsFinite(depth))
        issues.Error(EnIssueCode.MapFloatNotFinite, Invariant($"Opening {opening.Id} {field} {depth} is not finite."), LilIssueSubject.Opening(opening.Id));
    }
  }

  /// <summary>Reports a vector with a non-finite component.</summary>
  private static void CheckVector(Vector3 value, FieldName field, LilIssueSubject subject, IssueCollector issues)
  {
    if (!FloatChecks.IsFinite(value))
      issues.Error(EnIssueCode.MapFloatNotFinite, Invariant($"{field} {value} is not finite."), subject);
  }

  /// <summary>Reports a non-finite rotation, or one that is not of unit length.</summary>
  private static void CheckRotation(Quaternion value, FieldName field, LilIssueSubject subject, IssueCollector issues)
  {
    if (!FloatChecks.IsFinite(value))
      issues.Error(EnIssueCode.MapFloatNotFinite, Invariant($"{field} {Format(value)} is not finite."), subject);
    else if (!MapRules.IsUnitRotation(value))
      issues.Error(EnIssueCode.MapRotationNotUnit, Invariant($"{field} {Format(value)} has length {value.Length()}; rotations are unit quaternions."), subject);
  }

  /// <summary>Positions, boxes, rects and anchors within the coordinate limits.</summary>
  private static void CheckLimits(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var feature in MapObjects.Live(map.Features))
    {
      if (!feature.Box.IsWithinLimits)
        GeometryOutOfLimits(Invariant($"Feature {feature.Id} Box {feature.Box}"), LilIssueSubject.Feature(feature.Id), issues);
    }
    foreach (var opening in MapObjects.Live(map.Openings))
    {
      if (!opening.Rect.IsWithinLimits)
        GeometryOutOfLimits(Invariant($"Opening {opening.Id} Rect {opening.Rect}"), LilIssueSubject.Opening(opening.Id), issues);
    }
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      if (passage.Region is { IsWithinLimits: false } region)
        GeometryOutOfLimits(Invariant($"Passage {passage.Id} Region {region}"), LilIssueSubject.Passage(passage.Id), issues);
    }
    foreach (var portal in MapObjects.Live(map.Portals))
    {
      if (!portal.From.Rect.IsWithinLimits)
        GeometryOutOfLimits(Invariant($"Portal {portal.Id} From.Rect {portal.From.Rect}"), LilIssueSubject.Portal(portal.Id), issues);
      if (!portal.To.Rect.IsWithinLimits)
        GeometryOutOfLimits(Invariant($"Portal {portal.Id} To.Rect {portal.To.Rect}"), LilIssueSubject.Portal(portal.Id), issues);
    }
    foreach (var entity in MapObjects.Live(map.Entities))
    {
      var subject = LilIssueSubject.Entity(entity.Id);
      if (!CoordinateLimits.IsCellInLimits(entity.Anchor))
        GeometryOutOfLimits(Invariant($"Entity {entity.Id} Anchor {Format(entity.Anchor)}"), subject, issues);
      if (FloatChecks.IsFinite(entity.Position) && !CoordinateLimits.IsPositionInLimits(entity.Position))
        issues.Error(EnIssueCode.MapPositionOutOfLimits,
          Invariant($"Entity {entity.Id} Position {entity.Position} lies outside the coordinate limits."), subject);
    }

    for (var index = 0; index < map.Pieces.Count; index++)
    {
      var piece = map.Pieces[index];
      var subject = LilIssueSubject.Piece(index);
      if (FloatChecks.IsFinite(piece.Position) && !CoordinateLimits.IsPositionInLimits(piece.Position))
        issues.Error(EnIssueCode.MapPositionOutOfLimits, Invariant($"Piece {index} Position {piece.Position} lies outside the coordinate limits."), subject);
      if (piece.Source.Box is { IsWithinLimits: false } box)
        GeometryOutOfLimits(Invariant($"Piece {index} Source.Box {box}"), subject, issues);
      if (piece.Source.Rect is { IsWithinLimits: false } rect)
        GeometryOutOfLimits(Invariant($"Piece {index} Source.Rect {rect}"), subject, issues);
    }
  }

  /// <summary>Reports a box, rect or anchor that is invalid or outside the limits.</summary>
  private static void GeometryOutOfLimits(string what, LilIssueSubject subject, IssueCollector issues) =>
    issues.Error(EnIssueCode.MapGeometryOutOfLimits, $"{what} is invalid or lies outside the coordinate limits.", subject);

  #endregion

  #region Cells

  /// <summary>
  /// Every cell of every live space is canonical, with a defined fill; a feature cell names a feature and
  /// lies in its box.
  /// </summary>
  private static void CheckCells(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          var cell = chunk.Cells[index];
          if (cell.IsCanonical && !(cell.Fill == EnCellFill.Feature && cell.Feature == 0))
          {
            if (cell.Fill == EnCellFill.Feature) CheckFeatureCell(map, space.Id, ChunkAddressing.CellAt(chunk.Origin, index), cell.Feature, issues);
            continue;
          }
          var point = ChunkAddressing.CellAt(chunk.Origin, index);
          issues.Error(EnIssueCode.MapCellNotCanonical,
            Invariant($"Cell {Format(point)} of space {space.Id} is not canonical: {cell}."), LilIssueSubject.Cell(space.Id, point));
        }
      }
    }
  }

  /// <summary>Reports a feature cell outside its feature's box (stage 2 made the feature live).</summary>
  private static void CheckFeatureCell(LilMap map, int spaceId, LilPoint point, int featureId, IssueCollector issues)
  {
    var feature = map.Features[featureId - 1];
    if (feature.SpaceId == spaceId && feature.Box.Contains(point)) return;
    issues.Error(EnIssueCode.MapFeatureCellOutsideBox,
      Invariant($"Cell {Format(point)} of space {spaceId} belongs to feature {featureId}, but lies outside its box {feature.Box} in space {feature.SpaceId}."),
      LilIssueSubject.Cell(spaceId, point), LilIssueSubject.Feature(featureId));
  }

  /// <summary>Every cell in a live feature's box is that feature's cell; one issue per feature, naming the first bad cell.</summary>
  private static void CheckFeatureBoxes(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var feature in MapObjects.Live(map.Features))
    {
      cancellationToken.ThrowIfCancellationRequested();
      if (!feature.Box.IsWithinLimits) continue; // reported by CheckLimits
      var accessor = map.Spaces[feature.SpaceId - 1].CreateAccessor();
      if (FirstCellNotOf(ref accessor, feature.Box, feature.Id) is not { } point) continue;
      issues.Error(EnIssueCode.MapFeatureBoxNotFilled,
        Invariant($"Cell {Format(point)} of space {feature.SpaceId} lies in the box of feature {feature.Id} but is {accessor.GetCell(point)}."),
        LilIssueSubject.Feature(feature.Id), LilIssueSubject.Cells(feature.SpaceId, feature.Box), LilIssueSubject.Cell(feature.SpaceId, point));
    }
  }

  /// <summary>First cell of the box (Z, Y, X order) that is not a cell of the feature; <see langword="null"/> when all are.</summary>
  private static LilPoint? FirstCellNotOf(ref SpaceAccessor accessor, LilBox box, int featureId)
  {
    foreach (var point in box.Cells())
    {
      var cell = accessor.GetCell(point);
      if (cell.Fill != EnCellFill.Feature || cell.Feature != featureId) return point;
    }
    return null;
  }

  #endregion

  #region Faces

  /// <summary>
  /// Every non-empty face of every live space: boundary kind fits the axis; feature inner faces, faces
  /// between solids, faces against a solid and open faces follow their rules. A cell beyond the coordinate
  /// limits (behind a face on the max plane) counts as empty.
  /// </summary>
  private static void CheckFaces(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var portalFaces = PortalFaces(map);
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      var accessor = space.CreateAccessor();
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        for (var faceIndex = 0; faceIndex < ChunkAddressing.FacesPerChunk; faceIndex++)
        {
          var face = chunk.Faces[faceIndex];
          if (face.IsEmpty) continue;
          var faceRef = chunk.FaceRefAt(faceIndex);
          var context = new FaceContext(space.Id, faceRef, face,
            CellOrEmpty(ref accessor, faceRef.GetCell(EnFaceSide.A)), CellOrEmpty(ref accessor, faceRef.Cell));
          CheckFace(map, context, portalFaces, issues);
        }
      }
    }
  }

  /// <summary>One face under check, with the cells on both sides.</summary>
  /// <param name="SpaceId">Space of the face.</param>
  /// <param name="Ref">Address of the face.</param>
  /// <param name="Face">The face.</param>
  /// <param name="CellA">Cell on side A (minus side).</param>
  /// <param name="CellB">Cell on side B (the owning cell).</param>
  private readonly record struct FaceContext(int SpaceId, LilFaceRef Ref, LilFace Face, LilCell CellA, LilCell CellB);

  /// <summary>The rules of one non-empty face.</summary>
  private static void CheckFace(LilMap map, FaceContext context, HashSet<(int SpaceId, LilFaceRef Face)> portalFaces, IssueCollector issues)
  {
    var (spaceId, faceRef, face, cellA, cellB) = context;
    // Name and subject are built only for a face that breaks a rule.
    var boundary = map.BoundaryTypes[face.BoundaryType];

    // An undefined kind is reported by CheckBoundaryTypes.
    if (EnumBytes.IsDefined(boundary.Kind) && !boundary.Kind.FitsAxis(faceRef.Axis))
      issues.Error(EnIssueCode.MapFaceBoundaryAxisMismatch,
        $"{FaceName(spaceId, faceRef)} has a {boundary.Kind} boundary (type {face.BoundaryType}), which does not fit axis {faceRef.Axis}.",
        LilIssueSubject.Face(spaceId, faceRef));

    if (cellA.Fill == EnCellFill.Feature && cellB.Fill == EnCellFill.Feature && cellA.Feature != 0 && cellA.Feature == cellB.Feature)
    {
      issues.Error(EnIssueCode.MapFeatureInnerFaceNotEmpty,
        Invariant($"{FaceName(spaceId, faceRef)} lies inside feature {cellA.Feature} but is {face}."),
        LilIssueSubject.Face(spaceId, faceRef), LilIssueSubject.Feature(cellA.Feature));
      return;
    }

    var solidA = cellA.Fill == EnCellFill.Solid;
    var solidB = cellB.Fill == EnCellFill.Solid;
    if (solidA && solidB)
    {
      issues.Error(EnIssueCode.MapFaceBetweenSolidsNotEmpty,
        Invariant($"{FaceName(spaceId, faceRef)} lies between two solid cells but is {face}."), LilIssueSubject.Face(spaceId, faceRef));
      return;
    }

    if (face.BoundaryType == 0 && face.Dominant is { } dominant)
      issues.Error(EnIssueCode.MapFaceOpenDominant,
        $"{FaceName(spaceId, faceRef)} has no boundary but names side {dominant} as dominant.", LilIssueSubject.Face(spaceId, faceRef));

    if (solidA || solidB)
    {
      var solidSide = solidA ? EnFaceSide.A : EnFaceSide.B;
      var finish = face.GetFinish(solidSide);
      if (finish != 0)
        issues.Error(EnIssueCode.MapFaceSolidSideFinish,
          $"{FaceName(spaceId, faceRef)} has finish {finish} on its solid side {solidSide}.", LilIssueSubject.Face(spaceId, faceRef));
      if (face.Opening != 0 && !portalFaces.Contains((spaceId, faceRef)))
        issues.Error(EnIssueCode.MapFaceSolidSideOpening,
          Invariant($"{FaceName(spaceId, faceRef)} against a solid cell carries opening {face.Opening}, and no portal end lies on it."),
          LilIssueSubject.Face(spaceId, faceRef), LilIssueSubject.Opening(face.Opening));
      if (face.BoundaryType != 0 && (boundary.Flags & EnBoundaryFlags.BlocksSight) == 0)
        issues.Error(EnIssueCode.MapFaceSolidSideSeeThrough,
          $"{FaceName(spaceId, faceRef)} against a solid cell has boundary type {face.BoundaryType}, which does not block sight.",
          LilIssueSubject.Face(spaceId, faceRef), LilIssueSubject.BoundaryType(face.BoundaryType));
      return;
    }

    if (face.BoundaryType == 0 && (face.FinishA != 0 || face.FinishB != 0))
      issues.Error(EnIssueCode.MapFaceOpenFinishes,
        $"{FaceName(spaceId, faceRef)} has no boundary but finishes {face.FinishA}/{face.FinishB}.", LilIssueSubject.Face(spaceId, faceRef));
  }

  /// <summary>How messages name a face: its cell (B side), axis and space.</summary>
  private static string FaceName(int spaceId, LilFaceRef faceRef) => Invariant($"Face ({Format(faceRef.Cell)}, {faceRef.Axis}) of space {spaceId}");

  /// <summary>A cell, or the empty cell when it lies beyond the coordinate limits.</summary>
  private static LilCell CellOrEmpty(ref SpaceAccessor accessor, LilPoint point) =>
    CoordinateLimits.IsCellInLimits(point) ? accessor.GetCell(point) : default;

  /// <summary>Every face covered by a live portal end, on either side.</summary>
  private static HashSet<(int SpaceId, LilFaceRef Face)> PortalFaces(LilMap map)
  {
    var faces = new HashSet<(int SpaceId, LilFaceRef Face)>();
    foreach (var portal in MapObjects.Live(map.Portals))
    {
      foreach (var end in new[] { portal.From, portal.To })
      {
        if (!end.Rect.IsWithinLimits) continue; // reported by CheckLimits
        foreach (var face in end.Rect.Faces()) faces.Add((end.SpaceId, face));
      }
    }
    return faces;
  }

  #endregion

  #region Bounds

  /// <summary>
  /// Every live space's <c>Bounds</c> equals the tight box of its cells in use; a space with none has no live
  /// opening, feature or entity.
  /// </summary>
  private static void CheckSpaceBounds(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var expectedBounds = new LilBox?[map.Spaces.Count];
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      var expected = TightBounds.OfSpace(space, cancellationToken);
      expectedBounds[space.Id - 1] = expected;
      if (space.Bounds == expected) continue;

      MapChecks.ReportBoundsNotTight(issues, EnIssueCode.MapSpaceBoundsNotTight, LilIssueSubject.Space(space.Id),
        Invariant($"Space {space.Id}"), "its cells in use", space.Id, space.Bounds, expected);
    }

    foreach (var opening in MapObjects.Live(map.Openings))
      CheckHasCells(expectedBounds, opening.SpaceId, Invariant($"Opening {opening.Id}"), LilIssueSubject.Opening(opening.Id), issues);
    foreach (var feature in MapObjects.Live(map.Features))
      CheckHasCells(expectedBounds, feature.SpaceId, Invariant($"Feature {feature.Id}"), LilIssueSubject.Feature(feature.Id), issues);
    foreach (var entity in MapObjects.Live(map.Entities))
      CheckHasCells(expectedBounds, entity.SpaceId, Invariant($"Entity {entity.Id}"), LilIssueSubject.Entity(entity.Id), issues);
  }

  /// <summary>Reports an object in a space that has no cells in use (stage 2 made the space live).</summary>
  private static void CheckHasCells(LilBox?[] expectedBounds, int spaceId, string what, LilIssueSubject subject, IssueCollector issues)
  {
    if (expectedBounds[spaceId - 1] != null) return;
    issues.Error(EnIssueCode.MapSpaceWithoutBoundsReferenced,
      Invariant($"{what} lies in space {spaceId}, which has no cells in use."), subject, LilIssueSubject.Space(spaceId));
  }

  /// <summary>A removed space has only default chunks and no <c>Bounds</c>.</summary>
  private static void CheckRemovedSpaces(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var space in map.Spaces)
    {
      if (!space.Removed) continue;
      cancellationToken.ThrowIfCancellationRequested();
      var hasData = HasGridData(space);
      if (!hasData && space.Bounds == null) continue;
      var what = hasData && space.Bounds != null ? "still holds grid data and has Bounds"
        : hasData ? "still holds grid data" : "has Bounds";
      issues.Error(EnIssueCode.MapRemovedSpaceNotEmpty, Invariant($"Removed space {space.Id} {what}."), LilIssueSubject.Space(space.Id));
    }
  }

  /// <summary>Whether any chunk of either grid holds non-default data.</summary>
  private static bool HasGridData(LilSpace space)
  {
    return space.Geometry.SortedChunks().Any(entry => !entry.Chunk.IsDefault())
      || space.Owners.SortedChunks().Any(entry => !entry.Chunk.IsDefault());
  }

  #endregion
}
