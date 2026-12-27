using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>Openings and what dresses them.</summary>
internal sealed partial class MapCatalogChecks
{
  /// <summary>
  /// Every opening's asset exists, fits its kind and wall, leaves its frame clear of the walls and slabs around it, and has the clear
  /// size and frame the map gives the opening. Problems of the theme's default are warnings, because nobody chose it for this
  /// opening. Every dressing exists, fits, and has the depth the map gives it.
  /// </summary>
  private void CheckOpenings()
  {
    var joined = JoinedSides.In(_map);
    foreach (var opening in MapObjects.Live(_map.Openings))
    {
      _cancellationToken.ThrowIfCancellationRequested();
      var space = _map.Spaces[opening.SpaceId - 1];
      var faces = space.CreateAccessor();
      LilIssueSubject[] subjects = [LilIssueSubject.Opening(opening.Id), LilIssueSubject.Faces(space.Id, opening.Rect)];
      CheckDominantOf(opening, ref faces, subjects);
      var sides = joined.TryGetValue(opening.Id, out var found) ? found : default;
      CheckDressing(opening, isBack: false, sides, subjects);
      CheckDressing(opening, isBack: true, sides, subjects);
      if (OpeningTrims.IsHole(opening)) continue;

      if (opening.Asset != 0) CheckAsset(opening, space, _map.Strings[opening.Asset], EnIssueSeverity.Error, joined, subjects);
      else if (DefaultOf(opening, ref faces, out var problem) is { } key) CheckAsset(opening, space, key, EnIssueSeverity.Warning, joined, subjects);
      else _issues.Warn(EnIssueCode.MapOpeningAssetMisfit, Invariant($"Opening {opening.Id} ({opening.Kind}) has no Asset, and {problem}."), subjects);
    }
  }

  /// <summary>The default asset of an opening, from the dominant theme there.</summary>
  /// <param name="opening">The opening.</param>
  /// <param name="faces">Reader of its space.</param>
  /// <param name="problem">Why there is none; empty when there is one.</param>
  /// <returns>Its key; null for none.</returns>
  private string? DefaultOf(LilOpening opening, ref SpaceAccessor faces, out string problem)
  {
    var at = opening.Rect.GetFace(opening.Rect.MinU, opening.Rect.MinV);
    var face = faces.GetFace(at);
    var (a, b) = (PathAt(ref faces, at.GetCell(EnFaceSide.A)), PathAt(ref faces, at.GetCell(EnFaceSide.B)));
    problem = "";
    if (ThemeBorders.Dominant(a, b, face.Dominant) is not { } path)
    {
      problem = "no theme is on either side of it";
      return null;
    }
    var role = ThemeBorders.RoleOf(_map.BoundaryTypes[face.BoundaryType].Kind, a, b);
    if (DefaultKeys.OpeningOf(path.Defaults, opening.Kind, role, opening.Secret) is { } key) return key;
    problem = $"theme \"{path.Path.Theme}\" has no default {(opening.Secret ? "secret " : "")}{opening.Kind} for {role}";
    return null;
  }

