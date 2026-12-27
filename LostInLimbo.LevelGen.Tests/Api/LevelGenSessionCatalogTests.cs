using System.Diagnostics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests what <see cref="LevelGenSession"/> does with the theme catalog and the style: which ones <see cref="LevelGenSession.Start"/> and
/// <see cref="LevelGenSession.CanRestore"/> refuse, and that a run uses them.
/// </summary>
public sealed class LevelGenSessionCatalogTests
{
  #region Helpers

  /// <summary>Longest wait for one run to stop.</summary>
  private static readonly TimeSpan TerminalTimeout = TimeSpan.FromSeconds(10);

  /// <summary>Most Step runs until a level is finished.</summary>
  private const int MaxStepRuns = 20;

  /// <summary>Waits until no run is in flight.</summary>
  private static GenerationStatus Wait(LevelGenSession session)
  {
    var stopwatch = Stopwatch.StartNew();
    while (session.Status().Result == EnGenResult.Running)
    {
      Assert.True(stopwatch.Elapsed < TerminalTimeout, $"The run did not stop within {TerminalTimeout}.");
      Thread.Sleep(1);
    }
    return session.Status();
  }

  /// <summary>The default config with a style and map validation.</summary>
  private static CnfLevelGeneration Config(CnfStyle? style = null) => CnfLevelGeneration.Default with
  {
    Style = style ?? CnfStyle.Default, Map = CnfLevelGeneration.Default.Map with { ValidatorOpts = CnfValidMapOpt.DefEnabled },
  };

  /// <summary>A world of a whole run.</summary>
  private static LilWorld Finished(CnfLevelGeneration config, ThmCatalog catalog)
  {
    var session = new LevelGenSession();
    Assert.True(session.Start(EnRunKind.All, config, catalog), "Start was refused.");
    var status = Wait(session);
    Assert.True(status.Result == EnGenResult.Finished, $"The run ended {status.Result} ({status.Error?.Message}).");
    return session.World()!;
  }

  /// <summary>The worlds of a stepped run, one per stop; the last is finished.</summary>
  private static List<LilWorld> Stepped(CnfLevelGeneration config, ThmCatalog catalog)
  {
    var (session, worlds) = (new LevelGenSession(), new List<LilWorld>());
    Assert.True(session.Start(EnRunKind.Step, config, catalog), "Start was refused.");
    while (true)
    {
      var status = Wait(session);
      worlds.Add(session.World()!);
      if (status.Result == EnGenResult.Finished) return worlds;
      Assert.True(worlds.Count < MaxStepRuns && session.Resume(EnRunKind.Step), $"Stop {worlds.Count}: {status.Result} ({status.Error?.Message}).");
    }
  }

  /// <summary>One paused world per phase a run can pause in, by phase, and one that never started.</summary>
  private static Dictionary<EnPhase, LilWorld> PausedWorlds(CnfLevelGeneration config, ThmCatalog catalog)
  {
    var worlds = new Dictionary<EnPhase, LilWorld> { [EnPhase.Prepass] = new() { Meta = new LilWorldMeta { Config = config, Catalog = catalog } } };
    foreach (var endAt in new[] { EnPhase.Prepass, EnPhase.Graph, EnPhase.Map })
    {
      var session = new LevelGenSession();
      Assert.True(session.Start(EnRunKind.All, config with { Debug = (config.Debug ?? new CnfDebug()) with { EndAtPhase = endAt } }, catalog), "Start was refused.");
      Assert.True(Wait(session).Result == EnGenResult.Paused, $"The run to {endAt} ended {session.Status().Result}.");
      var world = session.World()!;
      world.Meta.Config = config;
      worlds.Add(world.Phase, world);
    }
    Assert.Equal([EnPhase.Prepass, EnPhase.Graph, EnPhase.Map, EnPhase.Finalization], worlds.Keys.Order());
    return worlds;
  }

