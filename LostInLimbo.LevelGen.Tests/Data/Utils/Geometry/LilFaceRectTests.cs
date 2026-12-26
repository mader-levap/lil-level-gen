using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="LilFaceRect"/>: face membership, cells on each side and checks.
/// </summary>
public sealed class LilFaceRectTests
{
  /// <summary>Short name of the coordinate limit.</summary>
  private const int M = CoordinateLimits.MaxCoordinate;

  #region Faces

  [Fact]
  public void FromFace_ContainsOnlyThatFace()
  {
    // Arrange: A face on a Y plane at negative coordinates.
    var face = new LilFaceRef(new LilPoint(-3, -2, 5), EnDimension.Y);

    // Act: Make its rect.
    var rect = LilFaceRect.FromFace(face);

    // Assert: Plane, U = X, V = Z, size 1x1.
    Assert.Equal(new LilFaceRect(EnDimension.Y, -2, -3, 5, 1, 1), rect);
    Assert.True(rect.Contains(face), $"{rect} should contain {face}.");
    Assert.Equal(face, rect.GetFace(-3, 5));
  }

  [Fact]
  public void Contains_Face_RejectsOtherAxisOrPlane()
  {
    // Arrange: Wall rect on plane X = 2, U (Y) in [0, 3), V (Z) in [0, 2).
    var rect = new LilFaceRect(EnDimension.X, 2, 0, 0, 3, 2);

    // Act/Assert: Same plane inside is in; other plane, other axis, or past max U/V is out.
    Assert.True(rect.Contains(new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.X)), "Face inside the rect should be contained.");
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(3, 2, 1), EnDimension.X)), "Face on another plane should not be contained.");
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.Y)), "Face on another axis should not be contained.");
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(2, 3, 1), EnDimension.X)), "Face at max U should not be contained.");
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(2, 2, 2), EnDimension.X)), "Face at max V should not be contained.");
  }

  #endregion

  #region Rect relations and cells

  [Fact]
  public void Contains_And_Intersects_Rect_RequireSamePlane()
  {
    // Arrange: A floor rect, a rect inside it, an overlapping one, a touching one, and the same rect one plane up
    // and on another axis.
    var rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4);
    var inner = new LilFaceRect(EnDimension.Z, 0, 1, 1, 2, 2);
    var overlap = new LilFaceRect(EnDimension.Z, 0, 3, 3, 2, 2);
    var touching = new LilFaceRect(EnDimension.Z, 0, 4, 0, 2, 2);
    var otherPlane = rect with { Plane = 1 };
    var otherAxis = rect with { Axis = EnDimension.X };

    // Act/Assert: Same-plane relations work; other planes and axes never relate.
    Assert.True(rect.Contains(inner), $"{rect} should contain {inner}.");
    Assert.False(rect.Contains(overlap), $"{rect} should not contain the overlapping {overlap}.");
    Assert.True(rect.Intersects(overlap), $"{rect} should intersect {overlap}.");
    Assert.True(overlap.Intersects(rect), $"{overlap} should intersect {rect}.");
    Assert.False(rect.Intersects(touching), $"{rect} should not intersect the merely touching {touching}.");
    Assert.False(rect.Contains(otherPlane), "A rect on another plane should not be contained.");
    Assert.False(rect.Intersects(otherPlane), "A rect on another plane should not intersect.");
    Assert.False(rect.Intersects(otherAxis), "A rect on another axis should not intersect.");
  }

  [Fact]
  public void Contains_Rect_SharingAllEdges_IsTrue()
  {
    // Arrange: A rect at negative coordinates.
    var rect = new LilFaceRect(EnDimension.Z, 0, -2, -3, 4, 5);

    // Act/Assert: Edges belong to the rect, so it contains itself.
    Assert.True(rect.Contains(rect), $"{rect} should contain itself.");
  }

  [Theory]
  [InlineData(-1, 0, 4, 4)]
  [InlineData(0, -1, 4, 4)]
  [InlineData(0, 0, 5, 4)]
  [InlineData(0, 0, 4, 5)]
  public void Contains_Rect_PastOneEdge_IsFalse(int minU, int minV, int sizeU, int sizeV)
  {
    // Arrange: A 4x4 rect and one that reaches one face past one of its edges.
    var rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4);
    var other = new LilFaceRect(EnDimension.Z, 0, minU, minV, sizeU, sizeV);

    // Act/Assert: One face outside is enough.
    Assert.False(rect.Contains(other), $"{rect} should not contain {other}.");
  }

  [Theory]
  [InlineData(4, 0)]
  [InlineData(-2, 0)]
  [InlineData(0, 4)]
  [InlineData(0, -2)]
  public void Intersects_RectTouchingAnEdge_IsFalse(int minU, int minV)
  {
    // Arrange: A 4x4 rect and a 2x2 one that touches one of its edges from outside.
    var rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4);
    var touching = new LilFaceRect(EnDimension.Z, 0, minU, minV, 2, 2);

    // Act/Assert: They share an edge, but no face.
    Assert.False(rect.Intersects(touching), $"{rect} should not intersect the touching {touching}.");
  }

  [Fact]
  public void Count_WithHugeSizes_DoesNotOverflow()
  {
    // Act/Assert: The product is computed in long.
    Assert.Equal(20_000_000_000L, new LilFaceRect(EnDimension.X, 0, 0, 0, 100_000, 200_000).Count);
  }

  [Fact]
  public void GetCells_WithUndefinedSide_Throws()
  {
    // Act/Assert: Only sides A and B exist.
    Assert.Throws<ArgumentOutOfRangeException>("side", () => new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1).GetCells((EnFaceSide)7));
  }

  [Fact]
  public void GetCells_ReturnsOneCellThickBoxOnEachSide()
  {
    // Arrange: Wall on plane Y = 0, U (X) in [-1, 2), V (Z) in [0, 2).
    var rect = new LilFaceRect(EnDimension.Y, 0, -1, 0, 3, 2);

    // Act: Cells on both sides.
    var a = rect.GetCells(EnFaceSide.A);
    var b = rect.GetCells(EnFaceSide.B);

    // Assert: A at Y = -1, B at Y = 0, each one cell thick.
    Assert.Equal(new LilBox(new LilPoint(-1, -1, 0), new LilPoint(3, 1, 2)), a);
    Assert.Equal(new LilBox(new LilPoint(-1, 0, 0), new LilPoint(3, 1, 2)), b);
  }

  [Fact]
  public void GetCells_MatchFaceRefSides()
  {
    // Arrange: A floor rect.
    var rect = new LilFaceRect(EnDimension.Z, -4, 2, 3, 2, 2);

    // Act/Assert: Every face's side cells lie in the side boxes.
    foreach (var face in rect.Faces())
    {
      Assert.True(rect.GetCells(EnFaceSide.A).Contains(face.GetCell(EnFaceSide.A)), $"Side A cell of {face} lies outside the side A box.");
      Assert.True(rect.GetCells(EnFaceSide.B).Contains(face.GetCell(EnFaceSide.B)), $"Side B cell of {face} lies outside the side B box.");
    }
  }

  #endregion

  #region Checks

  [Theory]
  [InlineData(1, 1, true)]
  [InlineData(0, 1, false)]
  [InlineData(1, 0, false)]
  [InlineData(1, -2, false)]
  public void IsValid_RequiresPositiveSizes(int sizeU, int sizeV, bool expected)
  {
    // Act/Assert: Both sizes must be positive.
    Assert.Equal(expected, new LilFaceRect(EnDimension.X, 0, 0, 0, sizeU, sizeV).IsValid);
  }

  [Fact]
  public void IsWithinLimits_AtExactEdges_IsTrue()
  {
    // Act/Assert: Plane ±M and the full in-plane cell range are allowed.
    Assert.True(new LilFaceRect(EnDimension.X, M, -M, -M, 2 * M, 2 * M).IsWithinLimits, "Rect spanning the full range on plane +M should be within limits.");
    Assert.True(new LilFaceRect(EnDimension.Z, -M, -M, -M, 1, 1).IsWithinLimits, "One-face rect at -M should be within limits.");
  }

  [Fact]
  public void IsWithinLimits_PastAnEdge_IsFalse()
  {
    // Act/Assert: Plane past M, in-plane past M, below -M, invalid size, undefined axis, or overflow.
    Assert.False(new LilFaceRect(EnDimension.X, M + 1, 0, 0, 1, 1).IsWithinLimits, "Plane past M should be out of limits.");
    Assert.False(new LilFaceRect(EnDimension.X, 0, M - 1, 0, 2, 1).IsWithinLimits, "In-plane range past M should be out of limits.");
    Assert.False(new LilFaceRect(EnDimension.X, 0, 0, -M - 1, 1, 1).IsWithinLimits, "In-plane minimum below -M should be out of limits.");
    Assert.False(new LilFaceRect(EnDimension.X, 0, 0, 0, 0, 1).IsWithinLimits, "Zero size should be out of limits.");
    Assert.False(new LilFaceRect((EnDimension)5, 0, 0, 0, 1, 1).IsWithinLimits, "Undefined axis should be out of limits.");
    Assert.False(new LilFaceRect(EnDimension.Y, 0, int.MaxValue, 0, int.MaxValue, 1).IsWithinLimits, "Overflowing in-plane range should be out of limits.");
  }

  #endregion
}
