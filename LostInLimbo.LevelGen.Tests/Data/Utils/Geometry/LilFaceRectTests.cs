using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Utils.Geometry;

/// <summary>
/// Tests <see cref="LilFaceRect"/>: face membership, enumeration order, cells on each side and checks.
/// </summary>
public sealed class LilFaceRectTests
{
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
    Assert.True(rect.Contains(face));
    Assert.Equal(face, rect.GetFace(-3, 5));
  }

  [Fact]
  public void Contains_Face_RejectsOtherAxisOrPlane()
  {
    // Arrange: Wall rect on plane X = 2, U (Y) in [0, 3), V (Z) in [0, 2).
    var rect = new LilFaceRect(EnDimension.X, 2, 0, 0, 3, 2);

    // Assert: Same plane inside is in; other plane, other axis, or past max U/V is out.
    Assert.True(rect.Contains(new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.X)));
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(3, 2, 1), EnDimension.X)));
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.Y)));
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(2, 3, 1), EnDimension.X)));
    Assert.False(rect.Contains(new LilFaceRef(new LilPoint(2, 2, 2), EnDimension.X)));
  }

  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void Faces_AreInCanonicalZYXOrder(EnDimension axis)
  {
    // Arrange: A 3x2 rect at negative in-plane coordinates.
    var rect = new LilFaceRect(axis, 1, -2, -1, 3, 2);

    // Act: Enumerate.
    var faces = rect.Faces().ToList();

    // Assert: Count, every face inside, and the cells sorted by (Z, Y, X).
    Assert.Equal(6, faces.Count);
    Assert.Equal(rect.Count, faces.Count);
    Assert.All(faces, face => Assert.True(rect.Contains(face)));
    var sorted = faces.OrderBy(f => f.Cell.Z).ThenBy(f => f.Cell.Y).ThenBy(f => f.Cell.X).ToList();
    Assert.Equal(sorted, faces);
    Assert.Equal(faces.Count, faces.Distinct().Count());
  }

  [Fact]
  public void Faces_InvalidRect_IsEmpty()
  {
    // Act/Assert: Zero size enumerates nothing.
    Assert.Empty(new LilFaceRect(EnDimension.Z, 0, 0, 0, 0, 3).Faces());
  }

  #endregion

  #region Rect relations and cells

  [Fact]
  public void Contains_And_Intersects_Rect_RequireSamePlane()
  {
    // Arrange: A floor rect, a rect inside it, an overlapping rect, and the same rect one plane up.
    var rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 4, 4);
    var inner = new LilFaceRect(EnDimension.Z, 0, 1, 1, 2, 2);
    var overlap = new LilFaceRect(EnDimension.Z, 0, 3, 3, 2, 2);
    var touching = new LilFaceRect(EnDimension.Z, 0, 4, 0, 2, 2);
    var otherPlane = rect with { Plane = 1 };
    var otherAxis = rect with { Axis = EnDimension.X };

    // Assert: Same-plane relations work; other planes and axes never relate.
    Assert.True(rect.Contains(inner));
    Assert.False(rect.Contains(overlap));
    Assert.True(rect.Intersects(overlap));
    Assert.True(overlap.Intersects(rect));
    Assert.False(rect.Intersects(touching));
    Assert.False(rect.Contains(otherPlane));
    Assert.False(rect.Intersects(otherPlane));
    Assert.False(rect.Intersects(otherAxis));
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
      Assert.True(rect.GetCells(EnFaceSide.A).Contains(face.GetCell(EnFaceSide.A)));
      Assert.True(rect.GetCells(EnFaceSide.B).Contains(face.GetCell(EnFaceSide.B)));
    }
  }

  #endregion

  #region Checks

  [Theory]
  [InlineData(1, 1, true)]
  [InlineData(0, 1, false)]
  [InlineData(1, -2, false)]
  public void IsValid_RequiresPositiveSizes(int sizeU, int sizeV, bool expected)
  {
    // Act/Assert: Both sizes must be positive.
    Assert.Equal(expected, new LilFaceRect(EnDimension.X, 0, 0, 0, sizeU, sizeV).IsValid);
  }

  [Fact]
  public void IsWithinLimits_AtExactEdges_IsTrue()
  {
    // Assert: Plane +-M and the full in-plane cell range are allowed.
    Assert.True(new LilFaceRect(EnDimension.X, M, -M, -M, 2 * M, 2 * M).IsWithinLimits);
    Assert.True(new LilFaceRect(EnDimension.Z, -M, -M, -M, 1, 1).IsWithinLimits);
  }

  [Fact]
  public void IsWithinLimits_PastAnEdge_IsFalse()
  {
    // Assert: Plane past M, in-plane past M, below -M, invalid size, undefined axis, or overflow.
    Assert.False(new LilFaceRect(EnDimension.X, M + 1, 0, 0, 1, 1).IsWithinLimits);
    Assert.False(new LilFaceRect(EnDimension.X, 0, M - 1, 0, 2, 1).IsWithinLimits);
    Assert.False(new LilFaceRect(EnDimension.X, 0, 0, -M - 1, 1, 1).IsWithinLimits);
    Assert.False(new LilFaceRect(EnDimension.X, 0, 0, 0, 0, 1).IsWithinLimits);
    Assert.False(new LilFaceRect((EnDimension)5, 0, 0, 0, 1, 1).IsWithinLimits);
    Assert.False(new LilFaceRect(EnDimension.Y, 0, int.MaxValue, 0, int.MaxValue, 1).IsWithinLimits);
  }

  #endregion
}
