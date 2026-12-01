using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Shared helpers of the stage 3 map validator tests: validation with default options and issue
/// assertions. The maps they start from are in <see cref="Helpers.TestMaps"/>.
/// </summary>
internal static class MapValidatorFixtures
{
  /// <summary>Validates with the default options (cap 20).</summary>
  internal static LilResult Validate(LilMap map) => new MapValidator(map, CnfValidMapOpt.Default).Validate();

  /// <summary>Asserts the result failed with exactly one issue, of the given code and subjects.</summary>
  internal static void AssertSingleIssue(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    Assert.False(result.Success);
    var issue = Assert.Single(result.Issues);
    Assert.Equal(code, issue.Code);
    Assert.Equal(subjects, issue.Subjects);
  }

  /// <summary>Asserts there are exactly <paramref name="count"/> issues, all of the given code.</summary>
  internal static void AssertOnlyCode(LilResult result, EnIssueCode code, int count)
  {
    Assert.Equal(count, result.Issues.Count);
    Assert.All(result.Issues, issue => Assert.Equal(code, issue.Code));
  }
}
