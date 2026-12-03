using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders;

/// <summary>
/// Tests the registry of map builders and the choice of the root builder.
/// </summary>
public sealed class MapBuilderRegistryTests
{
  [Fact]
  public void All_ContainsTestBuilderWithUniqueNames()
  {
    // Act: Read the registered builders.
    var all = MapBuilderRegistry.All;

    // Assert: The test builder is registered and no two builders share a name.
    Assert.True(all.Any(builder => builder is MapBuilderTest), "The test builder is not registered.");
    Assert.True(all.Select(builder => builder.Name).Distinct().Count() == all.Count, "Two builders share a name.");
    Assert.True(MapBuilderRegistry.Names.SequenceEqual(all.Select(builder => builder.Name)), "Names do not match the builders.");
  }

  [Fact]
  public void TryGet_WithRegisteredName_FindsBuilder()
  {
    // Act: Look up the test builder.
    var found = MapBuilderRegistry.TryGet("test", out var builder);

    // Assert: Found.
    Assert.True(found, "The test builder was not found.");
    Assert.IsType<MapBuilderTest>(builder);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("nope")]
  public void TryGet_WithUnknownName_FindsNothing(string? name)
  {
    // Act: Look up a name that is not registered.
    var found = MapBuilderRegistry.TryGet(name, out var builder);

    // Assert: Nothing found.
    Assert.False(found, $"Name '{name}' was found.");
    Assert.Null(builder);
  }

  [Fact]
  public void RootBuilder_WithoutForcedBuilder_ReturnsDefault()
  {
    // Act: Choose the root builder with nothing forced.
    var builder = MapBuilderRegistry.RootBuilder(CnfMapDebug.Default);

    // Assert: The default root builder.
    Assert.Same(MapBuilderRegistry.DefaultRoot, builder);
  }

  [Fact]
  public void RootBuilder_WithForcedBuilder_ReturnsIt()
  {
    // Act: Choose the root builder with the test builder forced.
    var builder = MapBuilderRegistry.RootBuilder(new CnfMapDebug { ForcedBuilder = "test" });

    // Assert: The forced builder.
    Assert.True(builder.Name == "test", $"Root builder is '{builder.Name}'.");
  }
}
