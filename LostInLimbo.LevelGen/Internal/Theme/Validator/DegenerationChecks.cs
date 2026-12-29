using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>Checks the degeneration data.</summary>
internal static class DegenerationChecks
{
  /// <summary>Check the curves, the preferences and the includes.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var data = checks.Degeneration;
    checks.CheckVersion(DegenerationPath, data.CatalogVersion);
    if (!IsNotNegative(data.StartDegeneration) || !IsPositive(data.FullDegeneration) || data.StartDegeneration >= data.FullDegeneration)
      checks.Error(EnIssueCode.CatalogDegenerationCurveInvalid, DegenerationPath,
        Text($"StartDegeneration {data.StartDegeneration} must be finite, at least 0 and below FullDegeneration {data.FullDegeneration}."));
    if (!IsNotNegative(data.StartCorruption) || !IsPositive(data.FullCorruption) || data.StartCorruption >= data.FullCorruption)
      checks.Error(EnIssueCode.CatalogDegenerationCurveInvalid, DegenerationPath,
        Text($"StartCorruption {data.StartCorruption} must be finite, at least 0 and below FullCorruption {data.FullCorruption}."));
    if (!IsFraction(data.ComponentMismatch))
      checks.Error(EnIssueCode.CatalogComponentMismatchInvalid, DegenerationPath, Text($"ComponentMismatch {data.ComponentMismatch} must be between 0 and 1."));
    checks.CheckContext(DegenerationPath, data.Context);
    CheckIncludes(checks, "assets", "asset", data.Assets, checks.Assets.Assets, asset => asset.Tags);
    CheckIncludes(checks, "materials", "material", data.Materials, checks.Assets.Materials, material => material.Tags);
  }

  /// <summary>Check one list of includes.</summary>
  private static void CheckIncludes<T>(CatalogChecks checks, string listName, string what, IReadOnlyList<ThmDegenerationInclude> includes,
    IReadOnlyDictionary<string, T> table, Func<T, IReadOnlyList<string>> tagsOf) where T : class
  {
    for (var index = 0; index < includes.Count; index++)
    {
      var include = includes[index];
      var path = Invariant($"{DegenerationPath}/{listName}/{index}");
      checks.CheckInclude(path, table, tagsOf, what, include.Keys, include.Tags, include.Exclude, include.Weight);
      checks.CheckDegenerationRange(path, include.MinDegeneration, include.MaxDegeneration);
      if (include.MinDegeneration == 0f)
        checks.Error(EnIssueCode.CatalogDegenerationIncludeTooLow, path, "MinDegeneration must be above 0; content for normal levels belongs in the themes.");
      foreach (var theme in include.Themes)
        if (checks.Themes.All(candidate => candidate.Key != theme))
          checks.Error(EnIssueCode.CatalogReferenceMissing, path, $"the theme \"{theme}\" doesn't exist.");
    }
  }
}
