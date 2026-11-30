using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="FaceAddressing"/>: U/V axes, plane coordinates, sides and mounts.
/// </summary>
public sealed class FaceAddressingTests
{
  #region Axes

  [Theory]
  [InlineData(EnDimension.X, EnDimension.Y, EnDimension.Z)]
  [InlineData(EnDimension.Y, EnDimension.X, EnDimension.Z)]
  [InlineData(EnDimension.Z, EnDimension.X, EnDimension.Y)]
  public void GetU_GetV_FollowFixedTable(EnDimension normal, EnDimension u, EnDimension v)
  {
    // Act/Assert: The documented in-plane axes.
    Assert.Equal(u, FaceAddressing.GetU(normal));
    Assert.Equal(v, FaceAddressing.GetV(normal));
  }

  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void ToPoint_FromPoint_RoundTripAndMatchAxes(EnDimension normal)
  {
    // Act: Compose a point from plane coordinates and split it again.
    var point = FaceAddressing.ToPoint(normal, -7, 3, -2);
    var (plane, u, v) = FaceAddressing.FromPoint(normal, point);

    // Assert: Round trip, and each value sits on its axis.
    Assert.Equal((-7, 3, -2), (plane, u, v));
    Assert.Equal(-7, point.Get(normal));
    Assert.Equal(3, point.Get(FaceAddressing.GetU(normal)));
    Assert.Equal(-2, point.Get(FaceAddressing.GetV(normal)));
  }

  [Fact]
  public void AxisHelpers_UndefinedNormal_Throw()
  {
    // Act/Assert: Every helper rejects an undefined axis.
    var undefined = (EnDimension)9;
    Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.GetU(undefined));
    Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.GetV(undefined));
    Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.ToPoint(undefined, 0, 0, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.FromPoint(undefined, default));
  }

  [Fact]
  public void Opposite_SwapsSides()
  {
    // Assert: A and B swap; undefined throws.
    Assert.Equal(EnFaceSide.B, FaceAddressing.Opposite(EnFaceSide.A));
    Assert.Equal(EnFaceSide.A, FaceAddressing.Opposite(EnFaceSide.B));
    Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.Opposite((EnFaceSide)2));
  }

  [Fact]
  public void ExtensionSyntax_MatchesStaticCalls()
  {
    // Act/Assert: GetU, GetV and Opposite read as members of their enums.
    Assert.Equal(EnFaceSide.B, EnFaceSide.A.Opposite());
    Assert.Equal(EnDimension.Y, EnDimension.X.GetU());
    Assert.Equal(EnDimension.Y, EnDimension.Z.GetV());
  }

  #endregion

  #region Mounts

  [Theory]
  [InlineData(EnMount.Floor, 0, 0, 0, EnDimension.Z, EnFaceSide.B)]
  [InlineData(EnMount.Ceiling, 0, 0, 1, EnDimension.Z, EnFaceSide.A)]
  [InlineData(EnMount.XMinus, 0, 0, 0, EnDimension.X, EnFaceSide.B)]
  [InlineData(EnMount.XPlus, 1, 0, 0, EnDimension.X, EnFaceSide.A)]
  [InlineData(EnMount.YMinus, 0, 0, 0, EnDimension.Y, EnFaceSide.B)]
  [InlineData(EnMount.YPlus, 0, 1, 0, EnDimension.Y, EnFaceSide.A)]
  public void FaceOf_FollowsOwnershipTable(EnMount mount, int dx, int dy, int dz, EnDimension axis, EnFaceSide side)
  {
    // Arrange: A cell at negative coordinates.
    var cell = new LilPoint(-3, -1, -5);

    // Act: Find the mounted face.
    var (face, faceSide) = FaceAddressing.FaceOf(cell, mount);

    // Assert: Owner offset, axis and the side facing the cell; that side's cell is the cell itself.
    Assert.Equal(new LilFaceRef(new LilPoint(cell.X + dx, cell.Y + dy, cell.Z + dz), axis), face);
    Assert.Equal(side, faceSide);
    Assert.Equal(cell, face.GetCell(faceSide));
  }

  [Theory]
  [InlineData(EnMount.Floor)]
  [InlineData(EnMount.Ceiling)]
  [InlineData(EnMount.XMinus)]
  [InlineData(EnMount.XPlus)]
  [InlineData(EnMount.YMinus)]
  [InlineData(EnMount.YPlus)]
  public void MountOf_IsInverseOfFaceOf(EnMount mount)
  {
    // Arrange: Cells at negative and positive coordinates.
    foreach (var cell in new[] { new LilPoint(-16, -1, -4), new LilPoint(15, 0, 3) })
    {
      // Act: Round trip through the face.
      var (face, side) = FaceAddressing.FaceOf(cell, mount);
      var result = FaceAddressing.MountOf(face, side);

      // Assert: Same cell and mount.
      Assert.Equal((cell, mount), result);
    }
  }

  [Theory]
  [InlineData(EnMount.XPlus, EnMount.XMinus, 1, 0, 0)]
  [InlineData(EnMount.YPlus, EnMount.YMinus, 0, 1, 0)]
  [InlineData(EnMount.Ceiling, EnMount.Floor, 0, 0, 1)]
  public void PlusFaceOfCell_IsMinusFaceOfNextCell(EnMount plus, EnMount minus, int dx, int dy, int dz)
  {
    // Arrange: A cell and its plus neighbour.
    var cell = new LilPoint(-1, -1, -1);
    var next = new LilPoint(cell.X + dx, cell.Y + dy, cell.Z + dz);

    // Act: Address the shared face from both cells.
    var (faceA, sideA) = FaceAddressing.FaceOf(cell, plus);
    var (faceB, sideB) = FaceAddressing.FaceOf(next, minus);

    // Assert: Same face, opposite sides.
    Assert.Equal(faceA, faceB);
    Assert.Equal(FaceAddressing.Opposite(sideA), sideB);
  }

  [Fact]
  public void FaceOf_NoneOrUndefined_ThrowsNamingMount()
  {
    // Act/Assert: None names no face.
    Assert.Equal("mount", Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.FaceOf(default, EnMount.None)).ParamName);
    Assert.Equal("mount", Assert.Throws<ArgumentOutOfRangeException>(() => FaceAddressing.FaceOf(default, (EnMount)42)).ParamName);
  }

  #endregion
}
