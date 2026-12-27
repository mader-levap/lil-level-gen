using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Isometric;

namespace LostInLimbo.LevelGen.Tests.Pictures.Isometric;

/// <summary>Tests of <see cref="IsometricView"/>.</summary>
public sealed class IsometricViewTests
{
  [Theory]
  [InlineData(1, 0, 0, 91.34f, 55)]
  [InlineData(0, 1, 0, 108.66f, 55)]
  [InlineData(0, 0, 1, 100, 40)]
  [InlineData(1, 1, 1, 100, 50)]
  public void Project_PutsXToTheLeft_YToTheRight_AndZUp(float x, float y, float z, float right, float down)
  {
    // Act: 10 pixels per meter, the scene's origin at (100, 50).
    var view = new IsometricView(10, new Vector2(100, 50));
    var point = view.Project(new Vector3(x, y, z));

    // Assert: The place on the page; tops and both sides toward plus are seen.
    Assert.True(Vector2.Distance(point, new Vector2(right, down)) < 0.01f, $"{point}.");
    Assert.Equal([0, 1, 2], view.VisibleAxes.ToArray().Order());
  }
}
