using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests the map generator's step loop: the test builder, root building, area expansion, multi-step areas, revisions,
/// realization, completion and progress.
/// </summary>
public sealed class MapGeneratorTests
{
  /// <summary>Name of the probe builder used by the framework tests.</summary>
  private const string ProbeName = "probe";

  /// <summary>World seed of the framework tests.</summary>
  private const long WorldSeed = 77;

  /// <summary>
  /// Test-only builder: records each expansion, advances the area until it has finished <paramref name="stages"/>
  /// stages, then finalizes it (or, without <paramref name="finalize"/>, touches nothing); keeps the default
  /// completion and progress. Expects <paramref name="areaSteps"/> steps per area (default: <paramref name="stages"/>
  /// + 1, what it really takes). With <paramref name="failure"/> it does all that, but gives up in every step. With
  /// <paramref name="recordEditors"/> it records the context's editor at each expansion and completion query.
  /// </summary>
  private sealed class ProbeBuilder(bool finalize = true, int stages = 0, int? areaSteps = null, bool recordEditors = false,
    float? progress = null, string? failure = null) : AMapBuilder
  {
    /// <summary>The context's editor at each expansion and completion query, in call order (with recordEditors).</summary>
    public List<LevelMapEditor> Editors { get; } = [];

    /// <inheritdoc/>
    public override bool IsComplete(MapBuildContext context)
    {
      if (recordEditors) Editors.Add(context.Editor);
      return base.IsComplete(context);
    }

    /// <inheritdoc/>
    public override float EstimateProgress(MapBuildContext context) => progress ?? base.EstimateProgress(context);

    /// <inheritdoc/>
    public override int AreaSteps(MapBuildContext context, LilMapArea area) => areaSteps ?? stages + 1;

    /// <summary>Expanded area ids with the first random value of their context, in call order.</summary>
    public List<(int AreaId, ulong FirstRandom)> Expanded { get; } = [];

    /// <summary>Area id and stage at each call, in call order.</summary>
    public List<(int AreaId, int Stage)> Calls { get; } = [];

    /// <summary>Map revision seen by the last root build; -1 before it.</summary>
    public long RootRevision { get; private set; } = -1;

    /// <summary>Number of root builds.</summary>
    public int RootBuilds { get; private set; }

    /// <inheritdoc/>
    public override string Name => ProbeName;

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context)
    {
      RootBuilds++;
      if (failure is not null) context.Fail(failure);
      RootRevision = context.Editor.Map.Revision;
    }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area)
    {
      if (recordEditors) Editors.Add(context.Editor);
      Expanded.Add((area.Id, context.Random.NextULong()));
      Calls.Add((area.Id, area.Stage));
      if (failure is not null) context.Fail(failure);
      if (!finalize) return;
      if (area.Stage < stages) context.Editor.AdvanceArea(area.Id);
      else context.Editor.FinalizeArea(area.Id);
    }
  }

  /// <summary>A generator over <paramref name="world"/> whose only builder is <paramref name="builder"/>.</summary>
  private static MapGenerator ProbeGenerator(LilWorld world, ProbeBuilder builder) =>
    new(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = WorldSeed } }, world, builder,
      name => name == ProbeName ? builder : null);

  /// <summary>A generator using the registered test builder with the given step count.</summary>
  private static MapGenerator TestBuilderGenerator(LilWorld world, int steps)
  {
    var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSteps = steps });
    return new(config, world, MapBuilderRegistry.RootBuilder(config.Map.Start),
      name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
  }

  /// <summary>Area spec in space 1 naming <paramref name="builder"/>.</summary>
  private static LilAreaSpec Area(int parentId = 0, string? builder = ProbeName) =>
    new() { SpaceId = 1, ParentId = parentId, Builder = builder };

  #region Test builder

  /// <summary>Runs through the registered test builder, which only counts steps.</summary>
  public sealed class TestBuilderTests
  {
    [Fact]
    public void ExecuteStep_WithTestBuilder_CountsStepsAndLeavesMapEmpty()
    {
      // Arrange: Fresh world, test builder with three steps.
      var world = MapRunHelpers.NewWorld();
      var generator = TestBuilderGenerator(world, steps: 3);

      // Act: Run two steps.
      var first = generator.ExecuteStep();
      var second = generator.ExecuteStep();

      // Assert: Both succeed, both are counted, and the map is untouched except for one revision per step and the
      // realizer's entries added at the root step.
      Assert.True(first.Outcome == EnGenerationOutcome.Success && second.Outcome == EnGenerationOutcome.Success,
        $"Outcomes: {first.Outcome}, {second.Outcome}.");
      Assert.True(world.Stats.Steps == 2, $"Steps: {world.Stats.Steps}.");
      var expected = new LilMap { Revision = 2 };
      var editor = new LevelMapEditor(expected, WorldSeed);
      RealizerEntries.AddTo(editor, world.Meta.Catalog!);
      DeepAssert.Equal(expected, world.Map);
    }

    [Fact]
    public void ExecuteStep_OfRoot_CopiesDegenerationAndWearIntoTheMap_OnlyOnce()
    {
      // Arrange: A probe run with a degeneration and wear.
      var world = MapRunHelpers.NewWorld();
      var config = CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = WorldSeed, Degeneration = 25f, Wear = 0.25f } };
      var builder = new ProbeBuilder();

      // Act: The root step, then another step of a new generator with an edited config.
      new MapGenerator(config, world, builder, _ => builder).ExecuteStep();
      var afterRoot = (world.Map.Degeneration, world.Map.Wear);
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      new MapGenerator(config with { General = config.General with { Degeneration = 99f, Wear = 0.99f } }, world, builder, _ => builder).ExecuteStep();

      // Assert: The first values stay.
      Assert.Equal((25f, 0.25f), afterRoot);
      Assert.Equal((25f, 0.25f), (world.Map.Degeneration, world.Map.Wear));
    }

    [Fact]
    public void ExecuteStep_WithoutACatalog_ThrowsInvalidOperationException()
    {
      // Arrange: A world without a catalog.
      var generator = TestBuilderGenerator(new LilWorld(), steps: 3);

      // Act/Assert: Builders can't do without one.
      Assert.Throws<InvalidOperationException>(() => generator.ExecuteStep());
    }

    [Fact]
    public void IsComplete_WithTestBuilder_TurnsTrueExactlyAtConfiguredSteps()
    {
      // Arrange: Fresh world, test builder with three steps.
      var world = MapRunHelpers.NewWorld();
      var generator = TestBuilderGenerator(world, steps: 3);
      var completeAfter = new List<bool> { generator.IsComplete() };

      // Act: Run three steps, noting completion after each.
      for (var step = 0; step < 3; step++)
      {
        generator.ExecuteStep();
        completeAfter.Add(generator.IsComplete());
      }

      // Assert: Complete only after the third step.
      Assert.True(completeAfter.SequenceEqual([false, false, false, true]), $"Completion: {string.Join(", ", completeAfter)}.");
    }

    [Fact]
    public void EstimateProgress_WithTestBuilder_RisesFromZeroToOne()
    {
      // Arrange: Fresh world, test builder with four steps.
      var world = MapRunHelpers.NewWorld();
      var generator = TestBuilderGenerator(world, steps: 4);
      var progress = new List<float> { generator.EstimateProgress() };

      // Act: Run four steps, noting progress after each.
      for (var step = 0; step < 4; step++)
      {
        generator.ExecuteStep();
        progress.Add(generator.EstimateProgress());
      }

      // Assert: Steps divided by the step count.
      Assert.True(progress.SequenceEqual([0f, 0.25f, 0.5f, 0.75f, 1f]), $"Progress: {string.Join(", ", progress)}.");
    }
  }

  #endregion

  #region Framework

  /// <summary>The step loop with the probe builder: root, expansion order, editors, failures, completion and realization.</summary>
  public sealed class FrameworkTests
  {
    [Fact]
    public void ExecuteStep_OnEmptyMap_BuildsRoot()
    {
      // Arrange: Fresh world and a probe root builder.
      var world = MapRunHelpers.NewWorld();
      var builder = new ProbeBuilder();

      // Act: Run one step.
      var result = ProbeGenerator(world, builder).ExecuteStep();

      // Assert: The root builder ran once, nothing was expanded, the step was counted.
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Outcome: {result.Outcome}.");
      Assert.True(builder.RootBuilds == 1, $"Root builds: {builder.RootBuilds}.");
      Assert.True(builder.Expanded.Count == 0, "An area was expanded.");
      Assert.True(world.Stats.Steps == 1, $"Steps: {world.Stats.Steps}.");
    }

    [Fact]
    public void ExecuteStep_WithPlannedAreas_ExpandsShallowestFirstSeededByArea()
    {
      // Arrange: Root 1 expanded into planned child 2 (depth 1), and planned root 3 (depth 0).
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AddArea(Area(parentId: 1));
      editor.AddArea(Area());
      var builder = new ProbeBuilder();
      var generator = ProbeGenerator(world, builder);

      // Act: Run two steps.
      generator.ExecuteStep();
      generator.ExecuteStep();

      // Assert: Root 3 (shallower) before child 2 (lower id), each context seeded with its area's seed.
      var expected = new[] { 3, 2 }.Select(id => (id, new SeededRandom(world.Map.Areas[id - 1].Seed).NextULong()));
      Assert.True(builder.Expanded.SequenceEqual(expected),
        $"Expanded: {string.Join(", ", builder.Expanded.Select(entry => entry.AreaId))}.");
      Assert.True(builder.RootBuilds == 0, "The root was built again although a space exists.");
    }

    [Fact]
    public void ExecuteStep_AcrossSteps_ReusesOneEditor()
    {
      // Arrange: Two planned roots and a probe that records the editor of every context.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AddArea(Area());
      var builder = new ProbeBuilder(recordEditors: true);
      var generator = ProbeGenerator(world, builder);

      // Act: Two steps, then a completion query.
      generator.ExecuteStep();
      generator.ExecuteStep();
      var complete = generator.IsComplete();

      // Assert: Both steps and the query saw the same editor, which kept the work of both steps.
      Assert.True(builder.Editors.Count == 3, $"Recorded editors: {builder.Editors.Count}.");
      Assert.True(builder.Editors.All(seen => ReferenceEquals(seen, builder.Editors[0])), "A context got a different editor.");
      Assert.True(complete, "Both roots were finalized, so the map should be complete.");
    }

    [Fact]
    public void MapBuildContext_WithoutEditorSource_CreatesOwnEditor()
    {
      // Arrange: Two contexts over one map, neither given an editor source.
      var map = new LilMap();
      var config = CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = WorldSeed } };
      var first = new MapBuildContext(map, config, new LilWorld().Stats, seed: 1, DebugThemeCatalog.Shared);
      var second = new MapBuildContext(map, config, new LilWorld().Stats, seed: 1, DebugThemeCatalog.Shared);

      // Act: Ask the first context for its editor (again below), and the second once.
      var firstEditor = first.Editor;
      var secondEditor = second.Editor;

      // Assert: Each context creates and keeps its own editor over the map.
      Assert.True(ReferenceEquals(firstEditor, first.Editor), "A context replaced its editor.");
      Assert.False(ReferenceEquals(firstEditor, secondEditor), "Two contexts without a source shared an editor.");
      Assert.True(ReferenceEquals(map, firstEditor.Map), "The editor is over another map.");
    }

    [Fact]
    public void ExecuteStep_WithAreaNamingUnknownBuilder_FailsBuild()
    {
      // Arrange: A planned area naming a builder that is not registered.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area(builder: "nope"));

      // Act: Run one step.
      var result = ProbeGenerator(world, new ProbeBuilder()).ExecuteStep();

      // Assert: Build failure naming the area; the step is not counted.
      Assert.True(result.Outcome == EnGenerationOutcome.BuildFailed, $"Outcome: {result.Outcome}.");
      Assert.Contains(result.Result.Issues, issue => issue.Code == EnIssueCode.BuildFailure
        && issue.Subjects.Contains(LilIssueSubject.Area(1)));
      Assert.True(world.Stats.Steps == 0, $"Steps: {world.Stats.Steps}.");
    }

    [Fact]
    public void ExecuteStep_WhenBuilderLeavesAreaPlanned_FailsBuild()
    {
      // Arrange: A planned area whose builder does nothing to it.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());

      // Act: Run one step.
      var result = ProbeGenerator(world, new ProbeBuilder(finalize: false)).ExecuteStep();

      // Assert: Build failure naming the area.
      Assert.True(result.Outcome == EnGenerationOutcome.BuildFailed, $"Outcome: {result.Outcome}.");
      Assert.Contains(result.Result.Issues, issue => issue.Code == EnIssueCode.BuildFailure
        && issue.Subjects.Contains(LilIssueSubject.Area(1)));
    }

    [Fact]
    public void ExecuteStep_WhenBuilderGivesUp_FailsBuildWithItsReason()
    {
      // Arrange: A root builder that gives up, and one that does so for an area it finishes all the same.
      var (rootWorld, areaWorld) = (MapRunHelpers.NewWorld(), MapRunHelpers.NewWorld());
      var editor = new LevelMapEditor(areaWorld.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());

      // Act: Run one step of each.
      var ofRoot = ProbeGenerator(rootWorld, new ProbeBuilder(failure: "No room.")).ExecuteStep();
      var ofArea = ProbeGenerator(areaWorld, new ProbeBuilder(failure: "No door.")).ExecuteStep();

      // Assert: Both failed with one issue that says why; only the second has an area to name. Neither step counts.
      foreach (var (result, world, message, subjects) in new[]
      {
        (ofRoot, rootWorld, "No room.", Array.Empty<LilIssueSubject>()), (ofArea, areaWorld, "No door.", [LilIssueSubject.Area(1)]),
      })
      {
        Assert.Equal(EnGenerationOutcome.BuildFailed, result.Outcome);
        var issue = Assert.Single(result.Result.Issues);
        Assert.Equal((EnIssueCode.BuildFailure, message), (issue.Code, issue.Message));
        Assert.Equal(subjects, issue.Subjects);
        Assert.Equal(0, world.Stats.Steps);
      }
    }

    [Fact]
    public void MapBuildContext_Fail_KeepsTheFirstReason()
    {
      // Arrange: A context.
      var world = MapRunHelpers.NewWorld();
      var context = new MapBuildContext(world.Map, CnfLevelGeneration.Default, world.Stats, WorldSeed, world.Meta.Catalog!);
      Assert.Null(context.Failure);

      // Act: Give up twice.
      context.Fail("first");
      context.Fail("second");

      // Assert: What happened first is what matters; a reason is needed.
      Assert.Equal("first", context.Failure);
      Assert.Throws<ArgumentNullException>("message", () => context.Fail(null!));
    }

    [Fact]
    public void DefaultCompletionAndProgress_FollowAreaStates()
    {
      // Arrange: Fresh world with a probe root builder (default completion and progress).
      var world = MapRunHelpers.NewWorld();
      var generator = ProbeGenerator(world, new ProbeBuilder());
      var editor = new LevelMapEditor(world.Map, WorldSeed);

      // Act/Assert: Empty map: not complete, no progress.
      Assert.False(generator.IsComplete(), "Empty map reported complete.");
      Assert.True(generator.EstimateProgress() == 0f, $"Empty map progress: {generator.EstimateProgress()}.");

      // Act/Assert: Space without areas: still not complete.
      editor.AddSpace();
      Assert.False(generator.IsComplete(), "Map without a root area reported complete.");

      // Act/Assert: Root expanded into one planned child, after one step: 1 / (1 + 1).
      world.Stats.Steps = 1;
      editor.AddArea(Area());
      editor.AddArea(Area(parentId: 1));
      Assert.False(generator.IsComplete(), "Map with a planned area reported complete.");
      Assert.True(Math.Abs(generator.EstimateProgress() - 1f / 2f) < 1e-6f, $"Progress: {generator.EstimateProgress()}.");

      // Act/Assert: Child finalized: complete without realization (it is not a step), full progress.
      editor.FinalizeArea(2);
      Assert.True(generator.IsComplete(), "Map without pending areas reported incomplete.");
      Assert.True(generator.EstimateProgress() == 1f, $"Complete map progress: {generator.EstimateProgress()}.");
    }

    [Fact]
    public void ExecuteStep_WithSameInputs_ProducesIdenticalMaps()
    {
      // Arrange: Two identical worlds with two planned roots.
      LilWorld NewWorld()
      {
        var world = MapRunHelpers.NewWorld();
        var editor = new LevelMapEditor(world.Map, WorldSeed);
        editor.AddSpace();
        editor.AddArea(Area());
        editor.AddArea(Area());
        return world;
      }
      var first = NewWorld();
      var second = NewWorld();

      // Act: Run both to completion.
      foreach (var world in new[] { first, second })
      {
        var generator = ProbeGenerator(world, new ProbeBuilder());
        MapRunHelpers.RunToCompletion(generator);
      }

      // Assert: Identical maps and step counts (two expansions).
      DeepAssert.Equal(first.Map, second.Map);
      Assert.True(first.Stats.Steps == 2 && second.Stats.Steps == 2, $"Steps: {first.Stats.Steps}, {second.Stats.Steps}.");
    }

    [Fact]
    public void ExecuteStep_AfterLastExpansion_IsIdleAndRealizesNothing()
    {
      // Arrange: A world with one planned root and a wall, the root finalized by the first step (now complete).
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = 0.1f });
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1), new LilFace(wall, 0, 0, 0));
      editor.AddArea(Area());
      var generator = ProbeGenerator(world, new ProbeBuilder());
      generator.ExecuteStep();
      Assert.True(generator.IsComplete(), "Not complete after the last expansion.");
      var before = WorldCopy.Copy(world)!;

      // Act: Another step.
      var result = generator.ExecuteStep();

      // Assert: Success, and the map is unchanged (no pieces: realization is the caller's job).
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Outcome: {result.Outcome}.");
      DeepAssert.Equal(before.Map, world.Map);
      Assert.True(world.Map.Pieces.Count == 0, $"{world.Map.Pieces.Count} pieces.");
    }

    [Fact]
    public void Realize_MakesPiecesOfStaleChunks_ThenNothingIsStale()
    {
      // Arrange: A wall written at revision 0, never realized.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = 0.1f });
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1), new LilFace(wall, 0, 0, 0));
      var generator = ProbeGenerator(world, new ProbeBuilder());

      // Act: Realize twice.
      var first = generator.Realize();
      var second = generator.Realize();

      // Assert: The first made the wall's piece and realized revision 0; the second found nothing to do.
      Assert.True(first && !second, $"Realize returned {first}, then {second}.");
      Assert.True(world.Map.Pieces.Count == 1 && world.Map.RealizedRevision == 0 && world.Map.Revision == 1,
        $"{world.Map.Pieces.Count} pieces, realized {world.Map.RealizedRevision}, revision {world.Map.Revision}.");
    }
  }

  #endregion

  #region Revisions

  /// <summary>When a step raises the map revision.</summary>
  public sealed class RevisionTests
  {
    [Fact]
    public void ExecuteStep_EveryWorkingStepRaisesRevision_IdleStepDoesNot()
    {
      // Arrange: Space 1 with one planned root; the probe finalizes it.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      var generator = ProbeGenerator(world, new ProbeBuilder());
      var revisions = new List<long>();

      // Act: Expansion, then an idle step.
      for (var step = 0; step < 2; step++)
      {
        generator.ExecuteStep();
        revisions.Add(world.Map.Revision);
      }

      // Assert: 1 after the expansion, still 1 after the idle step.
      Assert.True(revisions.SequenceEqual([1L, 1L]), $"Revisions: {string.Join(", ", revisions)}.");
    }

    [Fact]
    public void ExecuteStep_OnEmptyMap_RaisesRevisionBeforeRootBuild()
    {
      // Arrange: Fresh world and a probe root builder that notes the revision it sees.
      var world = MapRunHelpers.NewWorld();
      var builder = new ProbeBuilder();

      // Act: The root step.
      ProbeGenerator(world, builder).ExecuteStep();

      // Assert: Revision 1, already while the root was built.
      Assert.True(world.Map.Revision == 1, $"Revision {world.Map.Revision}.");
      Assert.True(builder.RootRevision == 1, $"Revision at the root build: {builder.RootRevision}.");
    }
  }

  #endregion

  #region Multi-step areas

  /// <summary>Areas built over several steps: turn order, stage seeds, the step cap and progress.</summary>
  public sealed class MultiStepTests
  {
    /// <summary>A world with space 1 and two planned roots naming the probe.</summary>
    private static LilWorld TwoRoots()
    {
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AddArea(Area());
      return world;
    }

    [Fact]
    public void ExecuteStep_BuildingArea_KeepsItsTurnUntilFinished()
    {
      // Arrange: Two roots and a probe that takes three steps per area (two stages, then finalization).
      var world = TwoRoots();
      var builder = new ProbeBuilder(stages: 2);
      var generator = ProbeGenerator(world, builder);

      // Act: Six steps.
      for (var step = 0; step < 6; step++)
        Assert.True(generator.ExecuteStep().Outcome == EnGenerationOutcome.Success, $"Step {step + 1} failed.");

      // Assert: Area 1 at stages 0, 1, 2, then area 2 likewise; both finalized at stage 0.
      Assert.True(builder.Calls.SequenceEqual([(1, 0), (1, 1), (1, 2), (2, 0), (2, 1), (2, 2)]),
        $"Calls: {string.Join(", ", builder.Calls)}.");
      Assert.True(world.Map.Areas.All(area => area.State == EnAreaState.Finalized && area.Stage == 0), "Both areas should be finalized at stage 0.");
    }

    [Fact]
    public void ExecuteStep_LaterStage_IsSeededFromAreaSeedAndStage()
    {
      // Arrange: Two roots and a two-stage probe.
      var world = TwoRoots();
      var builder = new ProbeBuilder(stages: 2);
      var generator = ProbeGenerator(world, builder);

      // Act: The three steps of area 1.
      for (var step = 0; step < 3; step++) generator.ExecuteStep();

      // Assert: Stage 0 uses the area's seed; stages 1 and 2 use seeds derived from it and the stage, all different.
      var seed = world.Map.Areas[0].Seed;
      var expected = new[]
      {
        new SeededRandom(seed).NextULong(),
        new SeededRandom(SeedDerivation.Derive(seed, SeedChannels.AreaStage, 1)).NextULong(),
        new SeededRandom(SeedDerivation.Derive(seed, SeedChannels.AreaStage, 2)).NextULong(),
      };
      var actual = builder.Expanded.Select(entry => entry.FirstRandom).ToArray();
      Assert.True(actual.SequenceEqual(expected), $"First random values: {string.Join(", ", actual)}.");
      Assert.True(actual.Distinct().Count() == 3, "Every stage should get its own random sequence.");
    }

    [Fact]
    public void ExecuteStep_WhenBuilderLeavesBuildingAreaAtSameStage_FailsBuild()
    {
      // Arrange: A root building at stage 1 whose builder does nothing to it.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AdvanceArea(1);

      // Act: Run one step.
      var result = ProbeGenerator(world, new ProbeBuilder(finalize: false)).ExecuteStep();

      // Assert: Build failure naming the area; the step is not counted.
      Assert.True(result.Outcome == EnGenerationOutcome.BuildFailed, $"Outcome: {result.Outcome}.");
      Assert.Contains(result.Result.Issues, issue => issue.Code == EnIssueCode.BuildFailure
        && issue.Subjects.Contains(LilIssueSubject.Area(1)) && issue.Message.Contains("no progress"));
      Assert.True(world.Stats.Steps == 0, $"Steps: {world.Stats.Steps}.");
    }

    [Fact]
    public void ExecuteStep_AreaReachingMaxAreaSteps_FailsBuild()
    {
      // Arrange: A root building one stage below the cap, and a probe that never finishes it.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AdvanceArea(1);
      world.Map.Areas[0].Stage = AMapBuilder.MaxAreaSteps - 1;

      // Act: One more step reaches the cap.
      var result = ProbeGenerator(world, new ProbeBuilder(stages: int.MaxValue)).ExecuteStep();

      // Assert: Build failure naming the area.
      Assert.True(result.Outcome == EnGenerationOutcome.BuildFailed, $"Outcome: {result.Outcome}.");
      Assert.Contains(result.Result.Issues, issue => issue.Code == EnIssueCode.BuildFailure
        && issue.Subjects.Contains(LilIssueSubject.Area(1)) && issue.Message.Contains($"{AMapBuilder.MaxAreaSteps} steps"));
    }

    [Fact]
    public void ExecuteStep_AreaFinishedOnLastAllowedStep_Succeeds()
    {
      // Arrange: A root building one stage below the cap, and a probe that finishes it at that stage.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AdvanceArea(1);
      world.Map.Areas[0].Stage = AMapBuilder.MaxAreaSteps - 1;

      // Act: The area's last allowed step finalizes it.
      var result = ProbeGenerator(world, new ProbeBuilder(stages: AMapBuilder.MaxAreaSteps - 1)).ExecuteStep();

      // Assert: Success; the area is finalized.
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Outcome: {result.Outcome}.");
      Assert.True(world.Map.Areas[0].State == EnAreaState.Finalized, $"State: {world.Map.Areas[0].State}.");
    }

    /// <summary>
    /// Progress of a map whose root is expanded into one child, built through <paramref name="builder"/> (named by the
    /// child when <paramref name="childBuilder"/> is <see cref="ProbeName"/>) and advanced <paramref name="advances"/>
    /// times, after three steps; also whether the map is complete.
    /// </summary>
    private static (float Progress, bool Complete) ProgressWithBuildingChild(ProbeBuilder builder, int advances, string? childBuilder = ProbeName)
    {
      var world = MapRunHelpers.NewWorld();
      var generator = ProbeGenerator(world, builder);
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(Area());
      editor.AddArea(Area(parentId: 1, builder: childBuilder));
      for (var advance = 0; advance < advances; advance++) editor.AdvanceArea(2);
      world.Stats.Steps = 3;
      return (generator.EstimateProgress(), generator.IsComplete());
    }

    [Theory]
    [InlineData(-0.5f, 0f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(1.5f, 1f)]
    public void EstimateProgress_OfABuilderPastTheRange_IsClamped(float estimated, float expected)
    {
      // Act: Ask a generator whose builder estimates freely.
      var progress = ProbeGenerator(MapRunHelpers.NewWorld(), new ProbeBuilder(progress: estimated)).EstimateProgress();

      // Assert: Always a fraction.
      Assert.True(progress == expected, $"Estimated {estimated}: {progress}, expected {expected}.");
    }

    [Fact]
    public void DefaultProgress_ExpectsWhatIsLeftOfABuildingArea()
    {
      // Act: The child of a 4-step builder at stage 1.
      var (progress, complete) = ProgressWithBuildingChild(new ProbeBuilder(stages: 3), advances: 1);

      // Assert: Not complete; three steps done and three left.
      Assert.False(complete, "A map with a building area reported complete.");
      Assert.True(Math.Abs(progress - 1f / 2f) < 1e-6f, $"Progress: {progress}.");
    }

    [Fact]
    public void DefaultProgress_UnknownBuilder_ExpectsOneStep()
    {
      // Act: The child names no registered builder and is at stage 1.
      var (progress, _) = ProgressWithBuildingChild(new ProbeBuilder(), advances: 1, childBuilder: "unknown");

      // Assert: Three steps done and one left.
      Assert.True(Math.Abs(progress - 3f / 4f) < 1e-6f, $"Progress: {progress}.");
    }

    [Fact]
    public void DefaultProgress_BuilderUnderestimatingSteps_StaysBelowOne()
    {
      // Act: A builder expecting 1 step, with its child already at stage 2.
      var (progress, complete) = ProgressWithBuildingChild(new ProbeBuilder(areaSteps: 1), advances: 2);

      // Assert: Not complete: one step is still left.
      Assert.False(complete, "A map with a building area reported complete.");
      Assert.True(Math.Abs(progress - 3f / 4f) < 1e-6f, $"Progress: {progress}.");
    }
  }

  #endregion
}
