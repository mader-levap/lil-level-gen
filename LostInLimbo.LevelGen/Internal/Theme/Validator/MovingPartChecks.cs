using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>Checks the parts of entities that move.</summary>
internal static class MovingPartChecks
{
  /// <summary>Largest angle a part opens to, degrees either way.</summary>
  private const float HalfTurn = 180f;

  /// <summary>Check the moving parts of every entity.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    foreach (var (key, asset) in checks.Assets.Assets)
    {
      if (asset.Kind != EnThmAssetKind.Entity) continue; // on other kinds the field is refused
      for (var index = 0; index < asset.MovingParts.Count; index++) CheckPart(checks, $"{AssetsPath}/{key}", asset, index);
    }
  }

  /// <summary>Check one part: its asset, how it moves, and that it lies within the entity while closed.</summary>
  private static void CheckPart(CatalogChecks checks, string path, ThmAsset asset, int index)
  {
    var part = asset.MovingParts[index];
    var name = Invariant($"moving part {index}");
    checks.CheckDefined(path, Invariant($"MovingParts[{index}].Axis"), part.Axis);
    if (!IsFinite(part.Position)) Report(Invariant($"whose Position {part.Position} isn't finite"));
    if (!IsFinite(part.Slide)) Report(Invariant($"whose Slide {part.Slide} isn't finite"));
    if (!(MathF.Abs(part.OpenAngle) <= HalfTurn)) Report(Invariant($"whose OpenAngle {part.OpenAngle} must be from -{HalfTurn} to {HalfTurn} degrees"));
    if (part.Slide == Vector3.Zero && part.OpenAngle == 0f) Report("which neither slides nor turns");

    if (checks.FindAsset(path, part.Asset, EnThmAssetKind.EntityPart, name) is not { } moved) return;
    OpeningChecks.CheckVariantCount(checks, path, asset, part.Asset, moved);
    // Everything that counts with the box of the entity, such as collisions, has to hold for its parts, too.
    if (asset.Box is { } box && moved.Box is { } own && IsFinite(part.Position) && !Contains(box, own, part.Position))
      Report($"\"{part.Asset}\", which sticks out of the asset's box while it is closed");

    void Report(string problem) => checks.Error(EnIssueCode.CatalogMovingPartInvalid, path, Invariant($"it has the {name}, {problem}."));
  }

  /// <summary>Whether a box moved by an offset lies within another one.</summary>
  private static bool Contains(LilLocalBox outer, LilLocalBox inner, Vector3 offset)
  {
    var slack = new Vector3(MapTolerances.PositionEpsilon);
    Vector3 below = inner.Min + offset - outer.Min + slack, above = outer.Max - (inner.Max + offset) + slack;
    return below is { X: >= 0f, Y: >= 0f, Z: >= 0f } && above is { X: >= 0f, Y: >= 0f, Z: >= 0f };
  }

  /// <summary>Whether every component is finite.</summary>
  private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
