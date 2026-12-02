using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Meta;

/// <summary>Tests <see cref="LilPortalEndExtensions.FaceSides"/>.</summary>
public sealed class LilPortalEndExtensionsTests
{
  [Fact]
  public void FaceSides_YieldsOneSidePerFaceInRectOrder()
  {
    // Arrange: A 2×3 end in space 4, on side B.
    var end = new LilPortalEnd(4, new LilFaceRect(EnDimension.Y, 2, 1, 5, 2, 3), EnFaceSide.B);

    // Act: Enumerate the face sides.
    var sides = end.FaceSides().ToArray();

    // Assert: One per face, in rect order, carrying the end's space and side.
    var expected = end.Rect.Faces().Select(face => new LilFaceSideRef(4, face, EnFaceSide.B)).ToArray();
    Assert.Equal(6, sides.Length);
    Assert.Equal(expected, sides);
  }

  [Fact]
  public void FaceSides_WithSingleFaceRect_YieldsOneSide()
  {
    // Arrange: A 1×1 end on side A.
    var rect = new LilFaceRect(EnDimension.Z, 0, 3, 3, 1, 1);
    var end = new LilPortalEnd(1, rect, EnFaceSide.A);

    // Act: Enumerate the face sides.
    var sides = end.FaceSides().ToArray();

    // Assert: The single face, on side A.
    Assert.Equal([new LilFaceSideRef(1, rect.Faces().Single(), EnFaceSide.A)], sides);
  }
}
