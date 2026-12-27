using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders;

/// <summary>
/// Tests the registry of map builders and the choice of the root builder.
/// </summary>
public sealed class MapBuilderRegistryTests
{
  [Fact]
  public void All_ContainsPlaceholderAndTestBuildersWithUniqueNames()
  {
    // Act: Read the registered builders.
    var all = MapBuilderRegistry.All;

    // Assert: Both builders are registered and no two builders share a name.
    Assert.True(all.Any(builder => builder is MapBuilderPlaceholder), "The placeholder builder is not registered.");
    Assert.True(all.Any(builder => builder is MapBuilderTest), "The test builder is not registered.");
    Assert.True(all.Select(builder => builder.Name).Distinct().Count() == all.Count, "Two builders share a name.");
    Assert.True(MapBuilderRegistry.Names.SequenceEqual(all.Select(builder => builder.Name)), "Names do not match the builders.");
  }

  [Theory]
  [InlineData("test", typeof(MapBuilderTest))]
  [InlineData("placeholder", typeof(MapBuilderPlaceholder))]
  [InlineData("room.bathroom", typeof(BathroomBuilder))]
  [InlineData("room.toilet", typeof(ToiletBuilder))]
  public void TryGet_WithRegisteredName_FindsBuilder(string name, Type expectedType)
  {
    // Act: Look up the builder.
    var found = MapBuilderRegistry.TryGet(name, out var builder);

    // Assert: Found, of the expected type.
    Assert.True(found, $"Builder '{name}' was not found.");
    Assert.True(builder?.GetType() == expectedType, $"Builder '{name}' is {builder?.GetType().Name}.");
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
  public void RootBuilder_WithoutNamedBuilder_ReturnsDefault()
  {
    // Act: Choose the root builder with none named.
    var builder = MapBuilderRegistry.RootBuilder(CnfMapStart.Default);

    // Assert: The default root builder, which is the placeholder.
    Assert.Same(MapBuilderRegistry.DefaultRoot, builder);
    Assert.True(builder is MapBuilderPlaceholder, $"Default root builder is {builder.GetType().Name}.");
  }

  [Fact]
  public void RootBuilder_WithNamedBuilder_ReturnsIt()
  {
    // Act: Choose the root builder with the test builder named.
    var builder = MapBuilderRegistry.RootBuilder(new CnfMapStart { Builder = "test" });

    // Assert: The named builder.
    Assert.True(builder.Name == "test", $"Root builder is '{builder.Name}'.");
  }
}
