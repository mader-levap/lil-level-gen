using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Meta;

/// <summary>Tests <see cref="LilFaceRectExtensions.Faces"/>: enumeration order and invalid rects.</summary>
public sealed class LilFaceRectExtensionsTests
{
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
    Assert.All(faces, face => Assert.True(rect.Contains(face), $"Face {face} lies outside {rect}."));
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
}
