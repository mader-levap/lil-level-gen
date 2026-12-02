using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Shared helpers of the map validator tests: validation with default options and bounds rebuilding.
/// The maps they start from are in <see cref="Helpers.TestMaps"/>; issue assertions are in <see cref="Helpers.IssueAssert"/>.
/// </summary>
internal static class MapValidatorFixtures
{
  /// <summary>Validates with the default options (cap 20); a null map is allowed and reported.</summary>
  internal static LilResult Validate(LilMap? map) => new MapValidator(map, CnfValidMapOpt.Default).Validate();

  /// <summary>Rebuilds the stored bounds after raw writes (editor construction rewrites them).</summary>
  internal static LilMap Rebound(LilMap map) => new LevelMapEditor(map, 1).Map;
}
