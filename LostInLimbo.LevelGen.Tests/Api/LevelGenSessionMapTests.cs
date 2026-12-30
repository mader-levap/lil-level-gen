using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using System.Diagnostics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// End-to-end tests of map generation through the public API only (<see cref="LevelGenSession"/>,
/// <see cref="LevelGenWorldSerializer"/>, <see cref="LevelMapValidation"/>), as a consumer such as the editor app
/// uses it: the placeholder builder forced, map validation on.
/// </summary>
public sealed class LevelGenSessionMapTests
{
  #region Helpers

  /// <summary>Longest wait for one run to reach a terminal state.</summary>
  private static readonly TimeSpan TerminalTimeout = TimeSpan.FromSeconds(10);

  /// <summary>Most Step runs a stepped generation may take before the test fails.</summary>
  private const int MaxStepRuns = 20;

  /// <summary>Seeds the tests run over.</summary>
  private static readonly long[] Seeds = [0, 1, 7, 42, 1234];

  /// <summary>Default config with the given seed, the placeholder forced by name and map validation on.</summary>
  private static CnfLevelGeneration PlaceholderConfig(long seed) => CnfLevelGeneration.Default with
  {
    General = CnfLevelGeneration.Default.General with { Seed = seed },
    Map = CnfLevelGeneration.Default.Map with
    {
      Start = new CnfMapStart { Builder = "placeholder" },
      ValidatorOpts = CnfValidMapOpt.DefEnabled,
    },
  };

  /// <summary>Polls the session until no run is in flight; fails the test on timeout.</summary>
  private static GenerationStatus WaitForTerminal(LevelGenSession session)
  {
    var stopwatch = Stopwatch.StartNew();
    while (session.Status().Result is EnGenResult.Running)
    {
      if (stopwatch.Elapsed > TerminalTimeout) Assert.Fail($"Generation did not reach a terminal state within {TerminalTimeout}.");
      Thread.Sleep(1);
    }
    return session.Status();
  }

  /// <summary>Runs a whole generation at once; returns its final status and world.</summary>
  private static (GenerationStatus Status, LilWorld World) RunAll(CnfLevelGeneration config)
  {
    var session = new LevelGenSession();
    Assert.True(session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
    var status = WaitForTerminal(session);
    var world = session.World();
    Assert.True(world is not null, $"No world published ({status.Result}: {status.Error?.Message}).");
    return (status, world!);
  }

  /// <summary>Runs a generation one Step at a time until it finishes; returns the world published at every stop.</summary>
  private static List<LilWorld> RunStepped(CnfLevelGeneration config)
  {
    var session = new LevelGenSession();
    var worlds = new List<LilWorld>();
    Assert.True(session.Start(EnRunKind.Step, config, DebugThemeCatalog.Shared), "Start was refused.");
    for (var run = 0; ; run++)
    {
      var status = WaitForTerminal(session);
      Assert.True(status.Result is EnGenResult.Paused or EnGenResult.Finished, $"Run {run + 1}: {status.Result} ({status.Error?.Message}).");
      worlds.Add(session.World()!);
      if (status.Result == EnGenResult.Finished) return worlds;
      Assert.True(run < MaxStepRuns, $"Not finished after {MaxStepRuns} Step runs.");
      Assert.True(session.Resume(EnRunKind.Step), $"Resume {run + 1} was refused.");
    }
  }

  /// <summary>Serialized bytes of a world.</summary>
  private static byte[] Bytes(LilWorld world)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }

  /// <summary>Pieces of a map by source kind.</summary>
  private static int Count(LilMap map, EnPieceSource kind) => map.Pieces.Count(piece => piece.Source.Kind == kind);

  /// <summary>Tag texts of an area, joined.</summary>
  private static string Tags(LilMap map, LilMapArea area) => string.Join(",", area.Tags.Select(tag => map.Strings[tag]));

  #endregion

  /// <summary>Whole runs.</summary>
  public sealed class FullRunTests
  {
    [Fact]
    public void Start_PlaceholderForcedWithValidation_FinishesClean()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A whole run.
        var (status, world) = RunAll(PlaceholderConfig(seed));
        var map = world.Map;

        // Assert: Finished and completed with no validation issue at all.
        Assert.True(status.Result == EnGenResult.Finished && world.Phase == EnPhase.Completed, $"Seed {seed}: {status.Result}, phase {world.Phase}.");
        Assert.True(status.ValidationIssues.Count == 0,
          $"Seed {seed}: {string.Join("; ", status.ValidationIssues.Select(issue => $"{issue.Code}: {issue.Message}"))}");

