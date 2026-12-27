using System.Numerics;
using LostInLimbo.LevelGen.Pictures.TopDown;

namespace LostInLimbo.LevelGen.Tests.Pictures.TopDown;

/// <summary>Tests of <see cref="TopDownView"/>.</summary>
public sealed class TopDownViewTests
{
  [Fact]
  public void Project_PutsYToTheRightAndXDown_WhateverTheHeight()
  {
    // Arrange: 10 pixels per meter, the scene's origin at (100, 50).
    var view = new TopDownView(10, new Vector2(100, 50));

    // Act/Assert: Height doesn't move anything; only tops are seen.
    Assert.Equal(new Vector2(120, 80), view.Project(new Vector3(3, 2, 0)));
    Assert.Equal(new Vector2(120, 80), view.Project(new Vector3(3, 2, 7)));
    Assert.Equal([2], view.VisibleAxes.ToArray());
  }
}