  /// <summary>Asserts that a session refuses to start for a reason and stays as it was.</summary>
  private static void AssertStartRefused(string paramName, string reason, CnfLevelGeneration config, ThmCatalog catalog)
  {
    var session = new LevelGenSession();
    Assert.Contains(reason, Assert.Throws<ArgumentException>(paramName, () => session.Start(EnRunKind.All, config, catalog)).Message);
    Assert.True(session.Status().Result == EnGenResult.None, $"The refused start left {session.Status().Result}.");
  }

  /// <summary>Asserts whether a world can be restored; when not, for a reason.</summary>
  private static void AssertRestore(LilWorld world, string? refusal)
  {
    Assert.True(LevelGenSession.CanRestore(world, out var problem) == refusal is null, $"Phase {world.Phase}: {problem ?? "accepted"}.");
    if (refusal is not null) Assert.Contains(refusal, problem);
  }

  /// <summary>A sound copy of the debug catalog in which a key is another one everywhere.</summary>
  private static ThmCatalog Renamed(string key)
  {
    var debug = DebugThemeCatalog.Shared;
    string Rename(string json) => json.Replace($"\"{key}\"", "\"renamed\"");
    return ThmCatalog.Create(LevelGenSerializer.DeserializeAssets(Rename(LevelGenSerializer.SerializeAssets(debug.Assets))), debug.Degeneration,
      [LevelGenSerializer.DeserializeTheme(Rename(LevelGenSerializer.SerializeTheme(debug.Themes[DebugKeys.Theme])))]);
  }

  /// <summary><see cref="Renamed"/>, with an asset of another kind under the old key.</summary>
  private static ThmCatalog OfAnotherKind(string key)
  {
    var renamed = Renamed(key);
    var assets = new Dictionary<string, ThmAsset>(renamed.Assets.Assets) { [key] = renamed.Assets.Assets[DebugKeys.FloorSeam] };
    return ThmCatalog.Create(renamed.Assets with { Assets = assets }, renamed.Degeneration, renamed.Themes.Values);
  }

  #endregion

  /// <summary>Catalogs that can't be used at all.</summary>
  public sealed class CatalogTests
  {
    [Fact]
    public void Start_WithNullCatalog_ThrowsWithoutClaimingRun()
    {
      // Act/Assert: The catalog is required.
      var session = new LevelGenSession();
      Assert.Throws<ArgumentNullException>("catalog", () => session.Start(EnRunKind.All, Config(), null!));
      Assert.Equal(EnGenResult.None, session.Status().Result);
    }

    [Fact]
    public void Start_WithErrorsInCatalog_IsRefused()
    {
      // Arrange: A catalog as a loaded world can have it: its themes name assets that aren't there.
      var debug = DebugThemeCatalog.Shared;
      var broken = ThmCatalog.CreateUnchecked(new ThmAssets(), debug.Degeneration, debug.Themes.Values);

      // Act/Assert: Refused, whatever the builder needs.
      AssertStartRefused("catalog", "theme catalog is invalid", Config(), broken);
      AssertStartRefused("catalog", "theme catalog is invalid", TestConfigs.WithDebug(new CnfDebug()), broken);
    }

    [Fact]
    public void Start_WithTheCatalogOfALoadedWorld_IsAccepted()
    {
      // Arrange: A saved and loaded world; nothing checked its catalog.
      using var stream = new MemoryStream();
      LevelGenWorldSerializer.Write(Finished(Config(), DebugThemeCatalog.Shared), stream);
      stream.Position = 0;
      var loaded = LevelGenWorldSerializer.Read(stream);

      // Act: Generate the level again from its own config and catalog.
      var again = Finished(loaded.Meta.Config!, loaded.Meta.Catalog!);

      // Assert: The same map.
      DeepAssert.Equal(loaded.Map, again.Map);
      Assert.Same(loaded.Meta.Catalog, again.Meta.Catalog);
    }
  }

