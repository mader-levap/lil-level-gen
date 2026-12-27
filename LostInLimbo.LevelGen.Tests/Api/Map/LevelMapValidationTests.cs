using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>
/// Tests <see cref="LevelMapValidation"/>: argument validation, cancellation, and that the options'
/// <c>Enabled</c> switch never turns checking off. The checks themselves are tested in <c>MapValidatorTests</c>.
/// </summary>
public sealed class LevelMapValidationTests
{
  [Fact]
  public void Validate_NullWorld_ThrowsArgumentNullException()
  {
    // Act: Try to validate a missing world.
    var act = () => LevelMapValidation.Validate(null!, CnfValidMapOpt.Default);

    // Assert: The argument is rejected up front.
    Assert.Throws<ArgumentNullException>("world", act);
  }

  [Fact]
  public void Validate_NullValidatorOpt_ThrowsArgumentNullException()
  {
    // Act: Try to validate without options.
    var act = () => LevelMapValidation.Validate(new LilWorld(), null!);

    // Assert: The argument is rejected up front.
    Assert.Throws<ArgumentNullException>("validatorOpt", act);
  }

  [Fact]
  public void Validate_InvalidValidatorOpt_ThrowsArgumentOutOfRangeException()
  {
    // Arrange: Options with a negative issue cap.
    var options = CnfValidMapOpt.Default with { MaxIssuesPerCode = -1 };

    // Act/Assert: The options are validated before use.
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapValidation.Validate(new LilWorld(), options));
  }

  [Fact]
  public void Validate_WhenCanceled_ThrowsOperationCanceledException()
  {
    // Arrange: An already canceled token.
    using var source = new CancellationTokenSource();
    source.Cancel();

    // Act/Assert: Cancellation is respected.
    Assert.ThrowsAny<OperationCanceledException>(() => LevelMapValidation.Validate(new LilWorld(), CnfValidMapOpt.Default, source.Token));
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Validate_ComparesTheMapWithTheWorldsCatalog(bool hasCatalog)
  {
    // Arrange: A map with a finish no catalog has.
    var world = new LilWorld { Meta = new LilWorldMeta { Catalog = hasCatalog ? DebugThemeCatalog.Shared : null } };
    world.Map.Strings.Add("gone.paint");
    world.Map.Finishes.Add(new LilFinish { Id = 1, Key = world.Map.Strings.Count - 1 });

    // Act: Validate it.
    var result = LevelMapValidation.Validate(world, CnfValidMapOpt.Default);

    // Assert: Known only with a catalog.
    if (hasCatalog) IssueAssert.SingleIssue(result, EnIssueCode.MapFinishUnknown, LilIssueSubject.Finish(1));
    else IssueAssert.Clean(result);
  }

  [Fact]
  public void Validate_EmptyMapWithValidationDisabled_StillValidatesAndSucceeds()
  {
    // Arrange: A fresh world; Enabled is false in the default options.
    var world = new LilWorld();
    Assert.False(CnfValidMapOpt.Default.Enabled, "Map validation should be disabled by default.");

    // Act: Validate it.
    var result = LevelMapValidation.Validate(world, CnfValidMapOpt.Default);

    // Assert: Enabled only gates the generator's run; an empty map has no issues.
    IssueAssert.Success(result);
    IssueAssert.Clean(result);
  }

  [Fact]
  public void Validate_BrokenMapWithValidationDisabled_StillReportsErrors()
  {
    // Arrange: A world whose map has an area in a missing space; Enabled is false in the default options.
    var world = new LilWorld();
    world.Map.Areas.Add(new LilMapArea { Id = 1, SpaceId = 3 });

    // Act: Validate it.
    var result = LevelMapValidation.Validate(world, CnfValidMapOpt.Default);

    // Assert: The error is reported and fails the result.
    IssueAssert.Failure(result);
    Assert.Equal(EnIssueCode.MapReferenceMissing, Assert.Single(result.Issues).Code);
  }

  [Theory]
  [InlineData(EnPhase.Map, false)]
  [InlineData(EnPhase.Finalization, true)]
  [InlineData(EnPhase.Completed, true)]
  public void Validate_RequiredPassageNeverBuilt_IsReportedOnceTheMapPhaseIsOver(EnPhase phase, bool reported)
  {
    // Arrange: A world in a phase, whose map still waits for a required passage.
    var world = new LilWorld { Phase = phase, Map = TestMaps.Passages.Create() };
    (world.Map.Passages[0].Required, world.Map.Passages[0].State) = (true, EnPassageState.Planned);

    // Act: Validate it.
    var result = LevelMapValidation.Validate(world, CnfValidMapOpt.Default);

    // Assert: While the map is built, the passage may still come.
    if (reported)
      IssueAssert.SingleIssue(result, EnIssueCode.MapPassageRequiredNotRealized, LilIssueSubject.Passage(1), LilIssueSubject.Area(1), LilIssueSubject.Area(2));
    else IssueAssert.Clean(result);
  }

  [Fact]
  public void Validate_RepeatedCalls_GiveIdenticalResults()
  {
    // Arrange: One world and a live (never canceled) token.
    var world = new LilWorld();
    using var source = new CancellationTokenSource();

    // Act: Validate it twice, without and with the token.
    var first = LevelMapValidation.Validate(world, CnfValidMapOpt.Default);
    var second = LevelMapValidation.Validate(world, CnfValidMapOpt.Default, source.Token);

    // Assert: Deterministic, and a live token does not change the result.
    Assert.Equal(first, second);
  }
}
