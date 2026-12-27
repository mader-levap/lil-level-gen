using System.Numerics;
using LostInLimbo.LevelGen.Pictures.TopDown;

namespace LostInLimbo.LevelGen.Tests.Pictures.TopDown;

/// <summary>Tests of <see cref="TopDownShapes"/>.</summary>
public sealed class TopDownShapesTests
{
  /// <summary>Greatest difference between lengths that count as the same, meters.</summary>
  private const float Tolerance = 0.001f;

  /// <summary>Whether a point is one of a shape's.</summary>
  private static bool Has(IReadOnlyList<Vector2> shape, float x, float y) => shape.Any(point => Vector2.Distance(point, new Vector2(x, y)) < Tolerance);

  [Fact]
  public void Parse_WithTwoShapes_KeepsTheirOrder()
  {
    // Act: Two sharp rectangles, with spaces and line breaks as they come.
    var shapes = TopDownShapes.Parse(" rect -0.2 -0.35 0.2 -0.2 ;\n rect  0 0 1 2");

    // Assert: Their four corners each.
    Assert.Equal(2, shapes.Count);
    Assert.All(shapes, shape => Assert.Equal(4, shape.Count));
    Assert.True(Has(shapes[0], -0.2f, -0.35f) && Has(shapes[0], 0.2f, -0.35f) && Has(shapes[0], 0.2f, -0.2f) && Has(shapes[0], -0.2f, -0.2f));
    Assert.True(Has(shapes[1], 0, 0) && Has(shapes[1], 1, 0) && Has(shapes[1], 1, 2) && Has(shapes[1], 0, 2));
  }

  [Theory]
  [InlineData("rect 0 0 2 3 r0.5", 0.5f, 0.5f)]
  [InlineData("rect 0 0 2 3 r0/1", 0, 1)]
  [InlineData("rect 0 0 2 3 r1/0.25", 1, 0.25f)]
  public void Parse_WithRounding_RoundsBackAndFront(string text, float back, float front)
  {
    // Act: Read it.
    var shape = Assert.Single(TopDownShapes.Parse(text));

    // Assert: Each corner starts and ends a radius away from the sharp one, on both sides, and nothing leaves the rectangle.
    foreach (var (x, inward) in new[] { (0f, 1f), (2f, -1f) })
    {
      Assert.True(Has(shape, x, back) && Has(shape, x + inward * back, 0), $"The back corner at {x} isn't rounded by {back}.");
      Assert.True(Has(shape, x, 3 - front) && Has(shape, x + inward * front, 3), $"The front corner at {x} isn't rounded by {front}.");
      Assert.Equal(back == 0, Has(shape, x, 0));
      Assert.Equal(front == 0, Has(shape, x, 3));
    }
    Assert.True(shape.All(point => point.X is > -Tolerance and < 2 + Tolerance && point.Y is > -Tolerance and < 3 + Tolerance), "It leaves its rectangle.");

    // Assert: The points go around once, always turning the same way.
    for (var index = 0; index < shape.Count; index++)
    {
      var (a, b, c) = (shape[index], shape[(index + 1) % shape.Count], shape[(index + 2) % shape.Count]);
      Assert.True((b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X) > -Tolerance, $"It bends inward at point {index + 1}.");
    }
  }

  [Fact]
  public void Parse_WithEllipse_FillsItsRectangle()
  {
    // Act: Read one 2 m wide and 4 m deep.
    var shape = Assert.Single(TopDownShapes.Parse("ellipse 1 1 3 5"));

    // Assert: All points lie on it, and it touches all four sides.
    Assert.True(shape.All(point => MathF.Abs(MathF.Pow(point.X - 2, 2) + MathF.Pow((point.Y - 3) / 2, 2) - 1) < Tolerance), "A point isn't on the ellipse.");
    Assert.True(Has(shape, 1, 3) && Has(shape, 3, 3) && Has(shape, 2, 1) && Has(shape, 2, 5), "It doesn't touch the sides.");
  }

  [Theory]
  [InlineData("", "empty")]
  [InlineData("rect 0 0 1 1;", "empty")]
  [InlineData("circle 0 0 1 1", "'rect' or 'ellipse'")]
  [InlineData("rect 0 0 1", "four coordinates")]
  [InlineData("rect 0 0 1 1 r0.1 r0.1", "four coordinates")]
  [InlineData("ellipse 0 0 1 1 r0.1", "four coordinates")]
  [InlineData("rect 0 0 1 x", "'x' is not a number")]
  [InlineData("rect 0 0 1 0,5", "'0,5' is not a number")]
  [InlineData("rect 0 0 1 NaN", "'NaN' is not a number")]
  [InlineData("rect 1 0 1 1", "minimum")]
  [InlineData("ellipse 0 1 1 0", "minimum")]
  [InlineData("rect 0 0 1 1 0.1", "a rounding is written")]
  [InlineData("rect 0 0 1 1 r0.1/0.1/0.1", "a rounding is written")]
  [InlineData("rect 0 0 1 1 r-0.1", "negative")]
  [InlineData("rect 0 0 1 2 r0.6", "rounder")]
  [InlineData("rect 0 0 2 1 r0.4/0.7", "rounder")]
  public void Parse_WithWrongText_SaysWhatIsWrong(string text, string problem)
  {
    // Act/Assert: The message names the problem.
    var exception = Assert.Throws<FormatException>(() => TopDownShapes.Parse(text));
    Assert.Contains(problem, exception.Message);
  }
}
