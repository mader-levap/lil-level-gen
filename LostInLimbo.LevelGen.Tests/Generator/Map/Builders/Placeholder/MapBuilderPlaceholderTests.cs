using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the placeholder map builder through the map generator: root step and (stub) expansion.
/// </summary>
public sealed class MapBuilderPlaceholderTests
{
  /// <summary>World seed of these tests.</summary>
  private const long WorldSeed = 5;

  /// <summary>A map generator over <paramref name="world"/> with the placeholder as root and registry lookup.</summary>
  private static MapGenerator NewGenerator(LilWorld world) =>
    new(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = WorldSeed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);

  [Fact]
  public void ExecuteStep_OnEmptyMap_CreatesOutsideRoot()
  {
    // Arrange: Fresh world.
    var world = new LilWorld();

    // Act: Run the root step.
    var result = NewGenerator(world).ExecuteStep();

    // Assert: One space and one planned root area named after the placeholder, tagged outside.
    Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Outcome: {result.Outcome}.");
    var map = world.Map;
    Assert.True(map.Spaces.Count == 1 && !map.Spaces[0].Removed, $"Spaces: {map.Spaces.Count}.");
    Assert.True(map.Areas.Count == 1, $"Areas: {map.Areas.Count}.");
    var area = map.Areas[0];
    Assert.True(area is { Id: 1, ParentId: 0, Depth: 0, SpaceId: 1, State: EnAreaState.Planned, Role: EnAreaRole.Normal },
      $"Area: id {area.Id}, parent {area.ParentId}, depth {area.Depth}, space {area.SpaceId}, {area.State}, {area.Role}.");
    Assert.True(map.Strings[area.Builder] == "placeholder", $"Builder: '{map.Strings[area.Builder]}'.");
    Assert.True(area.Tags.Select(tag => map.Strings[tag]).SequenceEqual(["outside"]),
      $"Tags: {string.Join(", ", area.Tags.Select(tag => map.Strings[tag]))}.");
    Assert.True(area.Bounds == new LilBox(new LilPoint(-3, -6, -1), new LilPoint(10, 10, 6)), $"Bounds: {area.Bounds}.");
  }

  [Fact]
  public void ExecuteStep_OnEmptyMap_OwnsExactlyTheOutsideBox()
  {
    // Arrange: Fresh world; the expected box spans x -3..6, y -6..3, z -1..4.
    var world = new LilWorld();
    var box = new LilBox(new LilPoint(-3, -6, -1), new LilPoint(10, 10, 6));

    // Act: Run the root step.
    NewGenerator(world).ExecuteStep();

    // Assert: Every cell of the box is owned by area 1, and the cells one beyond each face are unowned.
    var space = world.Map.Spaces[0];
    var unowned = box.Cells().Where(cell => space.GetOwner(cell) != 1).ToList();
    Assert.True(unowned.Count == 0, $"{unowned.Count} box cells not owned by area 1, first {unowned.FirstOrDefault()}.");
    var max = new LilPoint(box.Min.X + box.Size.X - 1, box.Min.Y + box.Size.Y - 1, box.Min.Z + box.Size.Z - 1);
    LilPoint[] beyond =
    [
      box.Min with { X = box.Min.X - 1 }, max with { X = max.X + 1 },
      box.Min with { Y = box.Min.Y - 1 }, max with { Y = max.Y + 1 },
      box.Min with { Z = box.Min.Z - 1 }, max with { Z = max.Z + 1 },
    ];
    foreach (var cell in beyond)
      Assert.True(space.GetOwner(cell) == 0, $"Cell {cell} outside the box is owned by {space.GetOwner(cell)}.");
  }

  [Fact]
  public void ExecuteStep_Twice_FinalizesOutsideAndCompletes()
  {
    // Arrange: Fresh world and generator.
    var world = new LilWorld();
    var generator = NewGenerator(world);
    var progress = new List<float> { generator.EstimateProgress() };

    // Act: Run the root step and the expansion, noting progress.
    generator.ExecuteStep();
    progress.Add(generator.EstimateProgress());
    var completeAfterRoot = generator.IsComplete();
    var result = generator.ExecuteStep();
    progress.Add(generator.EstimateProgress());

    // Assert: Not complete after the root; after the expansion the area is finalized and the map complete.
    Assert.False(completeAfterRoot, "Map reported complete right after the root step.");
    Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Outcome: {result.Outcome}.");
    Assert.True(world.Map.Areas[0].State == EnAreaState.Finalized, $"Area state: {world.Map.Areas[0].State}.");
    Assert.True(generator.IsComplete(), "Map not complete after the expansion.");
    Assert.True(world.Stats.Steps == 2, $"Steps: {world.Stats.Steps}.");
    Assert.True(progress[^1] == 1f, $"Final progress: {progress[^1]}.");
    Assert.True(progress.Zip(progress.Skip(1), (before, after) => after >= before).All(rises => rises),
      $"Progress decreased: {string.Join(", ", progress)}.");
  }

  [Fact]
  public void ExecuteStep_WithSameSeed_ProducesIdenticalMaps()
  {
    // Arrange: Two fresh worlds.
    var first = new LilWorld();
    var second = new LilWorld();

    // Act: Run both to completion.
    foreach (var world in new[] { first, second })
    {
      var generator = NewGenerator(world);
      while (!generator.IsComplete()) generator.ExecuteStep();
    }

    // Assert: Identical maps.
    DeepAssert.Equal(first.Map, second.Map);
  }
}
