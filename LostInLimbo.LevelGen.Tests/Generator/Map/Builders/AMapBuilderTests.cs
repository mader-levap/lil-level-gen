using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders;

/// <summary>Tests of what <see cref="AMapBuilder"/> gives a builder that overrides nothing.</summary>
public sealed class AMapBuilderTests
{
  /// <summary>A builder with every default.</summary>
  private sealed class PlainBuilder : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => "plain";

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context) { }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area) { }
  }

  /// <summary>A builder that expects four steps per area.</summary>
  private sealed class SlowBuilder : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => "slow";

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context) { }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area) { }

    /// <inheritdoc/>
    public override int AreaSteps(MapBuildContext context, LilMapArea area) => 4;
  }

  /// <summary>A builder that expects ten steps below each of its areas.</summary>
  private sealed class SplittingBuilder : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => "splitting";

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context) { }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area) { }

    /// <inheritdoc/>
    public override int StepsBelow(MapBuildContext context, LilMapArea area) => 10;
  }

  /// <summary>A map of space 1, a finished root area, a finished child of it, and removed objects that would spoil it.</summary>
  private static LilMap CompleteMap()
  {
    var map = new LilMap();
    map.Strings.Add("plain");
    map.Spaces.Add(new LilSpace { Id = 1 });
    map.Areas.Add(new LilMapArea { Id = 1, SpaceId = 1, State = EnAreaState.Expanded });
    map.Areas.Add(new LilMapArea { Id = 2, SpaceId = 1, ParentId = 1, State = EnAreaState.Finalized });
    map.Areas.Add(new LilMapArea { Id = 3, SpaceId = 1, State = EnAreaState.Planned, Removed = true });
    map.Areas.Add(new LilMapArea { Id = 4, SpaceId = 1, State = EnAreaState.Building, Removed = true });
    return map;
  }

  /// <summary>Context over a map; the plain builder is the only one it finds.</summary>
  private static MapBuildContext Context(LilMap map) =>
    new(map, CnfLevelGeneration.Default, new LilStats(), 1, DebugThemeCatalog.Shared, name => name == "plain" ? new PlainBuilder() : null);

  [Theory]
  [InlineData("nothing", true)]
  [InlineData("another space removed", true)]
  [InlineData("space removed", false)]
  [InlineData("root removed", false)]
  [InlineData("child planned", false)]
  [InlineData("child building", false)]
  public void IsComplete_NeedsALiveSpace_ALiveRoot_AndNoPendingArea(string change, bool expected)
  {
    // Arrange: The complete map with one thing changed.
    var map = CompleteMap();
    switch (change)
    {
      case "space removed": map.Spaces[0].Removed = true; break;
      case "another space removed": map.Spaces.Add(new LilSpace { Id = 2, Removed = true }); break;
      case "root removed": map.Areas[0].Removed = true; break;
      case "child planned": map.Areas[1].State = EnAreaState.Planned; break;
      case "child building": map.Areas[1].State = EnAreaState.Building; break;
    }

    // Act/Assert: Removed areas never count.
    Assert.True(new PlainBuilder().IsComplete(Context(map)) == expected, $"After \"{change}\" the map should be complete: {expected}.");
  }

  /// <summary>Progress a plain root builder reports after some steps, with only the child of the complete map changed.</summary>
  private static float ProgressWith(EnAreaState state, int stage, string builder, long steps)
  {
    var map = CompleteMap();
    map.Strings.AddRange(["slow", "splitting", "gone"]);
    var child = map.Areas[1];
    (child.State, child.Stage, child.Builder) = (state, stage, map.Strings.IndexOf(builder));
    AMapBuilder? Find(string name) => name switch
    {
      "plain" => new PlainBuilder(),
      "slow" => new SlowBuilder(),
      "splitting" => new SplittingBuilder(),
      _ => null,
    };
    return new PlainBuilder().EstimateProgress(
      new MapBuildContext(map, CnfLevelGeneration.Default, new LilStats { Steps = steps }, 1, DebugThemeCatalog.Shared, Find));
  }

  [Theory]
  [InlineData(EnAreaState.Planned, 0, "plain", 1, 0.5f)] // one step left
  [InlineData(EnAreaState.Building, 1, "plain", 3, 0.75f)] // took longer than expected: still one left
  [InlineData(EnAreaState.Building, 9, "plain", 9, 0.9f)]
  [InlineData(EnAreaState.Planned, 0, "slow", 4, 0.5f)] // all four left
  [InlineData(EnAreaState.Building, 3, "slow", 4, 0.8f)]
  [InlineData(EnAreaState.Planned, 0, "splitting", 11, 0.5f)] // its own step and ten below it
  [InlineData(EnAreaState.Building, 1, "splitting", 11, 0.5f)] // its own late step doesn't pay for those below
  [InlineData(EnAreaState.Planned, 0, "gone", 1, 0.5f)] // no such builder: one step
  [InlineData(EnAreaState.Planned, 0, "slow", 0, 0f)] // nothing done
  [InlineData(EnAreaState.Finalized, 0, "slow", 1, 1f)] // complete
  public void EstimateProgress_IsStepsDone_OfThoseAndTheOnesLeft(EnAreaState state, int stage, string builder, long steps, float expected)
  {
    // Act: The estimate of the plain builder, which asks the one the child names; removed areas don't count.
    var progress = ProgressWith(state, stage, builder, steps);

    // Assert: Done / (done + left).
    Assert.True(MathF.Abs(progress - expected) < 1e-6f, $"Progress {progress}, expected {expected}.");
  }

  [Fact]
  public void EstimateProgress_WithoutPendingAreas_ButIncomplete_IsBelowOne()
  {
    // Arrange: A space whose root areas are all gone, after three steps.
    var map = CompleteMap();
    map.Areas[0].Removed = true;

    // Act: The estimate.
    var progress = new PlainBuilder().EstimateProgress(
      new MapBuildContext(map, CnfLevelGeneration.Default, new LilStats { Steps = 3 }, 1, DebugThemeCatalog.Shared));

    // Assert: One step is always left.
    Assert.True(progress == 0.75f, $"Progress {progress}.");
  }

  #region Demand and needs

  [Fact]
  public void Demand_ByDefault_IsAnything()
  {
    // Act: Ask a builder that overrides nothing.
    var demand = new PlainBuilder().Demand(Context(CompleteMap()), new DemandRequest { Tags = ["f.bathroom"] });

    // Assert: Any size, no windows, nothing below an area.
    Assert.True((demand.Smallest, demand.Preferred, demand.Windows) == (null, null, EnWindowWish.None), $"{demand}.");
  }

  /// <summary>A builder that needs one material and may hand areas to others.</summary>
  private sealed class NeedyBuilder(string name, string material, params string[] children) : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => name;

    /// <inheritdoc/>
    public override CatalogNeeds CatalogNeeds => new() { Materials = [material] };

    /// <inheritdoc/>
    public override IReadOnlyList<string> ChildBuilders => children;

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context) { }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area) { }
  }

  [Theory]
  [InlineData("wood", "wood", "wood", null)]
  [InlineData("gold", "wood", "gold", "'flat' needs material 'gold'")] // its own needs first
  [InlineData("wood", "gold", "wood", "'bath' needs material 'gold'")]
  [InlineData("wood", "wood", "gold", "'tub' needs material 'gold'")] // two levels down
  public void FindCatalogProblem_FollowsTheBuildersAreasAreHandedTo(string flat, string bath, string tub, string? expected)
  {
    // Arrange: A flat hands areas to a bath and to a builder nobody registered; the bath to a tub, which hands some back.
    AMapBuilder[] builders =
      [new NeedyBuilder("flat", flat, "gone", "bath"), new NeedyBuilder("bath", bath, "tub", "bath"), new NeedyBuilder("tub", tub, "flat", "bath")];
    var asked = new List<string>();
    AMapBuilder? Find(string name)
    {
      asked.Add(name);
      return builders.FirstOrDefault(builder => builder.Name == name);
    }

    // Act: Check the flat with a catalog that has wood, but no gold.
    var problem = builders[0].FindCatalogProblem(new TestCatalogs.Valid().Create(), null, Find);

    // Assert: The builder with the need is named; the unknown one is no problem, and each is looked up once.
    if (expected is null) Assert.Null(problem);
    else Assert.Equal($"Builder {expected}, which the theme catalog doesn't have.", problem);
    Assert.True(asked.Distinct().Count() == asked.Count, $"Looked up: {string.Join(", ", asked)}.");
  }

  #endregion

  [Fact]
  public void TestBuilder_ExpandArea_Throws()
  {
    // Act/Assert: It creates no areas, so an area that names it is an error, named in the message.
    var map = CompleteMap();
    var error = Assert.Throws<InvalidOperationException>(() => new MapBuilderTest().ExpandArea(Context(map), map.Areas[1]));
    Assert.Contains("area 2", error.Message);
  }
}