  /// <summary>Check the asset of an opening, in a joined row the part that stands there.</summary>
  private void CheckAsset(LilOpening opening, LilSpace space, string key, EnIssueSeverity severity, Dictionary<int, JoinedSides> joined, LilIssueSubject[] subjects)
  {
    var assets = _catalog.Assets.Assets;
    var isTurned = PanelFrame.IsTurned(opening.Rect.Axis, opening.Front);
    var drawnKey = OpeningParts.Standing(assets, key, joined.TryGetValue(opening.Id, out var sides) ? sides : default, isTurned, opening.Mirrored);
    var what = severity == EnIssueSeverity.Error ? "asset" : "default asset";
    foreach (var used in drawnKey == key ? new[] { key } : new[] { key, drawnKey })
    {
      if (AssetOf(used, EnThmAssetKind.Opening) is not null) continue;
      Report(EnIssueCode.MapOpeningAssetMisfit, $"its {what} \"{used}\" is no opening asset of the catalog");
      return;
    }

    var type = _map.BoundaryTypes[space.GetFace(opening.Rect.GetFace(opening.Rect.MinU, opening.Rect.MinV)).BoundaryType];
    var drawn = assets[drawnKey];
    if (!AssetRules.FitsOpening(assets[key], opening.Kind, type.Kind) || !AssetRules.FitsOpening(drawn, opening.Kind, type.Kind))
      Report(EnIssueCode.MapOpeningAssetMisfit, $"its {what} \"{key}\" can't be a {opening.Kind} in a {type.Kind}");
    if (!OpeningFit.FitsDepth(assets, drawn, type.Thickness))
      Report(EnIssueCode.MapOpeningAssetMisfit, Invariant($"its {what} \"{drawnKey}\" is too deep for a thickness of {type.Thickness} m"));

    if (drawn.Clear is { } clear)
    {
      var (rect, inset) = (opening.Rect, opening.Inset);
      var (width, height) = (rect.SizeU - inset.MinU - inset.MaxU, rect.SizeV - inset.MinV - inset.MaxV);
      if (!IsNear(clear.Width, width) || !IsNear(clear.Height, height))
        Report(EnIssueCode.MapOpeningClearDiffers,
          Invariant($"its Inset leaves {width:0.###} × {height:0.###} m, but its {what} \"{drawnKey}\" is {clear.Width:0.###} × {clear.Height:0.###} m"));
    }
    var hasRoom = drawn.Frame is not { } frame || CheckFrame(opening, space, OpeningParts.FrameInPlane(frame, isTurned), $"{what} \"{drawnKey}\"", Report);
    if (!IsNear(drawn.FrameProtrusion, opening.FrameProtrusion))
      _issues.Warn(EnIssueCode.MapOpeningProtrusionDiffers,
        Invariant($"Opening {opening.Id}: its FrameProtrusion is {opening.FrameProtrusion} m, but that of its {what} \"{drawnKey}\" is {drawn.FrameProtrusion} m."),
        subjects);
    if (OpeningParts.FrameInPlane(drawn.Frame ?? default, isTurned) is var widths && hasRoom && !IsSameFrame(widths, opening.Frame))
      _issues.Warn(EnIssueCode.MapOpeningFrameDiffers,
        Invariant($"Opening {opening.Id}: its Frame is {TextOf(opening.Frame)} m, but that of its {what} \"{drawnKey}\" ") +
          Invariant($"is {TextOf(widths)} m (MinU, MinV, MaxU, MaxV)."),
        subjects);
    if (opening.Secret && !Contains(assets[key].Tags, AssetRules.SecretTag))
      _issues.Warn(EnIssueCode.MapOpeningSecretUntagged,
        Invariant($"Opening {opening.Id}: it is secret, but its {what} \"{key}\" lacks the tag {AssetRules.SecretTag}."), subjects);

    void Report(EnIssueCode code, string text)
    {
      var message = Invariant($"Opening {opening.Id}: {text}.");
      if (severity == EnIssueSeverity.Error) _issues.Error(code, message, subjects);
      else _issues.Warn(code, message, subjects);
    }
  }

  /// <summary>
  /// Check that the frame has room between the clear area and what stands on the rect's edges. A frame without a lower edge needs
  /// none below: a threshold is there.
  /// </summary>
  /// <returns>Whether it has.</returns>
  private bool CheckFrame(LilOpening opening, LilSpace space, LilInset frame, string what, Action<EnIssueCode, string> report)
  {
    var (inset, trim) = (opening.Inset, OpeningTrims.Of(_map, space, opening.Rect));
    var narrow = new List<string>(4);
    Add("MinU", inset.MinU, trim.MinU, frame.MinU);
    Add("MaxU", inset.MaxU, trim.MaxU, frame.MaxU);
    if (frame.MinV > 0) Add("MinV", inset.MinV, trim.MinV, frame.MinV);
    Add("MaxV", inset.MaxV, trim.MaxV, frame.MaxV);
    if (narrow.Count > 0)
      report(EnIssueCode.MapOpeningFrameUnfit, $"its Inset has no room for the frame of its {what} beside what the walls and slabs around cover: {string.Join(", ", narrow)}");
    return narrow.Count == 0;

    void Add(string edge, float margin, float covered, float width)
    {
      if (margin < covered + width - MapTolerances.PositionEpsilon)
        narrow.Add(Invariant($"{edge} {margin:0.###} < {covered:0.###} + {width:0.###}"));
    }
  }