  /// <summary>What the root builder needs from the catalog.</summary>
  public sealed class NeedsTests
  {
    [Fact]
    public void MissingEntry_IsRefusedUntilTheMapIsBuilt()
    {
      // Arrange: Paused worlds, and for each entry the placeholder needs a catalog without it.
      var worlds = PausedWorlds(Config(), DebugThemeCatalog.Shared);
      var needs = new MapBuilderPlaceholder().CatalogNeeds;
      var cases = needs.Themes.Select(key => (Key: key, Entry: $"theme '{key}'"))
        .Concat(needs.Zones.Select(need => (need.Zone, $"zone '{need.Zone}' of theme '{need.Theme}'")))
        .Concat(needs.BoundaryTypes.Select(key => (key, $"boundary type '{key}'")))
        .Concat(needs.Materials.Select(key => (key, $"material '{key}'")))
        .Concat(needs.Assets.Select(need => (need.Key, $"asset '{need.Key}' of kind {need.Kind}"))).ToList();
      Assert.True(cases.Count > 20, $"Only {cases.Count} entries.");

      foreach (var (key, entry) in cases)
      {
        // Act/Assert: Start names the builder and the entry.
        var (catalog, reason) = (Renamed(key), $"Builder 'placeholder' needs {entry}");
        AssertStartRefused("catalog", reason, Config(), catalog);

        // Act/Assert: So does restoring, as long as the builder may have to build.
        foreach (var (phase, world) in worlds)
        {
          world.Meta.Catalog = catalog;
          AssertRestore(world, phase <= EnPhase.Map ? reason : null);
        }
      }
    }

    [Theory]
    [InlineData(DebugKeys.Table, "asset 'debug.ent.table' of kind Entity")]
    [InlineData(DebugKeys.Door, "asset 'debug.geo.door' of kind Opening")]
    public void AssetOfAnotherKind_IsRefusedUntilTheMapIsBuilt(string key, string entry)
    {
      // Arrange: A catalog with a seam under the key.
      var catalog = OfAnotherKind(key);

      // Act/Assert: As if it were missing.
      AssertStartRefused("catalog", entry, Config(), catalog);
      foreach (var (phase, world) in PausedWorlds(Config(), DebugThemeCatalog.Shared))
      {
        world.Meta.Catalog = catalog;
        AssertRestore(world, phase <= EnPhase.Map ? entry : null);
      }
    }

    [Fact]
    public void BuilderWithoutNeeds_TakesAnySoundCatalog()
    {
      // Arrange: A catalog without anything the placeholder needs, and the builder that only counts steps.
      var catalog = new TestCatalogs.Valid().Create();
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 0, TestBuilderSteps = 2 });

      // Act: Run a level with it.
      var world = Finished(config, catalog);

