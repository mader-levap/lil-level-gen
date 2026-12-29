using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>
/// Tests <see cref="LevelMapQueries"/> on hand-built maps: string ids, the portal index, theme
/// resolution, and movement/sight across faces.
/// </summary>
public sealed class LevelMapQueriesTests
{
  #region GetStringIds

  [Fact]
  public void GetStringIds_IsOrdinalAndMapsDuplicatesToLowestId()
  {
    // Arrange: Strings differing only by case, plus a duplicate (an invalid map).
    var map = new LilMap { Strings = ["", "Wall", "wall", "Wall"] };

    // Act: Build the dictionary.
    var ids = LevelMapQueries.GetStringIds(map);

    // Assert: Case-sensitive, "" is 0, duplicate resolves to the lowest id.
    Assert.Equal(0, ids[""]);
    Assert.Equal(1, ids["Wall"]);
    Assert.Equal(2, ids["wall"]);
    Assert.Equal(3, ids.Count);
  }

  [Fact]
  public void GetStringIds_IsDetachedFromMap()
  {
    // Arrange: Dictionary built before the map changes.
    var map = new LilMap();
    var ids = LevelMapQueries.GetStringIds(map);

    // Act: Append a string to the map.
    map.Strings.Add("later");

    // Assert: The earlier dictionary does not see it.
    Assert.False(ids.ContainsKey("later"), "A string added later should not be in the dictionary.");
  }

  [Fact]
  public void GetStringIds_Null_ThrowsArgumentNullException()
  {
    // Act/Assert: A null map is refused.
    Assert.Throws<ArgumentNullException>(() => LevelMapQueries.GetStringIds(null!));
  }

  #endregion

  #region GetPortalIndex

