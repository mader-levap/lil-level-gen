using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="CoordinateLimits"/>: cell, plane and position ranges at their exact edges.
/// </summary>
public sealed class CoordinateLimitsTests
{
  /// <summary>Short name of the coordinate limit.</summary>
  private const int M = CoordinateLimits.MaxCoordinate;

  [Fact]
  public void MaxCoordinate_Is8192()
  {
    // Act/Assert: The documented limit, 2^13.
    Assert.Equal(8192, M);
    Assert.Equal(-M, CoordinateLimits.MinCell);
    Assert.Equal(M - 1, CoordinateLimits.MaxCell);
  }

  [Theory]
  [InlineData(-M, true)]
  [InlineData(M - 1, true)]
  [InlineData(0, true)]
  [InlineData(-M - 1, false)]
  [InlineData(M, false)]
  public void IsCellInLimits_ChecksEveryAxisAtEdges(int coordinate, bool expected)
  {
    // Act/Assert: The same edge holds on each axis separately.
    Assert.Equal(expected, CoordinateLimits.IsCellInLimits(new LilPoint(coordinate, 0, 0)));
    Assert.Equal(expected, CoordinateLimits.IsCellInLimits(new LilPoint(0, coordinate, 0)));
    Assert.Equal(expected, CoordinateLimits.IsCellInLimits(new LilPoint(0, 0, coordinate)));
  }

  [Theory]
  [InlineData(-M, true)]
  [InlineData(M, true)]
  [InlineData(-M - 1, false)]
  [InlineData(M + 1, false)]
  public void IsPlaneInLimits_AllowsMaxEdgePlane(int plane, bool expected)
  {
    // Act/Assert: Planes reach one further than cells, to hold the outermost max-edge faces.
    Assert.Equal(expected, CoordinateLimits.IsPlaneInLimits(plane));
  }

  [Theory]
  [InlineData(-M, true)]
  [InlineData(M, true)]
  [InlineData(0.5f, true)]
  [InlineData(M + 0.01f, false)]
  [InlineData(-M - 0.01f, false)]
  [InlineData(float.NaN, false)]
  [InlineData(float.PositiveInfinity, false)]
  [InlineData(float.NegativeInfinity, false)]
  public void IsPositionInLimits_UsesClosedRangeAndRejectsNonFinite(float component, bool expected)
  {
    // Act/Assert: The same rule holds on each axis separately.
    Assert.Equal(expected, CoordinateLimits.IsPositionInLimits(new Vector3(component, 0, 0)));
    Assert.Equal(expected, CoordinateLimits.IsPositionInLimits(new Vector3(0, component, 0)));
    Assert.Equal(expected, CoordinateLimits.IsPositionInLimits(new Vector3(0, 0, component)));
  }
}
