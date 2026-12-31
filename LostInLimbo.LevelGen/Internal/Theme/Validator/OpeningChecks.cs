using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks openings and what belongs to them: their sizes, components, joined parts and mirrored twins, and dressings.
/// </summary>
internal static class OpeningChecks
{
  /// <summary>Check every opening, component and dressing.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var parts = new HashSet<string>(checks.Assets.Assets.Values.Where(asset => asset.Parts != null)
      .SelectMany(asset => new[] { asset.Parts!.Left, asset.Parts.Middle, asset.Parts.Right }));
    var needDepth = new HashSet<string>(checks.Assets.Assets.Values.SelectMany(asset => asset.Components)
      .Where(component => component.Place != EnOpeningPlace.Through).SelectMany(component => component.GetAssets()));

    foreach (var (key, asset) in checks.Assets.Assets)
    {
      var path = $"{AssetsPath}/{key}";
      switch (asset.Kind)
      {
        case EnThmAssetKind.Opening:
          CheckSizes(checks, path, asset);
          CheckOpeningFits(checks, path, asset);
          CheckComponents(checks, path, asset);
          CheckParts(checks, path, asset);
          CheckMirror(checks, path, key, asset);
          CheckThreshold(checks, path, asset);
          if (!parts.Contains(key)) CheckMinimumSize(checks, path, asset);
          break;
        case EnThmAssetKind.OpeningPart:
          CheckDepth(checks, path, asset);
          if (asset.Depth is null && needDepth.Contains(key))
            checks.Error(EnIssueCode.CatalogAssetFieldMissing, path, "Depth is missing; only a component standing through the wall does without.");
          break;
        case EnThmAssetKind.Dressing:
          if (asset.Fits is { Dresses.Count: 0 }) checks.Error(EnIssueCode.CatalogAssetFitsInvalid, path, "Fits names no opening kind to dress.");
          if (asset.Anchor is { } anchor && !IsFraction(anchor)) ReportAnchor(checks, path, "Anchor", anchor);
          if (OpeningParts.DressingDepth(asset) is var depth && depth >= MapRules.MaxDressingDepth)
            ReportSize(checks, path, Text($"it stands out {depth} m of the wall, but a dressing must stay below {MapRules.MaxDressingDepth} m"));
          CheckParts(checks, path, asset);
          CheckMirror(checks, path, key, asset);
          break;
      }
    }
  }

  /// <summary>Report an anchor outside the clear area.</summary>
  private static void ReportAnchor(CatalogChecks checks, string path, string name, System.Numerics.Vector2 anchor) =>
    checks.Error(EnIssueCode.CatalogAnchorInvalid, path, Text($"{name} {anchor} must lie between 0 and 1 on both axes."));

  #region Sizes and fit

  /// <summary>Check the lengths of an opening.</summary>
  private static void CheckSizes(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Clear is { } clear && !(IsPositive(clear.Width) && IsPositive(clear.Height)))
      ReportSize(checks, path, Text($"Clear {clear.Width} x {clear.Height} must be finite and above 0"));
    if (asset.Frame is { } frame && !(IsNotNegative(frame.MinU) && IsNotNegative(frame.MinV) && IsNotNegative(frame.MaxU) && IsNotNegative(frame.MaxV)))
      ReportSize(checks, path, Text($"Frame (MinU {frame.MinU}, MinV {frame.MinV}, MaxU {frame.MaxU}, MaxV {frame.MaxV}) must be finite and at least 0 on every side"));
    if (!MapRules.IsValidFrameProtrusion(asset.FrameProtrusion))
      ReportSize(checks, path, Text($"FrameProtrusion {asset.FrameProtrusion} must be at least 0 and below {MapRules.MaxFrameProtrusion} m"));
    if (asset.OpeningClearance is { } clearance && !(IsNotNegative(clearance.Front) && IsNotNegative(clearance.Back)))
      ReportSize(checks, path, Text($"OpeningClearance {clearance.Front} and {clearance.Back} must be finite and at least 0"));
    CheckDepth(checks, path, asset);
  }

  /// <summary>Check a depth, when set.</summary>
  private static void CheckDepth(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Depth is { } depth && !IsPositive(depth)) ReportSize(checks, path, Text($"Depth {depth} must be finite and above 0"));
  }

  /// <summary>Report a length out of range.</summary>
  private static void ReportSize(CatalogChecks checks, string path, string problem) =>
    checks.Error(EnIssueCode.CatalogAssetSizeInvalid, path, problem + ".");

  /// <summary>Check that an opening names a kind, and a boundary kind for each.</summary>
  private static void CheckOpeningFits(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Fits is not { } fits) return;
    if (fits.Openings.Count == 0) checks.Error(EnIssueCode.CatalogAssetFitsInvalid, path, "Fits names no opening kind.");
    foreach (var (kind, boundaries) in fits.Openings)
      if (boundaries.Count == 0) checks.Error(EnIssueCode.CatalogAssetFitsInvalid, path, $"Fits names no boundary kind for {kind}.");
  }

  /// <summary>
  /// Warn when the clear size is below the default minimum of a kind the asset fits. A doorway or arch whose outline fits one
  /// row of cells is crawled through; a higher one is walked through.
  /// </summary>
  private static void CheckMinimumSize(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Clear is not { } clear || asset.Frame is not { } frame || asset.Fits is not { } fits) return;
    if (!IsPositive(clear.Width) || !IsPositive(clear.Height)) return;
    var rows = frame.MinV + clear.Height + frame.MaxV <= 1f + MapTolerances.PositionEpsilon ? 1 : 2;
    var tooSmall = new List<string>();
    foreach (var kind in fits.Openings.Keys)
    {
      var (width, height) = MapObjectChecks.MinimumSize(CnfValidMapOpt.Default, kind, rows);
      if (clear.Width < width - MapTolerances.PositionEpsilon || clear.Height < height - MapTolerances.PositionEpsilon)
        tooSmall.Add(Text($"{kind} ({width} x {height} m)"));
    }
    if (tooSmall.Count > 0)
      checks.Warn(EnIssueCode.CatalogOpeningTooSmall, path, Text($"Clear {clear.Width} x {clear.Height} m is below the minimum for {string.Join(", ", tooSmall)}."));
  }

  #endregion

  #region Components, parts and mirrored twins

  /// <summary>Check where the opening's own model stands and its components.</summary>
  private static void CheckComponents(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Place == EnOpeningPlace.Through)
      checks.Error(EnIssueCode.CatalogComponentInvalid, path, "Place is Through, but the asset's own model isn't scaled in depth.");
    for (var index = 0; index < asset.Components.Count; index++)
    {
      var component = asset.Components[index];
      var name = Invariant($"component {index}");
      checks.CheckDefined(path, Invariant($"Components[{index}].Place"), component.Place);
      checks.CheckFlags(path, Invariant($"Components[{index}].Closes"), component.Closes);
      if (component.Anchor is { } anchor && !IsFraction(anchor)) ReportAnchor(checks, path, $"the anchor of {name}", anchor);
      if (component.Closes != EnOpeningEdges.None && component.Place != EnOpeningPlace.Through)
        checks.Error(EnIssueCode.CatalogComponentInvalid, path, $"{name} closes edges, which only one standing through the wall can.");
      if (component.Hinge is { } hinge) CheckHinge(checks, path, index, component, hinge);
      CheckPart(checks, path, asset, component, component.Asset, name);
      CheckAlternatives(checks, path, asset, component, index);
    }
    CheckOutlinePlaces(checks, path, asset);
  }

  /// <summary>Check one of the assets a component may be.</summary>
  private static void CheckPart(CatalogChecks checks, string path, ThmAsset asset, ThmOpeningComponent component, string key, string name)
  {
    if (checks.FindAsset(path, key, EnThmAssetKind.OpeningPart, name) is not { } part) return;
    if (component.Place == EnOpeningPlace.Through && (part.Stretch & EnThmAxes.Y) == 0)
      checks.Error(EnIssueCode.CatalogComponentInvalid, path, $"{name} (\"{key}\") stands through the wall but doesn't stretch along Y.");
    if (component.Hinge is { } moved && moved.Offset != default && part.Box is null)
      checks.Error(EnIssueCode.CatalogComponentInvalid, path, $"the hinge of {name} is away from its anchor, but \"{key}\" has no Box that says where the part is then.");
    CheckVariantCount(checks, path, asset, key, part);
  }

  /// <summary>Check what a component may be instead of its own asset.</summary>
  private static void CheckAlternatives(CatalogChecks checks, string path, ThmAsset asset, ThmOpeningComponent component, int index)
  {
    checks.CheckDefined(path, Invariant($"Components[{index}].AlternativeScope"), component.AlternativeScope);
    var seen = new HashSet<string> { component.Asset };
    for (var number = 0; number < component.Alternatives.Count; number++)
    {
      var alternative = component.Alternatives[number];
      var name = Invariant($"alternative {number} of component {index}");
      checks.CheckWeight(path, $"the weight of {name}", alternative.Weight);
      if (seen.Add(alternative.Asset)) CheckPart(checks, path, asset, component, alternative.Asset, name);
      else checks.Error(EnIssueCode.CatalogComponentInvalid, path, $"{name} is \"{alternative.Asset}\" once more; give one of them a higher weight instead.");
    }
  }

  /// <summary>Check how a component turns, and that it is one that can.</summary>
  private static void CheckHinge(CatalogChecks checks, string path, int index, ThmOpeningComponent component, ThmHinge hinge)
  {
    const float halfTurn = 180f;
    checks.CheckDefined(path, Invariant($"Components[{index}].Hinge.Axis"), hinge.Axis);
    if (!component.Moves) Report("but doesn't move");
    if (component.Place == EnOpeningPlace.Through) Report("but stands through the wall, where it is stretched");
    else if (component.Anchor is null) Report("but no anchor to measure it from");
    if (!(float.IsFinite(hinge.Offset.X) && float.IsFinite(hinge.Offset.Y) && float.IsFinite(hinge.Offset.Z)))
      Report(Invariant($"whose Offset {hinge.Offset} isn't finite"));
    if (!(MathF.Abs(hinge.OpenAngle) is > 0f and <= halfTurn))
      Report(Invariant($"whose OpenAngle {hinge.OpenAngle} must be from -{halfTurn} to {halfTurn} degrees and not 0"));

    void Report(string problem) => checks.Error(EnIssueCode.CatalogComponentInvalid, path, Invariant($"component {index} has a hinge, {problem}."));
  }

  /// <summary>
  /// Check that at most one piece on the opening's outline stands at each place: its own model and the components without an
  /// anchor, those through the wall aside. Two would always overlap, so the asset would fit no wall.
  /// </summary>
  private static void CheckOutlinePlaces(CatalogChecks checks, string path, ThmAsset asset)
  {
    var taken = new Dictionary<EnOpeningPlace, string> { [asset.Place] = "its own model" };
    for (var index = 0; index < asset.Components.Count; index++)
    {
      var component = asset.Components[index];
      if (component.Anchor != null || component.Place == EnOpeningPlace.Through || taken.TryAdd(component.Place, Invariant($"component {index}"))) continue;
      checks.Error(EnIssueCode.CatalogComponentInvalid, path,
        Invariant($"component {index} stands at the same place ({component.Place}) as {taken[component.Place]}, so they always overlap."));
    }
  }

  /// <summary>Check the threshold an opening brings along.</summary>
  private static void CheckThreshold(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Threshold is not { } key || AssetRules.IsNoThreshold(key) || checks.FindAsset(path, key, EnThmAssetKind.Seam, "threshold") is not { } threshold) return;
    if (!AssetRules.FillsGap(threshold))
      checks.Error(EnIssueCode.CatalogComponentInvalid, path, $"the threshold \"{key}\" must stretch along X, Y and Z.");
    if (asset.Frame is { MinV: > 0f })
      checks.Warn(EnIssueCode.CatalogThresholdUnused, path, $"the threshold \"{key}\" is never used, because the frame has a lower edge.");
  }

  /// <summary>Check the assets of a joined row.</summary>
  private static void CheckParts(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Parts is not { } parts) return;
    var found = new List<ThmAsset>(3);
    foreach (var (key, name) in new[] { (parts.Left, "left part"), (parts.Middle, "middle part"), (parts.Right, "right part") })
    {
      if (checks.FindAsset(path, key, asset.Kind, name) is not { } part) continue;
      found.Add(part);
      if (!KindsOf(asset).SetEquals(KindsOf(part)))
        checks.Error(EnIssueCode.CatalogPartKindsDiffer, path, $"the {name} \"{key}\" fits other opening kinds than the asset itself.");
      CheckVariantCount(checks, path, asset, key, part);
    }
    if (asset.Kind == EnThmAssetKind.Opening && found.Any(part => part.Place != found[0].Place || !IsSameDepth(part.Depth, found[0].Depth)))
      checks.Warn(EnIssueCode.CatalogPartsUneven, path, "its parts differ in Place or Depth, so the frame jumps at the joint.");
  }

  /// <summary>Check that a mirrored twin can stand in for its asset: the same size, place and fit, with left and right swapped.</summary>
  private static void CheckMirror(CatalogChecks checks, string path, string ownKey, ThmAsset asset)
  {
    if (asset.Mirror is not { } key || checks.FindAsset(path, key, asset.Kind, "mirrored twin") is not { } twin) return;
    CheckVariantCount(checks, path, asset, key, twin);
    if (twin.Mirror is { } back && back != ownKey && back != key)
      checks.Error(EnIssueCode.CatalogMirrorDiffers, path, $"its mirrored twin \"{key}\" names a third asset, \"{back}\", as its own twin.");
    var differences = new List<string>();
    if (!HaveSameFits(asset, twin)) differences.Add("Fits");
    if (asset.Kind == EnThmAssetKind.Opening)
    {
      if (asset.Clear is { } clear && twin.Clear is { } twinClear
        && !(IsSameLength(clear.Width, twinClear.Width) && IsSameLength(clear.Height, twinClear.Height))) differences.Add("Clear");
      if (asset.Frame is { } frame && twin.Frame is { } twinFrame && !IsMirrored(frame, twinFrame)) differences.Add("Frame (left and right swapped)");
      if (!IsSameLength(asset.FrameProtrusion, twin.FrameProtrusion)) differences.Add("FrameProtrusion");
      if (!IsSameDepth(asset.Depth, twin.Depth)) differences.Add("Depth");
      if (asset.Place != twin.Place) differences.Add("Place");
    }
    if (!HaveSameAlternatives(checks, asset, twin)) differences.Add("Alternatives (their number, weights, tags or scope, component by component)");
    if (differences.Count > 0)
      checks.Error(EnIssueCode.CatalogMirrorDiffers, path, $"its mirrored twin \"{key}\" differs in {string.Join(", ", differences)}.");
  }

  /// <summary>Warn when an asset that takes its look from another one by number, such as a part of an opening, has another number of looks.</summary>
  /// <param name="checks">Where issues go.</param>
  /// <param name="path">Path of the asset that gives the look.</param>
  /// <param name="asset">That asset.</param>
  /// <param name="otherKey">Key of the asset that takes it.</param>
  /// <param name="other">The asset that takes it.</param>
  public static void CheckVariantCount(CatalogChecks checks, string path, ThmAsset asset, string otherKey, ThmAsset other)
  {
    if (other.Variants.Count > 0 && other.Variants.Count != asset.Variants.Count)
      checks.Warn(EnIssueCode.CatalogVariantCountDiffers, path,
        Invariant($"\"{otherKey}\" has {other.Variants.Count} variant(s) and the asset itself {asset.Variants.Count}, but looks are matched by number."));
  }

  /// <summary>The opening kinds an opening can be or a dressing dresses.</summary>
  private static HashSet<EnOpeningKind> KindsOf(ThmAsset asset) =>
    asset.Fits is not { } fits ? [] : new HashSet<EnOpeningKind>(asset.Kind == EnThmAssetKind.Opening ? fits.Openings.Keys : fits.Dresses);

  /// <summary>Whether two openings, or two dressings, fit the same places.</summary>
  private static bool HaveSameFits(ThmAsset asset, ThmAsset other)
  {
    if (!KindsOf(asset).SetEquals(KindsOf(other))) return false;
    if (asset.Kind != EnThmAssetKind.Opening || asset.Fits is not { } fits || other.Fits is not { } otherFits) return true;
    return fits.Openings.All(entry => new HashSet<EnBoundaryKind>(entry.Value).SetEquals(otherFits.Openings[entry.Key]));
  }

  /// <summary>
  /// Whether two openings draw the same alternatives, by their place in the list. Tags count where there is something to draw, because
  /// preferences for them change the weights.
  /// </summary>
  private static bool HaveSameAlternatives(CatalogChecks checks, ThmAsset asset, ThmAsset twin)
  {
    for (var index = 0; index < Math.Max(asset.Components.Count, twin.Components.Count); index++)
    {
      var own = index < asset.Components.Count ? asset.Components[index] : new ThmOpeningComponent();
      var other = index < twin.Components.Count ? twin.Components[index] : new ThmOpeningComponent();
      if (own.Alternatives.Count == 0 && other.Alternatives.Count == 0) continue;
      if (own.AlternativeScope != other.AlternativeScope || !WeightsOf(own).SequenceEqual(WeightsOf(other))
        || own.GetAssets().Zip(other.GetAssets(), HaveSameTags).Contains(false)) return false;
    }
    return true;

    static IEnumerable<float> WeightsOf(ThmOpeningComponent component) => component.Alternatives.Select(alternative => alternative.Weight);

    // An unknown asset is reported on its own.
    bool HaveSameTags(string first, string second) => !checks.Assets.Assets.TryGetValue(first, out var a) || !checks.Assets.Assets.TryGetValue(second, out var b)
      || new HashSet<string>(a.Tags).SetEquals(b.Tags);
  }

  /// <summary>Whether two frames are the same with left and right swapped.</summary>
  private static bool IsMirrored(LilInset frame, LilInset twin) =>
    IsSameLength(frame.MinU, twin.MaxU) && IsSameLength(frame.MaxU, twin.MinU) && IsSameLength(frame.MinV, twin.MinV) && IsSameLength(frame.MaxV, twin.MaxV);

  /// <summary>Whether two depths are the same; a missing one is reported on its own.</summary>
  private static bool IsSameDepth(float? first, float? second) => first is not { } a || second is not { } b || IsSameLength(a, b);

  #endregion
}
