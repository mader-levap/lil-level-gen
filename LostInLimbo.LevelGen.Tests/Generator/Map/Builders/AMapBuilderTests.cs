using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;
using LostInLimbo.LevelGen.Support.DebugCatalog;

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

  [Theory]
  [InlineData(1, "plain", 0.75f)] // one step expected, but it is still building after one: half done
  [InlineData(3, "plain", 0.875f)]
  [InlineData(1, "", 0.75f)] // no such builder: one step
  public void EstimateProgress_BuildingArea_ExpectsOneStep_AndIsNeverDone(int stage, string builder, float expected)
  {
    // Arrange: A finished root and a child that still builds.
    var map = CompleteMap();
    var child = map.Areas[1];
    (child.State, child.Stage, child.Builder) = (EnAreaState.Building, stage, map.Strings.IndexOf(builder));

    // Act: The estimate, and the step count behind it.
    var plain = new PlainBuilder();
    var progress = plain.EstimateProgress(Context(map));

    // Assert: The mean of 1 and stage / (stage + 1).
    Assert.Equal(1, plain.AreaSteps(Context(map), child));
    Assert.True(MathF.Abs(progress - expected) < 1e-6f, $"Progress {progress}, expected {expected}.");
  }

  [Theory]
  [InlineData(1, 0.625f)]
  [InlineData(3, 0.875f)]
  [InlineData(4, 0.9f)] // more steps than expected: still not done
  public void EstimateProgress_BuildingArea_CountsTheStepsOfTheBuilderItNames(int stage, float expected)
  {
    // Arrange: A finished root and a child built by a builder that expects four steps.
    var map = CompleteMap();
    map.Strings.Add("slow");
    var child = map.Areas[1];
    (child.State, child.Stage, child.Builder) = (EnAreaState.Building, stage, map.Strings.IndexOf("slow"));
    var context = new MapBuildContext(map, CnfLevelGeneration.Default, new LilStats(), 1, DebugThemeCatalog.Shared, name => name == "slow" ? new SlowBuilder() : null);

    // Act: The estimate of another builder, which only asks the one the area names.
    var progress = new PlainBuilder().EstimateProgress(context);

    // Assert: The mean of 1 and the child's share.
    Assert.True(MathF.Abs(progress - expected) < 1e-6f, $"Progress {progress}, expected {expected}.");
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Editor_IsTakenOnce_FromTheSourceOrOwn(bool hasSource)
  {
    // Arrange: A context with or without an editor source.
    var map = CompleteMap();
    var calls = 0;
    var context = new MapBuildContext(map, CnfLevelGeneration.Default, new LilStats(), 1, DebugThemeCatalog.Shared,
      editorSource: hasSource ? () => { calls++; return new LevelMapEditor(map, 1); } : null);

    // Act: Ask for the editor twice.
    var (first, second) = (context.Editor, context.Editor);

    // Assert: One editor over the map; the source was asked once.
    Assert.Same(first, second);
    Assert.Same(map, first.Map);
    Assert.Equal(hasSource ? 1 : 0, calls);
  }

  [Fact]
  public void TestBuilder_ExpandArea_Throws()
  {
    // Act/Assert: It creates no areas, so an area that names it is an error, named in the message.
    var map = CompleteMap();
    var error = Assert.Throws<InvalidOperationException>(() => new MapBuilderTest().ExpandArea(Context(map), map.Areas[1]));
    Assert.Contains("area 2", error.Message);
  }
}
