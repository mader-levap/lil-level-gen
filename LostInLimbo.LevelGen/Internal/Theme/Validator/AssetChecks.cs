using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Serialization;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the shared tables: boundary types, materials, and what all kinds of assets have in common; also entities, half
/// panels and features. Openings and what belongs to them are in <see cref="OpeningChecks"/>.
/// </summary>
internal static class AssetChecks
{
  /// <summary>Check the catalog's id and all three tables.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var assets = checks.Assets;
    checks.CheckVersion(AssetsPath, assets.CatalogVersion);
    checks.CheckId(AssetsPath, assets.Id);
    if (assets.Meta is { } meta) CheckMeta(checks, meta);
    foreach (var (key, type) in assets.BoundaryTypes) CheckBoundaryType(checks, $"{BoundaryTypesPath}/{key}", key, type);
    foreach (var (key, material) in assets.Materials)
    {
      var path = $"{MaterialsPath}/{key}";
      checks.CheckKey(path, key);
      checks.CheckTags(path, material.Tags, "tag");
    }
    foreach (var (key, asset) in assets.Assets) CheckAsset(checks, $"{AssetsPath}/{key}", key, asset);
  }

  /// <summary>Check the technical facts of the whole catalog.</summary>
  private static void CheckMeta(CatalogChecks checks, ThmCatalogMeta meta)
  {
    CheckMetaNumber(checks, AssetsPath, "TextureRes", meta.TextureRes);
    checks.CheckTags(AssetsPath, meta.TriangleBudget.Keys, "tag of a triangle budget");
    foreach (var (tag, triangles) in meta.TriangleBudget) CheckMetaNumber(checks, AssetsPath, $"TriangleBudget of the tag \"{tag}\"", triangles);
  }

  /// <summary>Check that a number among technical facts is above 0, if there is one.</summary>
  private static void CheckMetaNumber(CatalogChecks checks, string path, string name, int? number)
  {
    if (number is <= 0) checks.Error(EnIssueCode.CatalogMetaInvalid, path, Invariant($"Meta.{name} is {number}, but must be above 0."));
  }

  /// <summary>Check that a boundary type can be added to a map.</summary>
  private static void CheckBoundaryType(CatalogChecks checks, string path, string key, ThmBoundaryType type)
  {
    checks.CheckKey(path, key);
    checks.CheckDefined(path, "Kind", type.Kind);
    checks.CheckFlags(path, "Flags", type.Flags);
    if (type.Kind == EnBoundaryKind.None) checks.Error(EnIssueCode.CatalogBoundaryTypeInvalid, path, "Kind is missing.");
    if (!MapRules.IsValidBoundaryThickness(type.Thickness, isEntryZero: false))
      checks.Error(EnIssueCode.CatalogBoundaryTypeInvalid, path, Text($"Thickness {type.Thickness} must be above 0 and below 1 m."));
  }

  /// <summary>Check one asset, except what only openings have.</summary>
  private static void CheckAsset(CatalogChecks checks, string path, string key, ThmAsset asset)
  {
    checks.CheckKey(path, key);
    if (AssetRules.IsNoThreshold(key)) checks.Error(EnIssueCode.CatalogKeyInvalid, path, $"the key \"{key}\" says that a door has no threshold, so no asset may have it.");
    checks.CheckTags(path, asset.Tags, "tag");
    checks.CheckDefined(path, "Kind", asset.Kind);
    checks.CheckFlags(path, "Stretch", asset.Stretch);
    checks.CheckDefined(path, "VariantScope", asset.VariantScope);
    checks.CheckFlags(path, "Occupancy", asset.Occupancy);
    checks.CheckDefined(path, "Mount", asset.Mount);
    checks.CheckDefined(path, "Place", asset.Place);
    if (asset.RestFaces is { } restFaces) checks.CheckFlags(path, "RestFaces", restFaces);
    if (asset.Fits is { } fits) CheckFits(checks, path, fits);
    CheckMetaNumber(checks, path, "Triangles", asset.Meta?.Triangles);
    if (asset.Meta?.TextureSize is { } size && (size.Width <= 0 || size.Height <= 0))
      checks.Error(EnIssueCode.CatalogMetaInvalid, path, Invariant($"Meta.TextureSize is {size.Width} x {size.Height}, but both sides must be above 0."));

    if (asset.Kind == EnThmAssetKind.None) checks.Error(EnIssueCode.CatalogAssetKindMissing, path, "Kind is missing.");
    else if (EnumBytes.IsDefined(asset.Kind)) AssetFields.Check(checks, path, asset);

    CheckMaterialSlots(checks, path, asset);
    CheckVariants(checks, path, asset);
    if (asset.Light is { } light) CheckLight(checks, path, light);
    CheckBox(checks, path, asset);
    if (!IsNotNegative(asset.Relief)) checks.Error(EnIssueCode.CatalogAssetSizeInvalid, path, Text($"Relief {asset.Relief} must be finite and at least 0."));
  }

  /// <summary>Check the enum values and keys in what an asset fits.</summary>
  private static void CheckFits(CatalogChecks checks, string path, ThmFits fits)
  {
    foreach (var key in fits.BoundaryTypes) checks.Find(path, checks.Assets.BoundaryTypes, key, "boundary type");
    foreach (var kind in fits.BoundaryKinds.Concat(fits.Openings.Values.SelectMany(kinds => kinds)))
    {
      checks.CheckDefined(path, "Fits", kind);
      if (kind == EnBoundaryKind.None) checks.Error(EnIssueCode.CatalogAssetFitsInvalid, path, "Fits names the boundary kind None.");
    }
    foreach (var kind in fits.FeatureKinds) checks.CheckDefined(path, "Fits.FeatureKinds", kind);
    foreach (var shape in fits.Shapes) checks.CheckDefined(path, "Fits.Shapes", shape);
    foreach (var kind in fits.Dresses) checks.CheckDefined(path, "Fits.Dresses", kind);
  }

  #region Materials and light

  /// <summary>Highest material number of the piece that a kind's slots may read; -1 for none.</summary>
  private static int MaxPieceIndex(EnThmAssetKind kind) => kind switch
  {
    EnThmAssetKind.HalfPanel => 0,
    EnThmAssetKind.Panel or EnThmAssetKind.Seam => 1,
    EnThmAssetKind.Filler => 2,
    _ => -1,
  };

  /// <summary>Check the material slots.</summary>
  private static void CheckMaterialSlots(CatalogChecks checks, string path, ThmAsset asset)
  {
    var names = new HashSet<string>();
    var maxIndex = MaxPieceIndex(asset.Kind);
    foreach (var slot in asset.MaterialSlots)
    {
      var name = $"material slot \"{slot.Slot}\"";
      if (string.IsNullOrWhiteSpace(slot.Slot)) checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path, "a material slot has no name.");
      else if (!names.Add(slot.Slot)) checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path, $"the {name} is listed twice.");
      checks.CheckDefined(path, "From", slot.From);

      if (slot.From is EnThmMaterialSource.Fixed or EnThmMaterialSource.Wall)
      {
        var isFixed = slot.From == EnThmMaterialSource.Fixed;
        if (slot.Material is null)
          checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path, isFixed ? $"the fixed {name} has no material." : $"the {name} has no material for places without a wall.");
        else checks.Find(path, checks.Assets.Materials, slot.Material, "material");
        if (!isFixed && EnumBytes.IsDefined(asset.Kind) && asset.Kind is not (EnThmAssetKind.None or EnThmAssetKind.Entity))
          checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path, $"the {name} takes the finish of a wall, which only entities can, not the kind {asset.Kind}.");
      }
      else if (slot.From == EnThmMaterialSource.Piece)
      {
        if (slot.Material != null)
          checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path, $"the {name} takes its material from the piece, so it can't name one.");
        if (!EnumBytes.IsDefined(asset.Kind) || asset.Kind == EnThmAssetKind.None) continue;
        if (maxIndex < 0) checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path, $"pieces of the kind {asset.Kind} have no materials for the {name}.");
        else if (slot.Index < 0 || slot.Index > maxIndex)
          checks.Error(EnIssueCode.CatalogMaterialSlotInvalid, path,
            Invariant($"the index {slot.Index} of the {name} must be 0 to {maxIndex} for the kind {asset.Kind}."));
      }
    }
  }

  /// <summary>Check the variants.</summary>
  private static void CheckVariants(CatalogChecks checks, string path, ThmAsset asset)
  {
    for (var index = 0; index < asset.Variants.Count; index++)
    {
      var variant = asset.Variants[index];
      checks.CheckWeight(path, Invariant($"the weight of variant {index}"), variant.Weight);
      checks.CheckTags(path, variant.Tags, Invariant($"tag of variant {index}"));
      foreach (var (name, material) in variant.Materials)
      {
        checks.Find(path, checks.Assets.Materials, material, "material");
        var slot = asset.MaterialSlots.FirstOrDefault(candidate => candidate.Slot == name);
        if (slot is null) checks.Error(EnIssueCode.CatalogVariantInvalid, path,
          Invariant($"variant {index} names the material slot \"{name}\", which doesn't exist."));
        else if (slot.From == EnThmMaterialSource.Piece)
          checks.Error(EnIssueCode.CatalogVariantInvalid, path,
            Invariant($"variant {index} can't replace the material slot \"{name}\", which reads the piece."));
      }
    }
  }

  /// <summary>Check a light.</summary>
  private static void CheckLight(CatalogChecks checks, string path, ThmLight light)
  {
    checks.CheckDefined(path, "Light.Kind", light.Kind);
    if (!IsColor(light.Color)) checks.Error(EnIssueCode.CatalogLightInvalid, path, $"the light's color \"{light.Color}\" must look like #RRGGBB.");
    if (!IsNotNegative(light.Intensity) || !IsNotNegative(light.Range) || !IsFinite(light.Offset))
      checks.Error(EnIssueCode.CatalogLightInvalid, path, "the light's intensity, range and offset must be finite, the first two at least 0.");
    var hasProfile = light.Profile.Count > 0;
    if (hasProfile && (light.Profile.Count is < MinProfileValues or > MaxProfileValues || !light.Profile.All(IsNotNegative) || light.Profile.All(value => value == 0f)))
      checks.Error(EnIssueCode.CatalogLightInvalid, path,
        Text($"the light's profile needs {MinProfileValues} to {MaxProfileValues} finite numbers, at least 0 and not all 0."));
    var isSpot = light.Kind == EnThmLightKind.Spot;
    if ((isSpot || hasProfile) && (light.Direction is not { } direction || !IsFinite(direction) || direction == Vector3.Zero))
      checks.Error(EnIssueCode.CatalogLightInvalid, path, isSpot ? "the spot light needs a direction." : "the light's profile needs a direction.");
    if (!isSpot) return;
    if (light.Angle is not (> 0f and < MaxSpotAngle))
      checks.Error(EnIssueCode.CatalogLightInvalid, path, Text($"the spot light needs an angle above 0 and below {MaxSpotAngle} degrees."));
  }

  /// <summary>Smallest number of values of a light's profile: its two ends.</summary>
  private const int MinProfileValues = 2;

  /// <summary>Largest number of values of a light's profile: steps of less than 3 degrees for a point light.</summary>
  private const int MaxProfileValues = 64;

  /// <summary>Upper limit (exclusive) of a spot light's full cone angle, degrees.</summary>
  private const float MaxSpotAngle = 360f;

  /// <summary>Whether a text is a color: <c>#</c> and six hexadecimal digits.</summary>
  private static bool IsColor(string text) =>
    text.Length == 7 && text[0] == '#' && text.Skip(1).All(digit => digit is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F');

  /// <summary>Whether every component is finite.</summary>
  private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

  #endregion

  #region Boxes

  /// <summary>Check the box, and with a valid one what lies in or around it.</summary>
  private static void CheckBox(CatalogChecks checks, string path, ThmAsset asset)
  {
    if (asset.Box is not { } box) return; // kinds that require a box are reported with the other required fields
    var (min, max) = (box.Min, box.Max);
    // A feature is solid, whatever its (unused) occupancy says.
    var occupancy = asset.Kind == EnThmAssetKind.Feature ? EnOccupancy.Body : asset.Occupancy;
    if (!MapRules.IsValidEntityTypeBox(min, max, occupancy, isEntryZero: false))
    {
      checks.Error(EnIssueCode.CatalogAssetBoxInvalid, path,
        Text($"the box {min}..{max} needs finite corners within the coordinate limits, in ascending order, at most ") +
          Text($"{MapRules.MaxFootprintCells} m³, and volume when it is a body."));
      return;
    }
    if (asset.Kind != EnThmAssetKind.Entity) return;

    // Only a marker, whose box is a point, claims nothing.
    if (asset.Occupancy == EnOccupancy.None && min != max)
      checks.Error(EnIssueCode.CatalogAssetFieldMissing, path, "Occupancy is missing; only a marker, whose box is a point, claims nothing.");
    if ((asset.Occupancy & EnOccupancy.Exact) != 0)
      checks.Error(EnIssueCode.CatalogAssetFieldNotAllowed, path, "Occupancy Exact is only for reservations.");
    if (asset.InnerBox is { } inner && !MapRules.IsValidInnerBox(min, max, inner.Min, inner.Max, isEntryZero: false))
      checks.Error(EnIssueCode.CatalogAssetBoxInvalid, path, "the inner box needs finite corners in ascending order, within the box.");
    if (MapRules.MapCollisionProblem(box, asset.MapCollisions, isEntryZero: false) is { } problem)
      checks.Error(EnIssueCode.CatalogAssetBoxInvalid, path, $"the map collision boxes are invalid: {problem}.");
    CheckSurfaces(checks, path, asset, min, max);
    CheckClearances(checks, path, asset, min, max);
  }

  /// <summary>Check the surfaces for carried entities.</summary>
  private static void CheckSurfaces(CatalogChecks checks, string path, ThmAsset asset, Vector3 min, Vector3 max)
  {
    var surfaces = asset.Surfaces.Select(surface => new LilEntitySurface(surface.Min, surface.Max, surface.Face)).ToArray();
    if (StackingRules.TypeProblem(min, max, asset.Occupancy, surfaces, EnRestFaces.None, isEntryZero: false) is { } problem)
    {
      checks.Error(EnIssueCode.CatalogSurfaceInvalid, path, $"{problem}.");
      return;
    }
    var restFaces = AssetRules.RestFacesOf(asset);
    for (var index = 0; index < surfaces.Length; index++)
    {
      var face = surfaces[index].Face;
      if (face != EnRestFaces.Bottom && (restFaces & face) == 0)
        checks.Warn(EnIssueCode.CatalogSurfaceUnusable, path, Invariant($"surface {index} faces up only when the asset rests on {face}, which it never does."));
    }
  }

  /// <summary>Check the space to keep clear.</summary>
  private static void CheckClearances(CatalogChecks checks, string path, ThmAsset asset, Vector3 min, Vector3 max)
  {
    for (var index = 0; index < asset.Clearance.Count; index++)
    {
      var clearance = asset.Clearance[index];
      checks.CheckFlags(path, Invariant($"Clearance[{index}].Occupancy"), clearance.Occupancy);
      if (clearance.Occupancy == EnOccupancy.None) checks.Error(EnIssueCode.CatalogClearanceInvalid, path, Invariant($"clearance {index} claims nothing."));
      if ((clearance.Occupancy & EnOccupancy.Exact) != 0)
        checks.Error(EnIssueCode.CatalogClearanceInvalid, path, Invariant($"clearance {index} is Exact; what an item keeps clear is whole cells."));
      if (!MapRules.IsValidEntityTypeBox(clearance.Box.Min, clearance.Box.Max, clearance.Occupancy, isEntryZero: false))
        checks.Error(EnIssueCode.CatalogAssetBoxInvalid, path, Text($"the box {clearance.Box} of clearance {index} is invalid."));
      else if (FeatureFitRules.BoxesOverlap((min, max), (clearance.Box.Min, clearance.Box.Max)))
        checks.Error(EnIssueCode.CatalogClearanceInvalid, path, Invariant($"clearance {index} overlaps the asset's own box."));
    }
  }

  #endregion
}