        // Assert: One live space; outside, inside and outside.rest, all done.
        Assert.True(map.Spaces.Count(space => !space.Removed) == 1, $"Seed {seed}: {map.Spaces.Count(space => !space.Removed)} live spaces.");
        var areas = map.Areas.Where(area => !area.Removed).ToList();
        Assert.True(areas.Select(area => Tags(map, area)).SequenceEqual(["s.outside", "s.inside", "s.outside.rest"]),
          $"Seed {seed}: areas {string.Join(" | ", areas.Select(area => Tags(map, area)))}.");
        Assert.True(areas.All(area => area.State is EnAreaState.Expanded or EnAreaState.Finalized),
          $"Seed {seed}: states {string.Join(", ", areas.Select(area => area.State))}.");

        // Assert: Pieces for faces, one door or two (in a large room), a window and every non-reserve entity; nothing stale.
        var entities = map.Entities.Count(entity => !entity.Removed && entity.Kind != EnEntityKind.Reserve);
        Assert.True(Count(map, EnPieceSource.Faces) > 0 && Count(map, EnPieceSource.Entity) == entities,
          $"Seed {seed}: {Count(map, EnPieceSource.Faces)} face pieces, {Count(map, EnPieceSource.Entity)} entity pieces for {entities} entities.");
        var openingKeys = map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Opening).Select(piece => map.Strings[piece.AssetKey]).ToList();
        Assert.True(openingKeys.Count(key => key == "debug.geo.door") is 1 or 2 && openingKeys.Any(key => key.StartsWith("debug.geo.window", StringComparison.Ordinal)),
          $"Seed {seed}: opening pieces {string.Join(", ", openingKeys)}.");
        Assert.True(MapCompare.StaleChunks(map).Count == 0 && map.RealizedRevision == map.Revision - 1,
          $"Seed {seed}: stale {string.Join(", ", MapCompare.StaleChunks(map))}, realized {map.RealizedRevision}, revision {map.Revision}.");
      }
    }

    [Fact]
    public void Start_WithAMapThatFailsItsValidation_FinishesOnlyWithoutIt()
    {
      // Arrange: Doorways would have to be 10 m wide.
      var config = PlaceholderConfig(Seeds[0]);
      var strict = config with { Map = config.Map with { ValidatorOpts = config.Map.ValidatorOpts with { MinWalkWidth = 10f } } };
      var lenient = strict with { Map = strict.Map with { ValidatorOpts = strict.Map.ValidatorOpts with { Enabled = false } } };

      // Act: A run with the validation, and one without.
      var (failed, failedWorld) = RunAll(strict);
      var (finished, finishedWorld) = RunAll(lenient);

      // Assert: The first ends in finalization with the errors of the map; the second doesn't look.
      Assert.True(failed.Result == EnGenResult.ValidationError && failedWorld.Phase == EnPhase.Finalization, $"{failed.Result}, phase {failedWorld.Phase}.");
      Assert.Contains(failed.ValidationIssues, issue => issue.Code == EnIssueCode.MapOpeningTooSmall);
      Assert.True(finished.Result == EnGenResult.Finished && finishedWorld.Phase == EnPhase.Completed, $"{finished.Result}, phase {finishedWorld.Phase}.");
      Assert.Empty(finished.ValidationIssues);
    }

    [Fact]
    public void Resume_WithARequiredPassageNeverBuilt_FailsTheFinalValidation()
    {
      // Arrange: A world paused before its finalization, whose map gets a required passage nobody builds anymore.
      var config = PlaceholderConfig(Seeds[0]);
      var world = RunAll(config with { Debug = new CnfDebug { EndAtPhase = EnPhase.Map } }).World;
      Assert.True(world.Phase == EnPhase.Finalization, $"Paused in {world.Phase}.");
      world.Meta.Config = config;
      var leaves = world.Map.Areas.Where(area => area is { Removed: false, State: EnAreaState.Finalized }).ToList();
      var passage = new LevelMapEditor(world.Map, Seeds[0]).AddPassage(
        new LilPassageSpec { AreaA = leaves[0].Id, AreaB = leaves[1].Id, Kind = EnPassageKind.Door, Required = true });

      // Act: Restore it and finish the run.
      var session = new LevelGenSession();
      Assert.True(session.Restore(world) && session.Resume(EnRunKind.All), "The world was refused.");
      var status = WaitForTerminal(session);

      // Assert: The run fails for that passage alone.
      Assert.True(status.Result == EnGenResult.ValidationError, $"{status.Result} ({status.Error?.Message}).");
      var issue = Assert.Single(status.ValidationIssues);
      Assert.Equal((EnIssueCode.MapPassageRequiredNotRealized, LilIssueSubject.Passage(passage)), (issue.Code, issue.Subjects[0]));
    }

    [Fact]
    public void Start_SameSeedTwice_GivesIdenticalBytes()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Two whole runs of one config.
        var first = RunAll(PlaceholderConfig(seed)).World;
        var second = RunAll(PlaceholderConfig(seed)).World;

        // Assert: The same bytes.
        Assert.True(Bytes(first).SequenceEqual(Bytes(second)), $"Seed {seed}: the two runs differ.");
      }
    }

    [Fact]
    public void Start_DifferentSeeds_GiveDifferentRooms()
    {
      // Arrange/Act: The inside box of every seed.
      var boxes = Seeds.Select(seed => RunAll(PlaceholderConfig(seed)).World.Map.Areas[1].Bounds).ToList();

      // Assert: Not all the same.
      Assert.True(boxes.Distinct().Count() > 1, $"Every seed gave the room {boxes[0]}.");
    }
  }

  /// <summary>Stepped runs, as the editor app runs Step after Step.</summary>
  public sealed class SteppedRunTests
  {
    [Fact]
    public void StepRuns_SameSeedTwice_GiveIdenticalBytes()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Two stepped runs of one config.
        var first = RunStepped(PlaceholderConfig(seed));
        var second = RunStepped(PlaceholderConfig(seed));

        // Assert: The same number of stops and the same bytes at every stop.
        Assert.True(first.Count == second.Count, $"Seed {seed}: {first.Count} and {second.Count} stops.");
        for (var stop = 0; stop < first.Count; stop++)
          Assert.True(Bytes(first[stop]).SequenceEqual(Bytes(second[stop])), $"Seed {seed}: stop {stop + 1} differs.");
      }
    }

    [Fact]
    public void StepRuns_EachStopPublishesRealizedWorld_GeometryBeforeFurniture()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A stepped run.
        var worlds = RunStepped(PlaceholderConfig(seed));

        // Assert: Nothing stale at any stop.
        for (var stop = 0; stop < worlds.Count; stop++)
        {
          var stale = MapCompare.StaleChunks(worlds[stop].Map);
          Assert.True(stale.Count == 0, $"Seed {seed}, stop {stop + 1}: stale {string.Join(", ", stale)}.");
        }

        // Assert: Some stop shows face pieces with no entity pieces yet; the last shows entity pieces.
        Assert.True(worlds.Any(world => Count(world.Map, EnPieceSource.Faces) > 0 && Count(world.Map, EnPieceSource.Entity) == 0),
          $"Seed {seed}: no stop showed the bare room.");
        Assert.True(Count(worlds[^1].Map, EnPieceSource.Entity) > 0, $"Seed {seed}: no furniture at the end.");
      }
    }

    [Fact]
    public void StepRuns_EndWithSameMapAsWholeRun_UpToPieceOrderAndRevisions()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A stepped and a whole run of one config.
        var stepped = RunStepped(PlaceholderConfig(seed))[^1];
        var whole = RunAll(PlaceholderConfig(seed)).World;

        // Assert: The same map content.
        MapCompare.EqualIgnoringOrderAndRevisions(whole.Map, stepped.Map);
      }
    }

    [Fact]
    public void StepRuns_EndWithTheTablesOfAWholeRun()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A stepped run, realized at every stop, and a whole one, realized once.
        var stepped = RunStepped(PlaceholderConfig(seed))[^1].Map;
        var whole = RunAll(PlaceholderConfig(seed)).World.Map;

        // Assert: The same strings and finishes in the same order, so realizing added none.
        Assert.True(whole.Strings.SequenceEqual(stepped.Strings), $"Seed {seed}: the string tables differ.");
        Assert.True(whole.Finishes.Select(finish => finish.Key).SequenceEqual(stepped.Finishes.Select(finish => finish.Key)),
          $"Seed {seed}: the finish tables differ.");
      }
    }

    [Fact]
    public void SavedBareRoom_LoadsAndValidatesClean()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: The first stop showing the bare room (geometry, no furniture), saved and loaded.
        var bare = RunStepped(PlaceholderConfig(seed))
          .First(world => Count(world.Map, EnPieceSource.Faces) > 0 && Count(world.Map, EnPieceSource.Entity) == 0);
        using var stream = new MemoryStream(Bytes(bare));
        var loaded = LevelGenWorldSerializer.Read(stream);

        // Act: Validate the loaded map.
        var result = LevelMapValidation.Validate(loaded, CnfValidMapOpt.DefEnabled);

        // Assert: No issue; the loaded world is the saved one.
        Assert.True(result.Success && result.Issues.Count == 0,
          $"Seed {seed}: {string.Join("; ", result.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}");
        Assert.True(Bytes(loaded).SequenceEqual(Bytes(bare)), $"Seed {seed}: the round trip changed the world.");
      }
    }
  }

  /// <summary>Paused worlds that were saved, loaded and continued in another session.</summary>
  public sealed class RestoreTests
  {
    /// <summary>
    /// Configs to run: default and generated ones, each also stopping after every phase, so there are pauses before
    /// the graph, before the map and before finalization too.
    /// </summary>
    private static IEnumerable<(string Name, CnfLevelGeneration Config, PropMain? Props)> Cases()
    {
      EnPhase?[] stops = [null, EnPhase.Prepass, EnPhase.Graph, EnPhase.Map];
      foreach (var stop in stops)
      {
        var debug = new CnfDebug { EndAtPhase = stop, WarnGraphValidation = true };
        foreach (var seed in Seeds) yield return ($"seed {seed}, stop {stop}", PlaceholderConfig(seed) with { Debug = debug }, null);
        foreach (var difficulty in new[] { 0, 10, PropMain.MaxDifficulty })
        {
          var props = new PropMain { TextSeed = "mordor", Difficulty = difficulty };
          yield return ($"difficulty {difficulty}, stop {stop}", LevelGenConfig.Execute(props, DebugThemeCatalog.Shared) with { Debug = debug }, props);
        }
      }
    }

    /// <summary>Starts a run with Step and resumes it with Step until it stopped the given number of times.</summary>
    private static LevelGenSession StepTo(int stops, CnfLevelGeneration config, PropMain? props)
    {
      var session = new LevelGenSession();
      Assert.True(session.Start(EnRunKind.Step, config, DebugThemeCatalog.Shared, props: props), "Start was refused.");
      WaitForTerminal(session);
      for (var stop = 1; stop < stops; stop++)
      {
        Assert.True(session.Resume(EnRunKind.Step), $"Resume {stop} was refused.");
        WaitForTerminal(session);
      }
      return session;
    }

    /// <summary>Resumes a paused session with the given run kind until it finishes; returns its world.</summary>
    private static LilWorld Finish(LevelGenSession session, EnRunKind kind)
    {
      for (var run = 0; session.Status().Result != EnGenResult.Finished; run++)
      {
        Assert.True(run < MaxStepRuns, $"Not finished after {MaxStepRuns} runs.");
        Assert.True(session.Resume(kind), $"Resume was refused ({session.Status().Result}: {session.Status().Error?.Message}).");
        WaitForTerminal(session);
      }
      return session.World()!;
    }

    [Theory]
    [InlineData(EnRunKind.Step)]
    [InlineData(EnRunKind.All)]
    public void Restore_OfSavedWorld_AtEveryPause_EndsLikeUnsavedRun(EnRunKind kind)
    {
      var phases = new HashSet<EnPhase>();
      foreach (var (name, config, props) in Cases())
      {
        for (var stops = 1; ; stops++)
        {
          // Arrange: A run paused after that many stops; saved and loaded.
          var original = StepTo(stops, config, props);
          if (original.Status().Result == EnGenResult.Finished) break;
          var paused = original.Status();
          var saved = Bytes(original.World()!);
          var loaded = LevelGenWorldSerializer.Read(new MemoryStream(saved));
          phases.Add(loaded.Phase);

          // Act: Continue the loaded world in a new session, and the original in its own.
          var session = new LevelGenSession();
          Assert.True(session.Restore(loaded), $"{name}, stop {stops}: the restore was refused.");
          var restored = session.Status();
          var restoredBytes = Bytes(session.World()!);
          var expected = Finish(original, kind);
          var actual = Finish(session, kind);

          // Assert: The restored state is the paused one, except for the elapsed time.
          Assert.True(restored.Result == EnGenResult.Paused && restored.Seed == paused.Seed && restored.Completion.Equals(paused.Completion)
            && restored.Error is null && restored.Elapsed == TimeSpan.Zero, $"{name}, stop {stops}: {restored} instead of {paused}.");
          DeepAssert.Equal(paused.ValidationIssues, restored.ValidationIssues);
          Assert.True(restoredBytes.SequenceEqual(saved), $"{name}, stop {stops}: the restored world differs from the saved one.");

          // Assert: Both ended with the same data (the bytes hold everything except the run id) and issues.
          Assert.True(Bytes(actual).SequenceEqual(Bytes(expected)), $"{name}, stop {stops}: the finished worlds differ.");
          DeepAssert.Equal(original.Status().ValidationIssues, session.Status().ValidationIssues);
          Assert.True(session.Status().Completion.Equals(1f), $"{name}, stop {stops}: completion {session.Status().Completion}.");
        }
      }

      // Assert: The pauses covered every phase a run can pause in.
      Assert.True(phases.SetEquals([EnPhase.Graph, EnPhase.Map, EnPhase.Finalization]), $"Phases: {string.Join(", ", phases)}.");
    }

    [Fact]
    public void Restore_BuildsFromTheWorldsOwnCatalog()
    {
      // Arrange: A world paused before its map, saved with a catalog whose wall is thicker.
      const float thickness = 0.16f;
      var world = StepTo(1, PlaceholderConfig(Seeds[0]), null).World()!;
      var debug = DebugThemeCatalog.Create();
      var types = new Dictionary<string, ThmBoundaryType>(debug.Assets.BoundaryTypes);
      types["debug.geo.wall"] = types["debug.geo.wall"] with { Thickness = thickness };
      world.Meta.Catalog = ThmCatalog.Create(debug.Assets with { BoundaryTypes = types }, debug.Degeneration, debug.Themes.Values);
      var loaded = LevelGenWorldSerializer.Read(new MemoryStream(Bytes(world)));

      // Act: Continue it.
      var session = new LevelGenSession();
      Assert.True(session.Restore(loaded), "The restore was refused.");
      var finished = Finish(session, EnRunKind.All);

      // Assert: The map has the thicker wall, and the world still the changed catalog.
      var wall = finished.Map.BoundaryTypes.Skip(1).Single(type => finished.Map.Strings[type.Key] == "debug.geo.wall");
      Assert.Equal(thickness, wall.Thickness);
      Assert.Equal(thickness, finished.Meta.Catalog!.Assets.BoundaryTypes["debug.geo.wall"].Thickness);
    }

    [Fact]
    public void Restore_AfterTheConfigWasEdited_KeepsDegenerationAndWearOfTheMap()
    {
      // Arrange: A world with a started map, a degeneration and wear; its config is then edited.
      var config = PlaceholderConfig(Seeds[0]);
      config = config with { General = config.General with { Degeneration = 30f, Wear = 0.3f } };
      var world = StepTo(1, config, null).World()!;
      for (var stops = 2; world.Map.Areas.Count == 0; stops++) world = StepTo(stops, config, null).World()!;
      Assert.True(world.Phase != EnPhase.Completed, "The run finished before the map could be restored.");
      world.Meta.Config = config with { General = config.General with { Degeneration = 90f, Wear = 0.9f } };

      // Act: Continue it.
      var session = new LevelGenSession();
      Assert.True(session.Restore(world), "The restore was refused.");

      // Assert: The level keeps the values it was started with.
      var map = Finish(session, EnRunKind.All).Map;
      Assert.Equal((30f, 0.3f), (map.Degeneration, map.Wear));
    }

    [Fact]
    public void Restore_OfUnstartedWorld_RunsWholeGeneration()
    {
      // Arrange: A world with a config and nothing else (a run paused before its first step).
      var session = new LevelGenSession();
      var config = PlaceholderConfig(7);

      // Act: Restore it and run it to the end.
      Assert.True(session.Restore(new LilWorld { Meta = new LilWorldMeta { Config = config, Catalog = DebugThemeCatalog.Create() } }), "The restore was refused.");
      var world = Finish(session, EnRunKind.All);

      // Assert: The same level as a run from scratch.
      Assert.True(Bytes(world).SequenceEqual(Bytes(RunAll(config).World)), "The worlds differ.");
    }

    [Fact]
    public void Start_StoresPropsAndConfigInWorld()
    {
      // Arrange: Properties and the config generated from them.
      var props = new PropMain { TextSeed = "mordor", Difficulty = 4 };
      var config = LevelGenConfig.Execute(props, DebugThemeCatalog.Shared);

      // Act: A run with props and one without.
      var with = StepTo(1, config, props).World()!;
      var without = StepTo(1, config, null).World()!;

      // Assert: What was given is there; the props change nothing else.
      Assert.Equal(props, with.Meta.Props);
      Assert.Equal(config, with.Meta.Config);
      Assert.Null(without.Meta.Props);
      Assert.Equal(config, without.Meta.Config);
      without.Meta.Props = props;
      Assert.True(Bytes(with).SequenceEqual(Bytes(without)), "The props changed the world.");
    }
  }

  /// <summary>Run ids: one per run from scratch in a session, kept by Resume, never serialized.</summary>
  public sealed class RunIdTests
  {
    /// <summary>Starts a whole run in a session and returns the world it publishes.</summary>
    private static LilWorld StartAll(LevelGenSession session, long seed = 0)
    {
      Assert.True(session.Start(EnRunKind.All, PlaceholderConfig(seed), DebugThemeCatalog.Shared), "Start was refused.");
      var status = WaitForTerminal(session);
      Assert.True(status.Result == EnGenResult.Finished, $"Run ended {status.Result} ({status.Error?.Message}).");
      return session.World()!;
    }

    [Fact]
    public void NewSession_FirstRunHasIdOne()
    {
      // Arrange/Act: The first run of a fresh session.
      var world = StartAll(new LevelGenSession());

      // Assert: Id 1.
      Assert.True(world.RunId == 1, $"Run id {world.RunId}.");
    }

    [Fact]
    public void Start_Twice_GivesIncreasingRunIds()
    {
      // Arrange: One session.
      var session = new LevelGenSession();

      // Act: Two runs from scratch, the same seed.
      var first = StartAll(session);
      var second = StartAll(session);

      // Assert: Ids 1 and 2.
      Assert.True(first.RunId == 1 && second.RunId == 2, $"Run ids {first.RunId} and {second.RunId}.");
    }

    [Fact]
    public void StepRuns_Resume_KeepsRunId()
    {
      // Arrange/Act: A stepped run (Start, then Resume after every stop) in a fresh session.
      var worlds = RunStepped(PlaceholderConfig(0));

      // Assert: Several stops, all with id 1.
      Assert.True(worlds.Count > 1, $"Only {worlds.Count} stops.");
      Assert.True(worlds.All(world => world.RunId == 1), $"Run ids {string.Join(", ", worlds.Select(world => world.RunId))}.");
    }

    [Fact]
    public void Clear_ThenStart_GivesNewRunId()
    {
      // Arrange: A finished run, then Clear.
      var session = new LevelGenSession();
      var before = StartAll(session);
      Assert.True(session.Clear(TimeSpan.Zero), "Clear was refused.");

      // Act: Start again.
      var after = StartAll(session);

      // Assert: A larger id than before.
      Assert.True(after.RunId > before.RunId, $"Run id {after.RunId} after Clear, {before.RunId} before.");
    }

    [Fact]
    public void World_EachCopy_CarriesRunId()
    {
      // Arrange: The second run of a session.
      var session = new LevelGenSession();
      StartAll(session);
      StartAll(session);

      // Act: A copy of the published copy.
      var copy = WorldCopy.Copy(session.World())!;

      // Assert: Id 2.
      Assert.True(copy.RunId == 2, $"Run id {copy.RunId}.");
    }

    [Fact]
    public void RoundTrip_DropsRunId_AndRunsOfOneSessionGiveIdenticalBytes()
    {
      // Arrange: Two runs of one seed in one session (ids 1 and 2).
      var session = new LevelGenSession();
      var first = StartAll(session);
      var second = StartAll(session);

      // Act: Save and load the second.
      using var stream = new MemoryStream(Bytes(second));
      var loaded = LevelGenWorldSerializer.Read(stream);

      // Assert: The id is not saved: the bytes match and a loaded world has id 0.
      Assert.True(Bytes(first).SequenceEqual(Bytes(second)), "Runs with different ids gave different bytes.");
      Assert.True(loaded.RunId == 0, $"Loaded run id {loaded.RunId}.");
    }
  }
}