  /// <summary>Whether two frames have the same width on every side.</summary>
  private static bool IsSameFrame(LilInset a, LilInset b) =>
    IsNear(a.MinU, b.MinU) && IsNear(a.MinV, b.MinV) && IsNear(a.MaxU, b.MaxU) && IsNear(a.MaxV, b.MaxV);

  /// <summary>The widths of a frame for a message.</summary>
  private static string TextOf(LilInset frame) => Invariant($"({frame.MinU:0.###}, {frame.MinV:0.###}, {frame.MaxU:0.###}, {frame.MaxV:0.###})");

  /// <summary>Check the dressing on one side.</summary>
  private void CheckDressing(LilOpening opening, bool isBack, JoinedSides joined, LilIssueSubject[] subjects)
  {
    var (keyId, depth, field) = isBack
      ? (opening.DressingBack, opening.DressingBackDepth, "DressingBack")
      : (opening.DressingFront, opening.DressingFrontDepth, "DressingFront");
    if (keyId == 0) return;
    var key = _map.Strings[keyId];
    if (AssetOf(key, EnThmAssetKind.Dressing) is not { } dressing)
      _issues.Error(EnIssueCode.MapOpeningDressingUnfit,
        Invariant($"Opening {opening.Id}: its {field} \"{key}\" is no dressing asset of the catalog."), subjects);
    else if (!AssetRules.FitsDressing(dressing, opening.Kind))
      _issues.Error(EnIssueCode.MapOpeningDressingUnfit, Invariant($"Opening {opening.Id}: its {field} \"{key}\" can't dress a {opening.Kind}."), subjects);
    else
    {
      var isTurned = PanelFrame.IsTurned(opening.Rect.Axis, opening.Front);
      var drawn = OpeningParts.DressingDepth(_catalog.Assets.Assets, key, joined, isTurned, isBack, opening.Mirrored);
      if (!IsNear(drawn, depth))
        _issues.Warn(EnIssueCode.MapOpeningDressingDepthDiffers,
          Invariant($"Opening {opening.Id}: its {field}Depth is {depth} m, but \"{key}\" stands out {drawn} m there."), subjects);
    }
  }

  /// <summary>The faces of an opening name one dominant side: only that of the first one counts for its asset.</summary>
  private void CheckDominantOf(LilOpening opening, ref SpaceAccessor faces, LilIssueSubject[] subjects)
  {
    var rect = opening.Rect;
    var first = faces.GetFace(rect.GetFace(rect.MinU, rect.MinV)).Dominant;
    foreach (var at in rect.Faces())
    {
      if (faces.GetFace(at).Dominant == first) continue;
      _issues.Warn(EnIssueCode.MapOpeningDominantMixed, Invariant($"Opening {opening.Id}: its faces name different dominant sides."), subjects);
      return;
    }
  }

  /// <summary>Joined openings show one asset from one side; otherwise the row's parts don't match.</summary>
  private void CheckRows()
  {
    foreach (var link in MapObjects.Live(_map.ObjectLinks))
    {
      if (link.Kind != EnObjectLinkKind.Joined) continue;
      var (a, b) = (_map.Openings[link.A.Id - 1], _map.Openings[link.B.Id - 1]);
      var different = new[] { (a.Asset != b.Asset, "Asset"), (a.Front != b.Front, "Front"), (a.Mirrored != b.Mirrored, "Mirrored") }
        .Where(field => field.Item1).Select(field => field.Item2).ToList();
      if (different.Count > 0)
        _issues.Warn(EnIssueCode.MapOpeningRowMixed, Invariant($"Openings {a.Id} and {b.Id} are joined but differ in {string.Join(", ", different)}."),
          LilIssueSubject.Opening(a.Id), LilIssueSubject.Opening(b.Id), LilIssueSubject.ObjectLink(link.Id));
    }
  }
}