      // Assert: The world keeps the catalog it was given; every pause of such a run can be restored.
      Assert.Same(catalog, world.Meta.Catalog);
      Assert.All(PausedWorlds(config, catalog).Values, paused => AssertRestore(paused, null));
    }
  }

  /// <summary>Themes, subthemes and zones to start with, checked against the catalog and the style.</summary>
  public sealed class StartTests
  {
    [Fact]
    public void WhatCantBeUsed_IsRefusedInEveryPhase()
    {
      // Arrange: Paused worlds of a sound start in a theme of the style.
      static CnfLevelGeneration WithStart(CnfMapStart start)
      {
        var config = Config(TestCatalogs.Styled.Style(TestCatalogs.Styled.Old));
        return config with { Map = config.Map with { Start = start } };
      }
      var worlds = PausedWorlds(WithStart(new CnfMapStart { Theme = DebugKeys.Theme }), TestCatalogs.Styled.Shared);
      Assert.All(worlds.Values, world => AssertRestore(world, null));

      foreach (var (start, reason) in new[]
      {
        (new CnfMapStart { Theme = "gone" }, "Start theme 'gone' is not in the theme catalog"),
        (new CnfMapStart { Theme = "home" }, "Start theme 'home' is not in the style"),
        (new CnfMapStart { Theme = DebugKeys.Theme, Subtheme = "hut" }, "no subtheme 'hut'"),
        (new CnfMapStart { Theme = DebugKeys.Theme, Zone = "hut" }, "no zone 'hut'"),
      })
      {
        // Act/Assert: Both refuse with the reason, restoring also after the map was built.
        var config = WithStart(start);
        AssertStartRefused("config", reason, config, TestCatalogs.Styled.Shared);
        foreach (var world in worlds.Values)
        {
          world.Meta.Config = config;
          AssertRestore(world, reason);
        }
      }
    }
  }

  /// <summary>Styles, checked against the catalog and used by the run.</summary>
  public sealed class StyleTests
  {
    /// <summary>Styles that name something the catalog doesn't have, with what the refusal must say.</summary>
    private static IEnumerable<(CnfStyleTheme Theme, string Reason)> UnknownStyles()
    {
      var home = new CnfStyleTheme { Theme = "home" };
      yield return (new CnfStyleTheme { Theme = "gone" }, "'gone' is not in the theme catalog");
      yield return (home with { Subthemes = new Dictionary<string, float> { ["hut"] = 1f } }, "no subtheme 'hut'");
      yield return (home with { Knobs = new Dictionary<string, string> { ["class"] = "poor" } }, "no knob 'class'");
      yield return (home with { Knobs = new Dictionary<string, string> { ["era"] = "soviet" } }, "no value 'soviet'");
    }

    [Fact]
    public void UnknownNames_AreRefusedInEveryPhase()
    {
      // Arrange: Paused worlds of a sound style.
      var worlds = PausedWorlds(Config(TestCatalogs.Styled.Style(TestCatalogs.Styled.Old)), TestCatalogs.Styled.Shared);
      Assert.All(worlds.Values, world => AssertRestore(world, null));

      foreach (var (theme, reason) in UnknownStyles())
      {
        // Act/Assert: Both refuse with the reason, restoring also after the map was built.
        var config = Config(new CnfStyle { Themes = [theme] });
        AssertStartRefused("config", reason, config, TestCatalogs.Styled.Shared);
        foreach (var world in worlds.Values)
        {
          world.Meta.Config = config;
          AssertRestore(world, reason);
        }
      }
    }

    [Theory]
    [InlineData(TestCatalogs.Styled.New, DebugKeys.ThresholdSeam, TestCatalogs.Styled.OldThreshold)]
    [InlineData(TestCatalogs.Styled.Old, TestCatalogs.Styled.OldThreshold, DebugKeys.ThresholdSeam)]
    public void Run_RealizesWithTheKnobValuesOfItsStyle(string era, string expected, string other)
    {
      // Arrange: A style with one of the knob's values, which have different thresholds.
      var config = Config(TestCatalogs.Styled.Style(era));

      // Act: Run a level at once and in steps.
      var full = Finished(config, TestCatalogs.Styled.Shared);
      var stepped = Stepped(config, TestCatalogs.Styled.Shared)[^1];

      // Assert: Every door has the threshold of the value, and both runs give the same tables and pieces.
      var keys = full.Map.Pieces.Select(piece => full.Map.Strings[piece.AssetKey]).ToList();
      Assert.Contains(expected, keys);
      Assert.DoesNotContain(other, keys);
      Assert.Equal(full.Map.Strings, stepped.Map.Strings);
      MapCompare.EqualIgnoringOrderAndRevisions(full.Map, stepped.Map);
    }

    [Fact]
    public void Run_GivesTheSameLevelHoweverKeysAreSpelled()
    {
      // Arrange: A catalog and a style, and both again with keys in other spellings.
      var catalog = TestCatalogs.Respelled(TestCatalogs.Styled.Shared, out _);
      var style = new CnfStyle { Themes = [new CnfStyleTheme { Theme = "Debug", Knobs = new Dictionary<string, string> { ["Era"] = "oLD" } }] };

      // Act: Run a level with each.
      var plain = Finished(Config(TestCatalogs.Styled.Style(TestCatalogs.Styled.Old)), TestCatalogs.Styled.Shared);
      var respelled = Finished(Config(style), catalog);

      // Assert: The spelling of the catalog is in the map, no issue is, and that is the only difference.
      Assert.Contains(DebugKeys.Door.ToUpperInvariant(), respelled.Map.Strings);
      Assert.Empty(LevelMapValidation.Validate(respelled, CnfValidMapOpt.Default).Issues.Except(LevelMapValidation.Validate(plain, CnfValidMapOpt.Default).Issues));
      foreach (var strings in new[] { plain.Map.Strings, respelled.Map.Strings })
        for (var index = 0; index < strings.Count; index++) strings[index] = strings[index].ToLowerInvariant();
      Assert.Equal(plain.Map.Strings, respelled.Map.Strings);
      MapCompare.EqualIgnoringOrderAndRevisions(plain.Map, respelled.Map);
    }

    [Theory]
    [InlineData(TestCatalogs.Styled.New, false)]
    [InlineData(TestCatalogs.Styled.Old, true)]
    public void Validation_ComparesWithTheKnobValuesOfTheStyle(string era, bool differs)
    {
      // Arrange: A world paused before its validation whose doors, sized like the debug door, now take the theme's default.
      var config = Config(TestCatalogs.Styled.Style(era));
      var world = PausedWorlds(config, TestCatalogs.Styled.Shared)[EnPhase.Finalization];
      foreach (var opening in world.Map.Openings.Where(opening => opening.Kind == EnOpeningKind.Doorway)) opening.Asset = 0;

      // Act: Validate it by itself, and let a run do it.
      var result = LevelMapValidation.Validate(world, CnfValidMapOpt.Default);
      var session = new LevelGenSession();
      Assert.True(session.Restore(world) && session.Resume(EnRunKind.All), "The world was refused.");
      var issues = Wait(session).ValidationIssues;

      // Assert: Only the old door has another size.
      Assert.Equal(differs, result.Issues.Any(issue => issue.Code == EnIssueCode.MapOpeningClearDiffers));
      Assert.Equal(differs, issues.Any(issue => issue.Code == EnIssueCode.MapOpeningClearDiffers));
    }

    [Fact]
    public void Validation_OfAWorldWithoutConfig_TakesDefaultValues()
    {
      // Arrange: A world with the other door, and no config.
      var world = Finished(Config(TestCatalogs.Styled.Style(TestCatalogs.Styled.Old)), TestCatalogs.Styled.Shared);
      foreach (var opening in world.Map.Openings.Where(opening => opening.Kind == EnOpeningKind.Doorway)) opening.Asset = 0;
      world.Meta.Config = null;

      // Act/Assert: The doors fit the default value.
      IssueAssert.Clean(LevelMapValidation.Validate(world, CnfValidMapOpt.Default));
    }

    [Fact]
    public void World_KeepsItsStyle_WhenSaved()
    {
      // Arrange: A finished world with a style.
      var world = Finished(Config(TestCatalogs.Styled.Style(TestCatalogs.Styled.Old)), TestCatalogs.Styled.Shared);

      // Act: Save and load it.
      using var stream = new MemoryStream();
      LevelGenWorldSerializer.Write(world, stream);
      stream.Position = 0;
      var loaded = LevelGenWorldSerializer.Read(stream);

      // Assert: The same config, style included.
      Assert.Equal(TestCatalogs.Styled.Style(TestCatalogs.Styled.Old), loaded.Meta.Config!.Style);
      Assert.Equal(world.Meta.Config, loaded.Meta.Config);
    }
  }
}