  [Fact]
  public void GetPortalIndex_FindsBothEndsOnEveryFaceAndSkipsRemoved()
  {
    // Arrange: A live 1x2 portal between two spaces, and a removed one on the same faces of space 3.
    var entry = new LilPortalEnd(1, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), EnFaceSide.A);
    var exit = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, -3, 5, 0, 1, 2), EnFaceSide.B);
    var map = new LilMap
    {
      Portals =
      [
        new LilPortal { Id = 1, From = entry, To = exit },
        new LilPortal { Id = 2, Removed = true, From = entry with { SpaceId = 3 }, To = exit with { SpaceId = 3 } },
      ],
    };

    // Act: Build the index.
    var index = LevelMapQueries.GetPortalIndex(map);

    // Assert: Four entries (two faces per end) of the live portal only, each naming its end.
    Assert.Equal(4, index.Count);
    foreach (var face in entry.Rect.Faces())
      Assert.Equal(new LilPortalEndRef(1, EnPortalEnd.From), index[new LilFaceSideRef(1, face, EnFaceSide.A)]);
    foreach (var face in exit.Rect.Faces())
      Assert.Equal(new LilPortalEndRef(1, EnPortalEnd.To), index[new LilFaceSideRef(2, face, EnFaceSide.B)]);
    Assert.False(index.ContainsKey(new LilFaceSideRef(1, entry.Rect.GetFace(0, 0), EnFaceSide.B)), "Side B of an entry face should not be indexed.");
  }

  [Fact]
  public void GetPortalIndex_SharedFaceSide_LowestPortalIdWins()
  {
    // Arrange: Two portals claiming the same face side (an invalid map).
    var end = new LilPortalEnd(1, new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 1), EnFaceSide.B);
    var other = new LilPortalEnd(1, new LilFaceRect(EnDimension.Z, 5, 0, 0, 1, 1), EnFaceSide.B);
    var map = new LilMap
    {
      Portals = [new LilPortal { Id = 1, From = end, To = other },
        new LilPortal { Id = 2, From = other with { Rect = other.Rect with { Plane = 9 } }, To = end }],
    };

    // Act: Build the index.
    var index = LevelMapQueries.GetPortalIndex(map);

    // Assert: The shared face side belongs to portal 1.
    Assert.Equal(new LilPortalEndRef(1, EnPortalEnd.From), index[new LilFaceSideRef(1, end.Rect.GetFace(0, 0), EnFaceSide.B)]);
  }

  #endregion

  #region ResolveTheme

  [Fact]
  public void ResolveTheme_OnlyZoneSet_KeepsParentThemeAndSubtheme()
  {
    // Arrange: Parent sets all three levels; child sets only the zone.
    var map = Tree(new LilMapArea { Theme = 1, Subtheme = 2, Zone = 3 }, new LilMapArea { ParentId = 1, Zone = 4 });

    // Act/Assert: Theme and subtheme from the parent, own zone.
    Assert.Equal(new LilThemePath(1, 2, 4), LevelMapQueries.ResolveTheme(map, 2));
  }

  [Fact]
  public void ResolveTheme_SubthemeSet_KeepsThemeAndDropsParentZone()
  {
    // Arrange: Parent sets all three levels; child sets only the subtheme.
    var map = Tree(new LilMapArea { Theme = 1, Subtheme = 2, Zone = 3 }, new LilMapArea { ParentId = 1, Subtheme = 5 });

    // Act/Assert: Parent's theme, own subtheme, no zone.
    Assert.Equal(new LilThemePath(1, 5, 0), LevelMapQueries.ResolveTheme(map, 2));
  }

  [Fact]
  public void ResolveTheme_ThemeSet_DropsSubthemeAndZone()
  {
    // Arrange: Parent sets all three levels; child switches theme only.
    var map = Tree(new LilMapArea { Theme = 1, Subtheme = 2, Zone = 3 }, new LilMapArea { ParentId = 1, Theme = 6 });

    // Act/Assert: Own theme, nothing below it.
    Assert.Equal(new LilThemePath(6, 0, 0), LevelMapQueries.ResolveTheme(map, 2));
  }

  [Fact]
  public void ResolveTheme_InheritsAcrossSeveralLevels()
  {
    // Arrange: Building sets theme, storey nothing, flat subtheme, room zone.
    var map = Tree(
      new LilMapArea { Theme = 1 },
      new LilMapArea { ParentId = 1 },
      new LilMapArea { ParentId = 2, Subtheme = 2 },
      new LilMapArea { ParentId = 3, Zone = 3 },
      new LilMapArea { ParentId = 4 });

    // Act/Assert: Each level comes from the nearest area setting it.
    Assert.Equal(new LilThemePath(1, 2, 3), LevelMapQueries.ResolveTheme(map, 5));
    Assert.Equal(new LilThemePath(1, 2, 0), LevelMapQueries.ResolveTheme(map, 3));
    Assert.Equal(new LilThemePath(1, 0, 0), LevelMapQueries.ResolveTheme(map, 2));
  }

  [Fact]
  public void ResolveTheme_AllLevelsSet_AreTheAreasOwn()
  {
    // Arrange: Parent and child each set all three levels.
    var map = Tree(new LilMapArea { Theme = 1, Subtheme = 2, Zone = 3 }, new LilMapArea { ParentId = 1, Theme = 4, Subtheme = 5, Zone = 6 });

    // Act/Assert: Nothing comes from the parent.
    Assert.Equal(new LilThemePath(4, 5, 6), LevelMapQueries.ResolveTheme(map, 2));
  }

  [Fact]
  public void ResolveTheme_ZonesOnSeveralLevels_TheNearestCounts_AndNoneFromAboveASubtheme()
  {
    // Arrange: A building with a theme, a wing with a zone, a flat with a subtheme, a room and a closet with a zone each.
    var map = Tree(
      new LilMapArea { Theme = 1 },
      new LilMapArea { ParentId = 1, Zone = 7 },
      new LilMapArea { ParentId = 2, Subtheme = 2 },
      new LilMapArea { ParentId = 3, Zone = 8 },
      new LilMapArea { ParentId = 4, Zone = 9 });

    // Act/Assert: The closet's own zone; the flat has none, since the wing's belongs to another subtheme.
    Assert.Equal(new LilThemePath(1, 2, 9), LevelMapQueries.ResolveTheme(map, 5));
    Assert.Equal(new LilThemePath(1, 2, 0), LevelMapQueries.ResolveTheme(map, 3));
  }

  [Fact]
  public void ResolveTheme_NoThemeSettingAncestor_ResolvesToNothing()
  {
    // Arrange: No area sets anything; the parent has non-theme fields set.
    var map = Tree(new LilMapArea { Builder = 7, Tags = [8], Priority = 3, Seed = 9, Role = EnAreaRole.Reserved }, new LilMapArea { ParentId = 1 });

    // Act/Assert: Nothing is inherited from the parent's other fields.
    Assert.Equal(default, LevelMapQueries.ResolveTheme(map, 2));
  }

  [Fact]
  public void ResolveTheme_BadIdOrCycle_Throws()
  {
    // Arrange: Two areas that are each other's parent, and two with a parent that can't exist (an invalid map).
    var map = Tree(new LilMapArea { ParentId = 2 }, new LilMapArea { ParentId = 1 }, new LilMapArea { ParentId = 9 }, new LilMapArea { ParentId = -1 });

    // Act/Assert: Bad arguments, cycle and missing parents are reported, never looped over forever.
    Assert.Throws<ArgumentNullException>(() => LevelMapQueries.ResolveTheme(null!, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.ResolveTheme(map, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.ResolveTheme(map, 5));
    foreach (var area in new[] { 1, 3, 4 }) Assert.Throws<InvalidOperationException>(() => LevelMapQueries.ResolveTheme(map, area));
  }

  #endregion

  #region ResolveDegeneration

  [Fact]
  public void ResolveDegeneration_ComesFromTheNearestAreaSettingIt_ElseFromTheMap()
  {
    // Arrange: A building without one; a wing with its own, a room in it, and a cellar in that room set to exactly 0.
    var map = Tree(
      new LilMapArea(),
      new LilMapArea { ParentId = 1, Degeneration = 40f },
      new LilMapArea { ParentId = 2 },
      new LilMapArea { ParentId = 3, Degeneration = 0f },
      new LilMapArea { ParentId = 1 });
    map.Degeneration = 15f;

    // Act: Resolve every area.
    var resolved = Enumerable.Range(1, 5).Select(id => LevelMapQueries.ResolveDegeneration(map, id));

    // Assert: The wing's reaches its room, 0 counts as set, the rest has the map's.
    Assert.Equal([15f, 40f, 40f, 0f, 15f], resolved);
  }

  [Fact]
  public void ResolveDegeneration_BadIdOrTree_Throws()
  {
    // Arrange: Two areas that are each other's parent, and one with a parent that doesn't exist.
    var map = Tree(new LilMapArea { ParentId = 2 }, new LilMapArea { ParentId = 1 }, new LilMapArea { ParentId = 9 });

    // Act/Assert: Bad arguments, then the cycle and the missing parent.
    Assert.Throws<ArgumentNullException>(() => LevelMapQueries.ResolveDegeneration(null!, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.ResolveDegeneration(map, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.ResolveDegeneration(map, 4));
    Assert.Throws<InvalidOperationException>(() => LevelMapQueries.ResolveDegeneration(map, 1));
    Assert.Throws<InvalidOperationException>(() => LevelMapQueries.ResolveDegeneration(map, 3));
  }

  [Fact]
  public void ResolveWear_ComesFromTheNearestAreaSettingIt_ElseFromTheMap()
  {
    // Arrange: A worn building; a wing with its own wear and a degeneration, a room in it, and a new cellar in that room.
    var map = Tree(
      new LilMapArea(),
      new LilMapArea { ParentId = 1, Wear = 0.4f, Degeneration = 7f },
      new LilMapArea { ParentId = 2 },
      new LilMapArea { ParentId = 3, Wear = 0f },
      new LilMapArea { ParentId = 1, Degeneration = 9f });
    map.Wear = 0.15f;

    // Act: Resolve every area.
    var resolved = Enumerable.Range(1, 5).Select(id => LevelMapQueries.ResolveWear(map, id));

    // Assert: The wing's reaches its room, 0 counts as set, the rest has the map's; degeneration plays no part.
    Assert.Equal([0.15f, 0.4f, 0.4f, 0f, 0.15f], resolved);
  }

  [Fact]
  public void ResolveWear_BadIdOrTree_Throws()
  {
    // Arrange: Two areas that are each other's parent, and one with a parent that doesn't exist.
    var map = Tree(new LilMapArea { ParentId = 2 }, new LilMapArea { ParentId = 1 }, new LilMapArea { ParentId = 9 });

    // Act/Assert: Bad arguments, then the cycle and the missing parent.
    Assert.Throws<ArgumentNullException>(() => LevelMapQueries.ResolveWear(null!, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.ResolveWear(map, 0));
    Assert.Throws<InvalidOperationException>(() => LevelMapQueries.ResolveWear(map, 1));
    Assert.Throws<InvalidOperationException>(() => LevelMapQueries.ResolveWear(map, 3));
  }

  #endregion

  #region Movement and sight

  [Fact]
  public void Blocks_FollowBoundaryFlagsAndOpenings()
  {
    // Arrange: Plain wall, glass wall, a window and a doorway cut into plain walls, and an open face.
    var map = new LilMap();
    map.BoundaryTypes.Add(new LilBoundaryType { Id = 1, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight });
    map.BoundaryTypes.Add(new LilBoundaryType { Id = 2, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement });
    map.Openings.Add(new LilOpening { Id = 1, SpaceId = 1, Kind = EnOpeningKind.Window });
    map.Openings.Add(new LilOpening { Id = 2, SpaceId = 1, Kind = EnOpeningKind.Doorway });
    var space = new LilSpace { Id = 1 };
    map.Spaces.Add(space);
    var wall = Face(0);
    var glass = Face(1);
    var window = Face(2);
    var doorway = Face(3);
    var open = Face(4);
    space.WriteFace(wall, new LilFace(1, 0, 0, 0));
    space.WriteFace(glass, new LilFace(2, 0, 0, 0));
    space.WriteFace(window, new LilFace(1, 0, 0, 1));
    space.WriteFace(doorway, new LilFace(1, 0, 0, 2));

    // Act/Assert: (movement, sight) blocked per face.
    Assert.Equal((true, true), Blocks(map, wall));
    Assert.Equal((true, false), Blocks(map, glass));
    Assert.Equal((true, false), Blocks(map, window));
    Assert.Equal((false, false), Blocks(map, doorway));
    Assert.Equal((false, false), Blocks(map, open));
  }

  [Fact]
  public void Blocks_BadSpaceOrBrokenReference_Throws()
  {
    // Arrange: A removed space, and a live space with a face naming a missing boundary type and two naming missing openings.
    var map = new LilMap();
    map.Spaces.Add(new LilSpace { Id = 1, Removed = true });
    var space = new LilSpace { Id = 2 };
    map.Spaces.Add(space);
    map.BoundaryTypes.Add(new LilBoundaryType { Id = 1, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement });
    space.WriteFace(Face(0), new LilFace(5, 0, 0, 0));
    space.WriteFace(Face(1), new LilFace(1, 0, 0, 1));
    space.WriteFace(Face(2), new LilFace(1, 0, 0, -1));

    // Act/Assert: Unknown or removed space is an argument error; broken references an invalid operation.
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.BlocksMovement(map, 1, Face(0)));
    Assert.Throws<ArgumentOutOfRangeException>(() => LevelMapQueries.BlocksSight(map, 3, Face(0)));
    Assert.Throws<ArgumentNullException>(() => LevelMapQueries.BlocksMovement(null!, 1, Face(0)));
    foreach (var face in new[] { 0, 1, 2 }) Assert.Throws<InvalidOperationException>(() => LevelMapQueries.BlocksMovement(map, 2, Face(face)));
  }

  #endregion

  #region Helpers

  /// <summary>A map whose areas get ids 1, 2, 3... in the given order.</summary>
  private static LilMap Tree(params LilMapArea[] areas)
  {
    var map = new LilMap();
    for (var index = 0; index < areas.Length; index++)
    {
      areas[index].Id = index + 1;
      map.Areas.Add(areas[index]);
    }
    return map;
  }

  /// <summary>An X face along a wall at x = 0, one per index.</summary>
  private static LilFaceRef Face(int index) => new(new LilPoint(0, index, 0), EnDimension.X);

  /// <summary>Movement and sight blocking of a face in space 1.</summary>
  private static (bool Movement, bool Sight) Blocks(LilMap map, LilFaceRef face) =>
    (LevelMapQueries.BlocksMovement(map, 1, face), LevelMapQueries.BlocksSight(map, 1, face));

  #endregion
}
