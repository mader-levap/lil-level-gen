using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using static LostInLimbo.LevelGen.Data.Theme.En.EnThmAssetKind;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Which fields each kind of asset uses, requires and may stretch along. A field left at its default can't be told from one
/// that isn't set, so only other values are reported.
/// </summary>
internal static class AssetFields
{
  /// <summary>A field and the kinds of asset that use it.</summary>
  /// <param name="Name">Name of the field.</param>
  /// <param name="IsSet">Whether an asset sets it.</param>
  /// <param name="Kinds">Kinds that use it.</param>
  private sealed record Field(string Name, Func<ThmAsset, bool> IsSet, params EnThmAssetKind[] Kinds);

  /// <summary>Fields that not every kind uses.</summary>
  private static readonly Field[] Fields =
  [
    new("Occupancy", asset => asset.Occupancy != EnOccupancy.None, Entity),
    new("InnerBox", asset => asset.InnerBox != null, Entity),
    new("MapCollisions", asset => asset.MapCollisions.Count > 0, Entity),
    new("Surfaces", asset => asset.Surfaces.Count > 0, Entity),
    new("Holds", asset => asset.Holds.Count > 0, Entity),
    new("RestFaces", asset => asset.RestFaces != null, Entity),
    new("Mount", asset => asset.Mount != EnThmMount.None, Entity),
    new("Clearance", asset => asset.Clearance.Count > 0, Entity),
    new("MovingParts", asset => asset.MovingParts.Count > 0, Entity),
    new("NeedsWalls", asset => asset.NeedsWalls != EnThmSides.None, Entity),
    new("VersionOf", asset => asset.VersionOf != null, Entity),
    new("Fits", asset => asset.Fits != null, Panel, HalfPanel, Opening, Feature, Dressing),
    new("Relief", asset => asset.Relief != 0f, HalfPanel),
    new("Clear", asset => asset.Clear != null, Opening),
    new("Frame", asset => asset.Frame != null, Opening),
    new("FrameProtrusion", asset => asset.FrameProtrusion != 0f, Opening),
    new("Depth", asset => asset.Depth != null, Opening, OpeningPart),
    new("Place", asset => asset.Place != EnOpeningPlace.Middle, Opening),
    new("Components", asset => asset.Components.Count > 0, Opening),
    new("Parts", asset => asset.Parts != null, Opening, Dressing),
    new("Mirror", asset => asset.Mirror != null, Opening, Dressing),
    new("Threshold", asset => asset.Threshold != null, Opening),
    new("OpeningClearance", asset => asset.OpeningClearance != null, Opening),
    new("Anchor", asset => asset.Anchor != null, Dressing),
  ];

  /// <summary>Fields of <see cref="ThmFits"/>, checked only on kinds that use <see cref="ThmAsset.Fits"/>.</summary>
  private static readonly Field[] FitsFields =
  [
    new("Fits.BoundaryTypes", asset => asset.Fits is { BoundaryTypes.Count: > 0 }, Panel, HalfPanel),
    new("Fits.BoundaryKinds", asset => asset.Fits is { BoundaryKinds.Count: > 0 }, Panel, HalfPanel),
    new("Fits.Openings", asset => asset.Fits is { Openings.Count: > 0 }, Opening),
    new("Fits.FeatureKinds", asset => asset.Fits is { FeatureKinds.Count: > 0 }, Feature),
    new("Fits.Shapes", asset => asset.Fits is { Shapes.Count: > 0 }, Feature),
    new("Fits.Dresses", asset => asset.Fits is { Dresses.Count: > 0 }, Dressing),
  ];

  /// <summary>
  /// Fields each kind requires. A half panel may lack <see cref="ThmAsset.Fits"/> (it then covers no boundary, only solid
  /// cells), and so may a feature (it then fits any).
  /// </summary>
  private static readonly Field[] RequiredFields =
  [
    new("Box", asset => asset.Box != null, Entity, EntityPart, Feature),
    new("Fits", asset => asset.Fits != null, Panel, Opening, Dressing),
    new("Clear", asset => asset.Clear != null, Opening),
    new("Frame", asset => asset.Frame != null, Opening),
    new("Depth", asset => asset.Depth != null, Opening),
  ];

  /// <summary>Report fields the asset's kind doesn't use, fields it lacks, and axes it can't stretch along.</summary>
  /// <param name="checks">Where issues go.</param>
  /// <param name="path">Path of the asset.</param>
  /// <param name="asset">The asset; its kind is defined and not <see cref="None"/>.</param>
  public static void Check(CatalogChecks checks, string path, ThmAsset asset)
  {
    foreach (var field in Fields.Concat(asset.Fits != null && Uses(asset.Kind, "Fits") ? FitsFields : []))
    {
      if (field.IsSet(asset) && !field.Kinds.Contains(asset.Kind))
        checks.Error(EnIssueCode.CatalogAssetFieldNotAllowed, path, $"{field.Name} is set, but the kind {asset.Kind} doesn't use it.");
    }
    foreach (var field in RequiredFields)
    {
      if (field.Kinds.Contains(asset.Kind) && !field.IsSet(asset))
        checks.Error(EnIssueCode.CatalogAssetFieldMissing, path, $"{field.Name} is missing; the kind {asset.Kind} requires it.");
    }
    if (StretchProblem(asset.Kind, asset.Stretch) is { } problem)
      checks.Error(EnIssueCode.CatalogAssetStretchInvalid, path, $"Stretch is {asset.Stretch}, but {problem}.");
  }

  /// <summary>Whether a kind uses a field.</summary>
  private static bool Uses(EnThmAssetKind kind, string name) => Fields.First(field => field.Name == name).Kinds.Contains(kind);

  /// <summary>What is wrong with the axes a kind stretches along; null when they are fine.</summary>
  private static string? StretchProblem(EnThmAssetKind kind, EnThmAxes stretch)
  {
    const EnThmAxes flat = EnThmAxes.X | EnThmAxes.Z;
    return kind switch
    {
      Entity or EntityPart or Opening when stretch != EnThmAxes.None => $"the kind {kind} has a fixed size",
      Panel when stretch != EnThmAxes.Y => "a two-sided panel stretches along Y, to the thickness of its wall",
      HalfPanel when stretch is not (EnThmAxes.None or flat) => "a half panel stretches along X and Z or not at all",
      OpeningPart when (stretch & flat) != 0 => "a component stretches along Y at most",
      Filler when stretch != (flat | EnThmAxes.Y) => "a filler stretches along all axes",
      Dressing when (stretch & EnThmAxes.Y) != 0 => "a dressing stretches along X and Z at most",
      _ => null,
    };
  }
}
