using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests of <see cref="ObjectLinkRules"/>: the joined-opening rule, cascading kinds and reference lookup.</summary>
public sealed class ObjectLinkRulesTests
{
  /// <summary>A 1×1 window in space 1 on plane X = 4 at column u and row 1.</summary>
  private static LilOpening Window(int id, int u) => new()
  {
    Id = id, SpaceId = 1, Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 4, u, 1, 1, 1),
  };

  [Theory]
  [InlineData(1)]
  [InlineData(-1)]
  public void JoinedProblem_TouchingWindowsOfOneRow_IsNull(int side)
  {
    // Act: Windows touching on either side.
    var problem = ObjectLinkRules.JoinedProblem(Window(1, 5), Window(2, 5 + side));

    // Assert: They may be joined.
    Assert.True(problem is null, $"Problem: {problem}.");
  }

  [Fact]
  public void JoinedProblem_WideOpeningTouchingAtItsFarEnd_IsNull()
  {
    // Arrange: A 2-wide window at u 5..6, and one at u 7.
    var wide = Window(1, 5) with { Rect = new LilFaceRect(EnDimension.X, 4, 5, 1, 2, 1) };

    // Act: Join them.
    var problem = ObjectLinkRules.JoinedProblem(wide, Window(2, 7));

    // Assert: Touching is judged on the rect's extent.
    Assert.True(problem is null, $"Problem: {problem}.");
  }

  [Theory]
  [InlineData("different spaces")]
  [InlineData("different kinds")]
  [InlineData("different planes")]
  [InlineData("different rows")]
  [InlineData("do not touch")]
  public void JoinedProblem_OpeningsThatDoNotForm_NamesTheReason(string reason)
  {
    // Arrange: A window at u 5 and a second one changed by the case.
    var first = Window(1, 5);
    var second = Window(2, 6);
    second = reason switch
    {
      "different spaces" => second with { SpaceId = 2 },
      "different kinds" => second with { Kind = EnOpeningKind.Hole },
      "different planes" => second with { Rect = new LilFaceRect(EnDimension.Y, 4, 6, 1, 1, 1) },
      "different rows" => second with { Rect = new LilFaceRect(EnDimension.X, 4, 6, 1, 1, 2) },
      _ => second with { Rect = new LilFaceRect(EnDimension.X, 4, 7, 1, 1, 1) },
    };

    // Act: Check the pair.
    var problem = ObjectLinkRules.JoinedProblem(first, second);

    // Assert: The reason is named.
    Assert.True(problem is not null && problem.Contains(reason), $"Problem: {problem}.");
  }

  [Fact]
  public void KindProblem_BoundAcceptsAnyEnds_JoinedNeedsOpenings()
  {
    // Arrange: A map with two touching windows and two entities.
    var map = new LilMap();
    map.Openings.Add(Window(1, 5));
    map.Openings.Add(Window(2, 6));
    map.Entities.Add(new LilEntity { Id = 1, SpaceId = 1 });
    map.Entities.Add(new LilEntity { Id = 2, SpaceId = 1 });

    // Act/Assert: Bound joins an opening and an entity; Joined only the two windows.
    Assert.Null(ObjectLinkRules.KindProblem(map, EnObjectLinkKind.Bound, LilMapObjectRef.Opening(1), LilMapObjectRef.Entity(1)));
    Assert.Null(ObjectLinkRules.KindProblem(map, EnObjectLinkKind.Joined, LilMapObjectRef.Opening(1), LilMapObjectRef.Opening(2)));
    // The entity's id is that of a window that could be joined: the kinds decide, not the ids.
    Assert.NotNull(ObjectLinkRules.KindProblem(map, EnObjectLinkKind.Joined, LilMapObjectRef.Opening(1), LilMapObjectRef.Entity(2)));
    Assert.NotNull(ObjectLinkRules.KindProblem(map, EnObjectLinkKind.Joined, LilMapObjectRef.Entity(1), LilMapObjectRef.Opening(2)));
  }

  [Fact]
  public void Cascades_OnlyBound()
  {
    // Act/Assert: Bound removes both ends; Joined and None do not.
    Assert.True(ObjectLinkRules.Cascades(EnObjectLinkKind.Bound), "Bound does not cascade.");
    Assert.False(ObjectLinkRules.Cascades(EnObjectLinkKind.Joined), "Joined cascades.");
    Assert.False(ObjectLinkRules.Cascades(EnObjectLinkKind.None), "None cascades.");
  }

  [Fact]
  public void GetLive_ResolvesEachKind_AndRejectsRemovedMissingOrNone()
  {
    // Arrange: One opening, one removed feature, one entity.
    var map = new LilMap();
    map.Openings.Add(Window(1, 0));
    map.Features.Add(new LilFeature { Id = 1, Removed = true });
    map.Entities.Add(new LilEntity { Id = 1 });

    // Act/Assert: Live objects resolve; removed, missing and kind None give null.
    Assert.Same(map.Openings[0], ObjectLinkRules.GetLive(map, LilMapObjectRef.Opening(1)));
    Assert.Same(map.Entities[0], ObjectLinkRules.GetLive(map, LilMapObjectRef.Entity(1)));
    Assert.Null(ObjectLinkRules.GetLive(map, LilMapObjectRef.Feature(1)));
    Assert.Null(ObjectLinkRules.GetLive(map, LilMapObjectRef.Opening(2)));
    Assert.Null(ObjectLinkRules.GetLive(map, new LilMapObjectRef(EnMapObjectKind.None, 1)));
  }
}
