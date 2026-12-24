using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the themes' default looks: each entry where it is listed, then the looks that result for every subtheme, zone and
/// knob value (one knob at a time, the others at their defaults).
/// </summary>
/// <remarks>
/// A problem of the merged looks is reported once, however many paths have it. Entries that are missing or of the wrong kind
/// are reported where they are listed and skipped afterwards.
/// </remarks>
internal static class DefaultsChecks
{
  /// <summary>Knob values when none is chosen: every knob takes its default.</summary>
  private static readonly IReadOnlyDictionary<string, string> DefaultKnobs = new Dictionary<string, string>();

  /// <summary>What a threshold stretches along: it fills the gap under a door through the whole wall.</summary>
  private const EnThmAxes AllAxes = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z;

  /// <summary>Surface roles that only the inside of a building has.</summary>
  private static readonly EnSurfaceRole[] InteriorSurfaces = [EnSurfaceRole.WallInterior, EnSurfaceRole.Ceiling];

  /// <summary>Boundary roles that need an enclosed space on one side at least.</summary>
  private static readonly EnBoundaryRole[] InteriorBoundaries = [EnBoundaryRole.InteriorWall, EnBoundaryRole.RoofSlab];

  /// <summary>Check the default looks of every theme.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    foreach (var theme in checks.Themes)
    {
      var path = PathOf(theme);
      CheckLevel(checks, $"{path}/defaults", theme.Defaults);
      foreach (var (key, subtheme) in theme.Subthemes) CheckLevel(checks, $"{path}/subthemes/{key}/defaults", subtheme.Defaults);
      foreach (var (key, zone) in theme.Zones) CheckLevel(checks, $"{path}/zones/{key}/defaults", zone.Defaults);
      foreach (var (knobKey, knob) in theme.Knobs)
        foreach (var (valueKey, value) in knob.Values) CheckLevel(checks, $"{path}/knobs/{knobKey}/{valueKey}/defaults", value.Defaults);

      CheckMissing(checks, path, theme);
      CheckRelief(checks, path, theme);
      CheckKnobExclusions(checks, path, theme);
    }
  }

  #region Single entries

  /// <summary>Check every entry of one level.</summary>
  private static void CheckLevel(CatalogChecks checks, string path, ThmDefaults? defaults)
  {
    if (defaults is null) return;
    foreach (var (role, key) in defaults.Finishes) checks.Find(path, checks.Assets.Materials, key, $"{role} material");
    foreach (var (role, key) in defaults.BoundaryTypes)
    {
      if (checks.Find(path, checks.Assets.BoundaryTypes, key, $"{role} boundary type") is { } type && type.Kind != AssetRules.KindOf(role))
        Misfit(checks, path, $"the {role} boundary type \"{key}\" is of kind {type.Kind}; it must be {AssetRules.KindOf(role)}");
    }
    if (defaults.Panels is { } panels) CheckPanels(checks, path, panels);
    if (defaults.Mass != null && checks.FindAsset(path, defaults.Mass, EnThmAssetKind.HalfPanel, "mass panel") is { Relief: not 0f })
      Misfit(checks, path, $"the mass panel \"{defaults.Mass}\" has relief; it must be flat");
    CheckOpenings(checks, path, defaults.Openings, "opening", isSecret: false);
    CheckOpenings(checks, path, defaults.SecretOpenings, "secret opening", isSecret: true);
    if (defaults.Filler != null) checks.FindAsset(path, defaults.Filler, EnThmAssetKind.Filler, "filler");
    if (defaults.Seams is { } seams)
    {
      foreach (var (key, name) in new[] { (seams.Floor, "floor"), (seams.Wall, "wall"), (seams.Ceiling, "ceiling"), (seams.Threshold, "threshold") })
        if (key != null && checks.FindAsset(path, key, EnThmAssetKind.Seam, $"{name} seam") is { } seam && name == "threshold" && seam.Stretch != AllAxes)
          Misfit(checks, path, $"the threshold seam \"{key}\" must stretch along X, Y and Z");
    }
    if (defaults.Features is not { } features) return;
    foreach (var (shape, key) in features.ByShape)
      if (checks.FindAsset(path, key, EnThmAssetKind.Feature, $"{shape} feature") is { } asset && !AssetRules.FitsStairShape(asset, shape))
        Misfit(checks, path, $"the feature \"{key}\" doesn't fit {shape} stairs");
    foreach (var (kind, key) in features.ByKind)
      if (checks.FindAsset(path, key, EnThmAssetKind.Feature, $"{kind} feature") is { } asset && !AssetRules.FitsFeatureKind(asset, kind))
        Misfit(checks, path, $"the feature \"{key}\" doesn't fit {kind}");
  }

  /// <summary>Check the panels listed by boundary type and by kind.</summary>
  private static void CheckPanels(CatalogChecks checks, string path, ThmPanelDefaults panels)
  {
    foreach (var (typeKey, set) in panels.ByType)
    {
      if (checks.Find(path, checks.Assets.BoundaryTypes, typeKey, "boundary type") is not { } type) continue;
      CheckPanelSet(checks, path, $"\"{typeKey}\"", set, panel => AssetRules.FitsBoundaryType(panel, typeKey, type.Kind));
      if (set.TwoSided is null && AssetRules.IsSeeThrough(type))
        Misfit(checks, path, $"the panels for \"{typeKey}\" lack a two-sided one, which a see-through boundary type needs");
    }
    foreach (var (kind, set) in panels.ByKind)
      CheckPanelSet(checks, path, kind.ToString(), set, panel => AssetRules.FitsBoundaryKind(panel, kind));
  }

  /// <summary>Check the panels of one boundary type or kind.</summary>
  private static void CheckPanelSet(CatalogChecks checks, string path, string place, ThmPanelSet set, Func<ThmAsset, bool> fits)
  {
    foreach (var (key, kind, name) in new[]
    {
      (set.TwoSided, EnThmAssetKind.Panel, "two-sided panel"),
      (set.Half, EnThmAssetKind.HalfPanel, "half panel"),
      (set.Fill, EnThmAssetKind.HalfPanel, "fill panel"),
    })
    {
      if (key is null || checks.FindAsset(path, key, kind, $"{name} for {place}") is not { } panel) continue;
      if (!fits(panel)) Misfit(checks, path, $"the {name} \"{key}\" doesn't fit {place}");
    }
    if (set.Fill is null || !checks.Assets.Assets.TryGetValue(set.Fill, out var fill) || fill.Kind != EnThmAssetKind.HalfPanel) return;
    if (fill.Stretch != (EnThmAxes.X | EnThmAxes.Z)) Misfit(checks, path, $"the fill panel \"{set.Fill}\" for {place} must stretch along X and Z");
    if (fill.Relief != 0f) Misfit(checks, path, $"the fill panel \"{set.Fill}\" for {place} has relief; it must be flat");
  }

  /// <summary>Check the openings listed by kind and role.</summary>
  private static void CheckOpenings(CatalogChecks checks, string path,
    IReadOnlyDictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> openings, string what, bool isSecret)
  {
    foreach (var (kind, roles) in openings)
    {
      if (kind == EnOpeningKind.Hole && roles.Count > 0)
        checks.Warn(EnIssueCode.CatalogDefaultUnused, path, $"the {what} for the kind {kind} is never used: a hole without an asset stays bare.");
      foreach (var (role, key) in roles)
      {
        if (checks.FindAsset(path, key, EnThmAssetKind.Opening, $"{role} {kind} {what}") is not { } asset) continue;
        if (!AssetRules.FitsOpening(asset, kind, AssetRules.KindOf(role))) Misfit(checks, path, $"the {what} \"{key}\" doesn't fit a {kind} in a {role}");
        if (isSecret && !asset.Tags.Contains(AssetRules.SecretTag)) Misfit(checks, path, $"the {what} \"{key}\" lacks the tag {AssetRules.SecretTag}");
      }
    }
  }

  /// <summary>Report a default that doesn't fit its place.</summary>
  private static void Misfit(CatalogChecks checks, string path, string problem) => checks.Error(EnIssueCode.CatalogDefaultMisfit, path, problem + ".");

  #endregion

  #region Merged looks

  /// <summary>
  /// Warn, once per subtheme (or for a theme without any), about defaults that builders rely on when they choose nothing:
  /// finishes, boundary types with panels, the mass panel, the filler and, for doors without a lower edge, the threshold. What only
  /// the inside of a building has isn't expected without an enclosed space.
  /// </summary>
  private static void CheckMissing(CatalogChecks checks, string themePath, ThmTheme theme)
  {
    foreach (var subthemeKey in SubthemesOf(theme))
    {
      var defaults = DefaultsResolver.Resolve(theme, subthemeKey, null, DefaultKnobs);
      var hasInside = HasEnclosedSpace(theme, subthemeKey);
      var missing = new List<string>();
      foreach (var role in Enum.GetValues(typeof(EnSurfaceRole)).Cast<EnSurfaceRole>())
        if (!defaults.Finishes.ContainsKey(role) && (hasInside || !InteriorSurfaces.Contains(role))) missing.Add($"finish {role}");
      foreach (var role in Enum.GetValues(typeof(EnBoundaryRole)).Cast<EnBoundaryRole>())
      {
        if (!hasInside && InteriorBoundaries.Contains(role)) continue;
        if (!defaults.BoundaryTypes.TryGetValue(role, out var typeKey)) missing.Add($"boundary type {role}");
        else if (checks.Assets.BoundaryTypes.TryGetValue(typeKey, out var type)) AddMissingPanels(missing, defaults, typeKey, type);
      }
      if (defaults.Mass is null) missing.Add("mass panel");
      if (defaults.Filler is null) missing.Add("filler");
      if (defaults.Seams?.Threshold is null && HasDoorWithoutLowerEdge(checks, defaults)) missing.Add("threshold seam");
      if (missing.Count == 0) continue;
      checks.Warn(EnIssueCode.CatalogDefaultMissing, subthemeKey is null ? themePath : $"{themePath}/subthemes/{subthemeKey}",
        $"no default for: {string.Join(", ", missing.Distinct())}.");
    }
  }

  /// <summary>
  /// Whether a default doorway or arch in a wall has a frame without a lower edge, so a threshold has to close the gap between it and
  /// the floors.
  /// </summary>
  private static bool HasDoorWithoutLowerEdge(CatalogChecks checks, ThmDefaults defaults) =>
    new[] { defaults.Openings, defaults.SecretOpenings }.SelectMany(openings => openings)
      .Where(entry => entry.Key is EnOpeningKind.Doorway or EnOpeningKind.Arch).SelectMany(entry => entry.Value)
      .Any(entry => AssetRules.KindOf(entry.Key) == EnBoundaryKind.Wall
        && checks.Assets.Assets.TryGetValue(entry.Value, out var asset) && asset is { Kind: EnThmAssetKind.Opening, Frame: { MinV: <= 0f } });

  /// <summary>
  /// Add the panels a boundary type lacks: a two-sided one when it is see-through, otherwise a half panel (its two sides may
  /// differ) and a fill panel (for openings and edges).
  /// </summary>
  private static void AddMissingPanels(List<string> missing, ThmDefaults defaults, string typeKey, ThmBoundaryType type)
  {
    var set = DefaultsResolver.PanelsFor(defaults, typeKey, type.Kind);
    if (AssetRules.IsSeeThrough(type))
    {
      if (set?.TwoSided is null) missing.Add($"two-sided panel for {typeKey}");
      return;
    }
    if (set?.Half is null) missing.Add($"half panel for {typeKey}");
    if (set?.Fill is null) missing.Add($"fill panel for {typeKey}");
  }

  /// <summary>
  /// Warn about default half panels that stand out further than the frame of a default opening in the same boundary role: they
  /// would stand in front of it.
  /// </summary>
  private static void CheckRelief(CatalogChecks checks, string themePath, ThmTheme theme)
  {
    var reported = new HashSet<(string Panel, string Opening)>();
    foreach (var look in LooksOf(theme))
    {
      foreach (var openings in new[] { look.Defaults.Openings, look.Defaults.SecretOpenings })
      {
        foreach (var (role, openingKey) in openings.Values.SelectMany(roles => roles))
        {
          if (!look.Defaults.BoundaryTypes.TryGetValue(role, out var typeKey)) continue;
          if (DefaultsResolver.PanelsFor(look.Defaults, typeKey, AssetRules.KindOf(role))?.Half is not { } panelKey) continue;
          if (!checks.Assets.Assets.TryGetValue(openingKey, out var opening) || !checks.Assets.Assets.TryGetValue(panelKey, out var panel)) continue;
          if (opening.Kind != EnThmAssetKind.Opening || panel.Kind != EnThmAssetKind.HalfPanel) continue;
          if (!(panel.Relief > opening.FrameProtrusion + MapTolerances.PositionEpsilon) || !reported.Add((panelKey, openingKey))) continue;
          checks.Warn(EnIssueCode.CatalogReliefTooDeep, themePath,
            Text($"the half panel \"{panelKey}\" stands out {panel.Relief} m, further than the frame of \"{openingKey}\" ({opening.FrameProtrusion} m){look.Where}."));
        }
      }
    }
  }

  /// <summary>Warn about defaults with a tag that the knob value in use excludes; the value should replace them.</summary>
  private static void CheckKnobExclusions(CatalogChecks checks, string themePath, ThmTheme theme)
  {
    var reported = new HashSet<(string Knob, string Value, bool IsMaterial, string Key)>();
    foreach (var look in LooksOf(theme))
    {
      if (look.Knob is not { } knob) continue;
      var exclude = theme.Knobs[knob.Key].Values[knob.Value].Exclude;
      if (exclude.Count == 0) continue;
      foreach (var key in look.Defaults.Finishes.Values)
        if (checks.Assets.Materials.TryGetValue(key, out var material)) Report(key, material.Tags, isMaterial: true);
      foreach (var key in DefaultKeys.AssetsOf(look.Defaults))
        if (checks.Assets.Assets.TryGetValue(key, out var asset)) Report(key, asset.Tags, isMaterial: false);

      void Report(string key, IReadOnlyList<string> tags, bool isMaterial)
      {
        if (!IncludeMatcher.HasAny(tags, exclude) || !reported.Add((knob.Key, knob.Value, isMaterial, key))) return;
        checks.Warn(EnIssueCode.CatalogKnobExcludesDefault, $"{themePath}/knobs/{knob.Key}/{knob.Value}",
          $"the default {(isMaterial ? "material" : "asset")} \"{key}\" has the excluded tag {tags.First(exclude.Contains)}{look.Where}.");
      }
    }
  }

  #endregion

  #region Paths

  /// <summary>The merged defaults of one path and knob choice.</summary>
  /// <param name="Defaults">The merged defaults.</param>
  /// <param name="Knob">The chosen knob value; null when all are at their defaults.</param>
  /// <param name="Where">Where it is used, for the end of a message; empty for the theme alone.</param>
  private readonly record struct Look(ThmDefaults Defaults, (string Key, string Value)? Knob, string Where);

  /// <summary>
  /// The looks of a theme: every subtheme (or none) with no zone and with each of its zones, for the default knob values and
  /// then for each value of each knob.
  /// </summary>
  private static IEnumerable<Look> LooksOf(ThmTheme theme)
  {
    var knobs = new List<(string Key, string Value)?> { null };
    foreach (var (key, knob) in theme.Knobs)
      foreach (var value in knob.Values.Keys) knobs.Add((key, value));

    foreach (var subtheme in SubthemesOf(theme))
    {
      foreach (var zone in ZonesOf(theme, subtheme).Prepend<string?>(null))
      {
        foreach (var knob in knobs)
        {
          var chosen = knob is { } choice ? new Dictionary<string, string> { [choice.Key] = choice.Value } : DefaultKnobs;
          var place = string.Join(", ", new[]
          {
            subtheme is null ? null : $"subtheme {subtheme}",
            zone is null ? null : $"zone {zone}",
            knob is { } named ? $"{named.Key} = {named.Value}" : null,
          }.OfType<string>());
          yield return new Look(DefaultsResolver.Resolve(theme, subtheme, zone, chosen), knob, place.Length == 0 ? "" : $" ({place})");
        }
      }
    }
  }

  /// <summary>Keys of a theme's subthemes; a single null for a theme without any.</summary>
  private static IEnumerable<string?> SubthemesOf(ThmTheme theme) => theme.Subthemes.Count == 0 ? [null] : (IEnumerable<string?>)theme.Subthemes.Keys;

  /// <summary>Keys of the zones a subtheme allows; all without a subtheme or a list.</summary>
  private static IEnumerable<string> ZonesOf(ThmTheme theme, string? subtheme)
  {
    var allowed = subtheme is null ? [] : theme.Subthemes[subtheme].Zones;
    return theme.Zones.Keys.Where(zone => allowed.Count == 0 || allowed.Contains(zone));
  }

  /// <summary>Whether a subtheme, or one of its zones, is enclosed.</summary>
  private static bool HasEnclosedSpace(ThmTheme theme, string? subtheme)
  {
    var enclosure = (subtheme is null ? null : theme.Subthemes[subtheme].Enclosure) ?? theme.Enclosure;
    return enclosure == EnEnclosure.Enclosed || ZonesOf(theme, subtheme).Any(zone => (theme.Zones[zone].Enclosure ?? enclosure) == EnEnclosure.Enclosed);
  }

  #endregion
}
