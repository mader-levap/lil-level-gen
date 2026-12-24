using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="LilFaceRef"/>: cells on each side, plane and coordinate limits.
/// </summary>
public sealed class LilFaceRefTests
{
  /// <summary>Short name of the coordinate limit.</summary>
  private const int M = CoordinateLimits.MaxCoordinate;

  [Theory]
  [InlineData(EnDimension.X, -6, 2, -3)]
  [InlineData(EnDimension.Y, -5, 1, -3)]
  [InlineData(EnDimension.Z, -5, 2, -4)]
  public void GetCell_SideAIsMinusNeighbor_SideBIsOwner(EnDimension axis, int ax, int ay, int az)
  {
    // Arrange: Face owned by a cell with negative coordinates.
    var cell = new LilPoint(-5, 2, -3);
    var face = new LilFaceRef(cell, axis);

    // Act: Read both sides.
    var a = face.GetCell(EnFaceSide.A);
    var b = face.GetCell(EnFaceSide.B);

    // Assert: A is one step back along the axis, B is the owner.
    Assert.Equal(new LilPoint(ax, ay, az), a);
    Assert.Equal(cell, b);
  }

  [Fact]
  public void GetCell_UndefinedSide_ThrowsArgumentOutOfRangeException()
  {
    // Act/Assert: The side is validated.
    var face = new LilFaceRef(default, EnDimension.X);
    Assert.Throws<ArgumentOutOfRangeException>("side", () => face.GetCell((EnFaceSide)7));
  }

  [Theory]
  [InlineData(EnDimension.X, 4)]
  [InlineData(EnDimension.Y, -5)]
  [InlineData(EnDimension.Z, 6)]
  public void Plane_IsOwnerCoordinateAlongAxis(EnDimension axis, int expected)
  {
    // Act/Assert: The plane is the owning cell's coordinate on the face axis.
    Assert.Equal(expected, new LilFaceRef(new LilPoint(4, -5, 6), axis).Plane);
  }

  [Fact]
  public void IsWithinLimits_PlaneMaxCoordinate_IsTrue()
  {
    // Act/Assert: The max-edge face of the outermost cell is valid on every axis.
    Assert.True(new LilFaceRef(new LilPoint(M, M - 1, M - 1), EnDimension.X).IsWithinLimits, "Max-edge X face of the outermost cell should be within limits.");
    Assert.True(new LilFaceRef(new LilPoint(M - 1, M, M - 1), EnDimension.Y).IsWithinLimits, "Max-edge Y face of the outermost cell should be within limits.");
    Assert.True(new LilFaceRef(new LilPoint(-M, -M, M), EnDimension.Z).IsWithinLimits, "Max-edge Z face of the outermost cell should be within limits.");
  }

  [Fact]
  public void IsWithinLimits_OtherAxisAtMaxCoordinate_IsFalse()
  {
    // Act/Assert: Only the plane axis may reach MaxCoordinate.
    Assert.False(new LilFaceRef(new LilPoint(0, M, 0), EnDimension.X).IsWithinLimits, "Y = M on an X face should be out of limits.");
    Assert.False(new LilFaceRef(new LilPoint(0, 0, M), EnDimension.Y).IsWithinLimits, "Z = M on a Y face should be out of limits.");
    Assert.False(new LilFaceRef(new LilPoint(M, 0, 0), EnDimension.Z).IsWithinLimits, "X = M on a Z face should be out of limits.");
  }

  [Fact]
  public void IsWithinLimits_PastPlaneOrUndefinedAxis_IsFalse()
  {
    // Act/Assert: Plane M + 1, plane -M - 1 and an undefined axis are all rejected.
    Assert.False(new LilFaceRef(new LilPoint(M + 1, 0, 0), EnDimension.X).IsWithinLimits, "Plane M + 1 should be out of limits.");
    Assert.False(new LilFaceRef(new LilPoint(0, 0, -M - 1), EnDimension.Z).IsWithinLimits, "Plane -M - 1 should be out of limits.");
    Assert.False(new LilFaceRef(default, (EnDimension)9).IsWithinLimits, "Undefined axis should be out of limits.");
  }
}
