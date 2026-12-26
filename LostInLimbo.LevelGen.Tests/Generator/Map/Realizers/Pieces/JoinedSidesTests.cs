using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="JoinedSides"/>: which sides of an opening are joined to a neighbor.</summary>
public sealed class JoinedSidesTests
{
  /// <summary>Windows 1, 2 and 3 side by side along U, joined by links between the given ids.</summary>
  private static LilMap Row(params (int A, int B)[] links)
  {
    var map = new LilMap();
    for (var id = 1; id <= 3; id++)
      map.Openings.Add(new LilOpening { Id = id, SpaceId = 1, Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.Y, 0, id, 0, 1, 1) });
    foreach (var (a, b) in links)
    {
      map.ObjectLinks.Add(new LilObjectLink
      {
        Id = map.ObjectLinks.Count + 1, Kind = EnObjectLinkKind.Joined,
        A = new LilMapObjectRef(EnMapObjectKind.Opening, a), B = new LilMapObjectRef(EnMapObjectKind.Opening, b),
      });
    }
    return map;
  }

  [Theory]
  [InlineData(1, 2, 2, 3)]
  [InlineData(2, 1, 3, 2)]
  [InlineData(2, 3, 1, 2)]
  [InlineData(3, 2, 2, 1)]
  public void In_ARowOfThree_JoinsTheMiddleOnBothSides_InAnyOrderOfLinksAndEnds(int firstA, int firstB, int secondA, int secondB)
  {
    // Act: The sides of a row joined by two links.
    var sides = JoinedSides.In(Row((firstA, firstB), (secondA, secondB)));

    // Assert: The ends are joined on their inner side only.
    Assert.Equal(new JoinedSides(false, true), sides[1]);
    Assert.Equal(new JoinedSides(true, true), sides[2]);
    Assert.Equal(new JoinedSides(true, false), sides[3]);
    Assert.All(sides.Values, joined => Assert.True(joined.Any, "Every opening of the row is joined."));
  }

  [Theory]
  [InlineData("removed link")]
  [InlineData("bound")]
  [InlineData("removed opening")]
  [InlineData("missing opening")]
  [InlineData("not an opening")]
  [InlineData("apart")]
  public void In_LinkThatJoinsNothing_IsLeftOut(string change)
  {
    // Arrange: Windows 1, 2 and 3, joined by two links, the first of them unusable.
    var map = Row((1, 2), (2, 3));
    var link = map.ObjectLinks[0];
    switch (change)
    {
      case "removed link": link.Removed = true; break;
      case "bound": link.Kind = EnObjectLinkKind.Bound; break;
      case "removed opening": map.Openings[0].Removed = true; break;
      case "missing opening": link.A = new LilMapObjectRef(EnMapObjectKind.Opening, 4); break;
      case "not an opening": link.A = new LilMapObjectRef(EnMapObjectKind.Entity, 1); break;
      default: map.Openings[0].Rect = new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 1); break; // a column between it and window 2
    }

    // Act: The joined sides.
    var sides = JoinedSides.In(map);

    // Assert: Only the second link counts.
    Assert.False(sides.ContainsKey(1), $"{change}: window 1 is joined to nothing.");
    Assert.Equal(new JoinedSides(false, true), sides[2]);
    Assert.Equal(new JoinedSides(true, false), sides[3]);
  }
}
