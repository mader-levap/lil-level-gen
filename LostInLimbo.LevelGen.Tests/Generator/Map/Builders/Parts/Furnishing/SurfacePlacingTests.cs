using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="SurfacePlacing"/>.</summary>
public sealed class SurfacePlacingTests
{
  /// <summary>An item type with a box around its pivot.</summary>
  private static LilEntityType TypeOf(Vector3 size, EnRestFaces faces) =>
    new() { BoxMin = new Vector3(-size.X / 2, -size.Y / 2, 0), BoxMax = new Vector3(size.X / 2, size.Y / 2, size.Z), RestFaces = faces };

  [Fact]
  public void FittingFaces_ByHeadroom_BooksLieThenStand_VaseNeedsItsHeight()
  {
    // Arrange: A book, 0.18 x 0.25 x 0.04 m, that may also stand on its spine side, and a vase that only stands upright.
    var (book, vase) = (TypeOf(new(0.25f, 0.18f, 0.04f), EnRestFaces.Bottom | EnRestFaces.XMinus), TypeOf(new(0.2f, 0.2f, 0.45f), EnRestFaces.Bottom));

    // Act/Assert: The book lies in 0.1 m and also stands in 0.3 m; nothing fits in 0.03 m; the vase needs its 0.45 m; within
    // PositionEpsilon counts as fitting.
    Assert.Equal([EnRestFaces.Bottom], SurfacePlacing.FittingFaces(book, 0.1f));
    Assert.Equal([EnRestFaces.Bottom, EnRestFaces.XMinus], SurfacePlacing.FittingFaces(book, 0.3f));
    Assert.Empty(SurfacePlacing.FittingFaces(book, 0.03f));
    Assert.Empty(SurfacePlacing.FittingFaces(vase, 0.4f));
    Assert.Equal([EnRestFaces.Bottom], SurfacePlacing.FittingFaces(vase, 0.45f - MapTolerances.PositionEpsilon / 2));
  }

  [Fact]
  public void SurfaceAnchor_IsTheCellOfThePosition_ClampedIntoTheFootprint()
  {
    // Arrange: A support covering cells (2..3, 5, 0..1).
    var cells = new LilBox(new LilPoint(2, 5, 0), new LilPoint(2, 1, 2));

    // Act/Assert: Inside, the cell holding the position; on the top plane Z = 2 or the far side X = 4, the last cell.
    Assert.True(SurfacePlacing.SurfaceAnchor(new Vector3(3.4f, 5.5f, 0.75f), cells) == new LilPoint(3, 5, 0), "Inside.");
    Assert.True(SurfacePlacing.SurfaceAnchor(new Vector3(2.5f, 5.5f, 2f), cells) == new LilPoint(2, 5, 1), "On the top plane.");
    Assert.True(SurfacePlacing.SurfaceAnchor(new Vector3(4f, 6f, 1.2f), cells) == new LilPoint(3, 5, 1), "On the far planes.");
  }
}
