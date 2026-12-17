using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests of how <see cref="MapTolerances"/> relate to float precision and to each other.</summary>
public sealed class MapTolerancesTests
{
  [Fact]
  public void PositionEpsilon_IsAboveFloatNoise_AndInvisible()
  {
    // Arrange: The largest distance between neighbouring floats inside the coordinate limits.
    var spacing = CoordinateLimits.MaxCoordinate - MathF.BitDecrement(CoordinateLimits.MaxCoordinate);

    // Act/Assert: Rounding once each way stays within it; what it lets through is at most a millimetre.
    Assert.True(MapTolerances.PositionEpsilon >= 2 * spacing, $"Epsilon {MapTolerances.PositionEpsilon}, float spacing {spacing}.");
    Assert.True(MapTolerances.PositionEpsilon <= 0.001f, $"Epsilon {MapTolerances.PositionEpsilon} is visible.");
  }
}
