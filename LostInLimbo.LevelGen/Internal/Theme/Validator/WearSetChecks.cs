using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the wear sets (<see cref="ThmAssets.WearSets"/>) and the materials that name them. Only the consumer knows the images, so whether they have
/// the size that the set says is for the consumer to check.
/// </summary>
internal static class WearSetChecks
{
  /// <summary>Check all sets and the materials that name them.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var assets = checks.Assets;
    var used = new HashSet<string>(CatalogKeys.Comparer);
    foreach (var (key, material) in assets.Materials)
    {
      if (MaterialWearSets.SetOf(material) is not { } set) continue;
      used.Add(set);
      checks.Find($"{MaterialsPath}/{key}", assets.WearSets, set, "wear set");
    }

    foreach (var (key, set) in assets.WearSets)
    {
      var path = $"{WearSetsPath}/{key}";
      checks.CheckKey(path, key);
      CheckSet(checks, path, set);
      if (!used.Contains(key)) checks.Warn(EnIssueCode.CatalogWearSetUnused, path, "no material names the wear set.");
    }
  }

  /// <summary>Check the numbers and colors of one set.</summary>
  private static void CheckSet(CatalogChecks checks, string path, ThmWearSet set)
  {
    Require(set.TextureSize > 0, $"textureSize is {set.TextureSize}, but must be above 0.");
    Require(IsPositive(set.Repeat), $"repeat is {set.Repeat}, but must be finite and above 0.");

    if (set.Loss is not { } loss) Require(false, $"the loss is missing.");
    else
    {
      Start("loss", loss.Start);
      Fraction("loss.share", loss.Share);
      Require(float.IsFinite(loss.Depth), $"loss.depth is {loss.Depth}, but must be finite.");
      Color("loss", loss.Color);
      Fraction("loss.ownColor", loss.OwnColor);
    }

    if (set.Deposit is { } deposit)
    {
      Start("deposit", deposit.Start);
      Fraction("deposit.share", deposit.Share);
      // Consumers divide by it.
      Require(deposit.Softness is > 0f and <= 1f, $"deposit.softness is {deposit.Softness}, but must be above 0 and at most 1.");
      Fraction("deposit.opacity", deposit.Opacity);
      Color("deposit", deposit.Color);
      Fraction("deposit.roughness", deposit.Roughness);
    }

    if (set.Age is { } age)
    {
      Color("age", age.Color);
      Fraction("age.roughness", age.Roughness);
    }

    void Require(bool isRight, FormattableString problem)
    {
      if (!isRight) checks.Error(EnIssueCode.CatalogWearSetInvalid, path, Text(problem));
    }

    // Consumers divide by what is left up to 1.
    void Start(string part, float value) => Require(value is >= 0f and < 1f, $"{part}.start is {value}, but must be at least 0 and below 1.");
    void Fraction(string name, float value) => Require(IsFraction(value), $"{name} is {value}, but must be 0 to 1.");
    void Color(string part, string value) => Require(ColorSetChecks.IsColor(value), $"{part}.color is \"{value}\", but must be #rrggbb.");
  }
}
