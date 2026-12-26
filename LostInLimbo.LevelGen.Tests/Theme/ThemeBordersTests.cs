using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests who decides between two theme paths, and what a face is for the building.</summary>
public sealed class ThemeBordersTests
{
  #region Helpers

  /// <summary>
  /// Two themes. <c>home</c>: rank 0; subthemes <c>a</c> and <c>b</c> of rank 0 and <c>top</c> of rank 5; zones likewise, and
  /// an open zone <c>yard</c>. <c>castle</c>: rank 10, with the same open zone and an attached one <c>balcony</c>.
  /// <c>attic</c>: rank 0, named before home.
  /// </summary>
  private static readonly ThemeResolver Resolver = new(ThmCatalog.CreateUnchecked(new ThmAssets(), new ThmDegeneration(),
    [Theme("home", 0), Theme("castle", 10), Theme("attic", 0)]));

  /// <summary>A theme with the subthemes and zones above.</summary>
  private static ThmTheme Theme(string key, int rank) => new()
  {
    Key = key,
    StructuralRank = rank,
    Defaults = new ThmDefaults { BoundaryTypes = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.InteriorWall] = key + ".wall" } },
    Subthemes = new Dictionary<string, ThmSubtheme> { ["a"] = new(), ["b"] = new(), ["low"] = new() { Rank = -1 }, ["top"] = new() { Rank = 5 } },
    Zones = new Dictionary<string, ThmZone>
    {
      ["a"] = new(), ["b"] = new(), ["low"] = new() { Rank = -1 }, ["top"] = new() { Rank = 5 },
      ["yard"] = new() { Enclosure = EnEnclosure.Open }, ["balcony"] = new() { Enclosure = EnEnclosure.Attached },
    },
  };

  /// <summary>A path written as <c>theme/subtheme/zone</c>, <c>-</c> for an unset level; empty for free void.</summary>
  private static ResolvedPath? Path(string text)
  {
    if (text.Length == 0) return null;
    var parts = text.Split('/').Concat(["-", "-"]).Select(part => part == "-" ? null : part).ToArray();
    return Resolver.Resolve(new ThmPath(parts[0]!, parts[1], parts[2]));
  }

  #endregion

  #region Dominance

  [Theory]
  [InlineData("home", "")] // free void
  [InlineData("home", "castle/-/yard")] // enclosed over open, whatever the ranks
  [InlineData("home/-/balcony", "castle/-/yard")] // attached over open
  [InlineData("home/low/low", "home/top/yard")] // enclosure before the subtheme's rank
  [InlineData("castle", "home/top/top")] // the theme's rank before the lower levels
  [InlineData("attic", "home/top/top")] // equal ranks: the first theme key
  [InlineData("home/top/low", "home/a/top")] // the subtheme's rank before the zone's
  [InlineData("home/a/low", "home/b/top")] // equal ranks: the first subtheme key
  [InlineData("home/-/low", "home/a/top")] // unset has rank 0 and comes before every key
  [InlineData("home/-", "home/low")] // and so before a negative rank
  [InlineData("home/a/top", "home/a/b")] // the zone's rank
  [InlineData("home/a/a", "home/a/b")] // the first zone key
  [InlineData("home/a/-", "home/a/a")] // unset first
  [InlineData("home/a/a", "home/a/low")]
  public void DominantSide_IsDecidedByTheFirstDifference(string dominant, string other)
  {
    // Act/Assert: The same path wins on either side.
    Assert.True(ThemeBorders.DominantSide(Path(dominant), Path(other)) == EnFaceSide.A, $"\"{dominant}\" on side A must win over \"{other}\".");
    Assert.True(ThemeBorders.DominantSide(Path(other), Path(dominant)) == EnFaceSide.B, $"\"{dominant}\" on side B must win over \"{other}\".");
    Assert.True(ReferenceEquals(ThemeBorders.Dominant(Path(other), Path(dominant)), Path(dominant)), "The dominant path is that side's.");
  }

  [Fact]
  public void DominantSide_OfEqualPathsAndOfVoid_IsSideAAndNone()
  {
    // Act/Assert: One path on both sides, and free void on both.
    Assert.Equal(EnFaceSide.A, ThemeBorders.DominantSide(Path("home/a/a"), Path("home/a/a")));
    Assert.Null(ThemeBorders.DominantSide(null, null));
    Assert.Null(ThemeBorders.Dominant(null, null, EnFaceSide.B));
  }

  [Fact]
  public void DominantSide_WithAChosenSide_TakesItUnlessItHasNoTheme()
  {
    // Act/Assert: The choice beats the rule both ways, but free void never dominates.
    Assert.Equal(EnFaceSide.B, ThemeBorders.DominantSide(Path("castle"), Path("home"), EnFaceSide.B));
    Assert.Equal(EnFaceSide.A, ThemeBorders.DominantSide(Path("home"), Path("castle"), EnFaceSide.A));
    Assert.Equal(EnFaceSide.A, ThemeBorders.DominantSide(Path("home"), null, EnFaceSide.B));
    Assert.Equal(EnFaceSide.B, ThemeBorders.DominantSide(null, Path("home"), EnFaceSide.A));
  }

  #endregion

  #region Roles

  [Theory]
  [InlineData(EnBoundaryKind.Wall, "home", "castle", EnBoundaryRole.InteriorWall)]
  [InlineData(EnBoundaryKind.Wall, "home", "home/-/balcony", EnBoundaryRole.ExteriorWall)]
  [InlineData(EnBoundaryKind.Wall, "home/-/yard", "home", EnBoundaryRole.ExteriorWall)]
  [InlineData(EnBoundaryKind.Wall, "", "home", EnBoundaryRole.ExteriorWall)]
  [InlineData(EnBoundaryKind.Wall, "home/-/yard", "home/-/yard", EnBoundaryRole.ExteriorWall)]
  [InlineData(EnBoundaryKind.Slab, "home", "home", EnBoundaryRole.FloorSlab)]
  [InlineData(EnBoundaryKind.Slab, "home", "", EnBoundaryRole.RoofSlab)]
  [InlineData(EnBoundaryKind.Slab, "home", "home/-/balcony", EnBoundaryRole.RoofSlab)]
  [InlineData(EnBoundaryKind.Slab, "", "home", EnBoundaryRole.FloorSlab)]
  [InlineData(EnBoundaryKind.Slab, "home/-/yard", "home/-/balcony", EnBoundaryRole.FloorSlab)]
  [InlineData(EnBoundaryKind.Railing, "home", "home", EnBoundaryRole.Railing)]
  public void RoleOf_FollowsTheEnclosuresOfBothSides(EnBoundaryKind kind, string sideA, string sideB, EnBoundaryRole expected)
  {
    // Act/Assert: Side A of a slab is the space below it.
    Assert.Equal(expected, ThemeBorders.RoleOf(kind, Path(sideA), Path(sideB)));
  }

  [Fact]
  public void RoleOf_WithoutABoundary_Throws()
  {
    // Act/Assert: An open face has no role.
    Assert.Throws<ArgumentOutOfRangeException>("kind", () => ThemeBorders.RoleOf(EnBoundaryKind.None, Path("home"), Path("home")));
  }

  [Theory]
  [InlineData(EnBoundaryKind.Wall, EnFaceSide.A, "home", EnSurfaceRole.WallInterior, true)]
  [InlineData(EnBoundaryKind.Wall, EnFaceSide.B, "home/-/yard", EnSurfaceRole.WallExterior, false)]
  [InlineData(EnBoundaryKind.Wall, EnFaceSide.B, "home/-/balcony", EnSurfaceRole.WallExterior, false)]
  [InlineData(EnBoundaryKind.Wall, EnFaceSide.A, "", EnSurfaceRole.WallExterior, false)]
  [InlineData(EnBoundaryKind.Slab, EnFaceSide.B, "home", EnSurfaceRole.Floor, true)]
  [InlineData(EnBoundaryKind.Slab, EnFaceSide.B, "home/-/yard", EnSurfaceRole.Floor, true)]
  [InlineData(EnBoundaryKind.Slab, EnFaceSide.B, "", EnSurfaceRole.Roof, false)]
  [InlineData(EnBoundaryKind.Slab, EnFaceSide.A, "home", EnSurfaceRole.Ceiling, true)]
  [InlineData(EnBoundaryKind.Slab, EnFaceSide.A, "home/-/balcony", EnSurfaceRole.Underside, false)]
  [InlineData(EnBoundaryKind.Slab, EnFaceSide.A, "", EnSurfaceRole.Underside, false)]
  [InlineData(EnBoundaryKind.Railing, EnFaceSide.A, "home", EnSurfaceRole.Railing, false)]
  public void SurfaceRoleOf_FollowsTheSpaceOnItsOwnSide(EnBoundaryKind kind, EnFaceSide side, string path, EnSurfaceRole expected, bool isInterior)
  {
    // Act/Assert: The role, and whether the surface belongs to the space it faces.
    Assert.Equal(expected, ThemeBorders.SurfaceRoleOf(kind, side, Path(path)));
    Assert.Equal(isInterior, ThemeBorders.IsInterior(expected));
  }

  [Fact]
  public void SurfaceRoleOf_WithoutABoundary_Throws()
  {
    // Act/Assert: An open face has no surfaces.
    Assert.Throws<ArgumentOutOfRangeException>("kind", () => ThemeBorders.SurfaceRoleOf(EnBoundaryKind.None, EnFaceSide.A, Path("home")));
  }

  [Theory]
  [InlineData(EnSurfaceRole.WallInterior, EnFaceSide.A, "home", "castle", false, null, EnFaceSide.A)] // a room dresses its own side
  [InlineData(EnSurfaceRole.WallInterior, EnFaceSide.A, "home", "castle", false, EnFaceSide.B, EnFaceSide.A)] // whatever is chosen
  [InlineData(EnSurfaceRole.WallInterior, EnFaceSide.A, "home", "castle", true, null, EnFaceSide.B)] // one object: the dominant side
  [InlineData(EnSurfaceRole.WallInterior, EnFaceSide.A, "home", "castle", true, EnFaceSide.A, EnFaceSide.A)]
  [InlineData(EnSurfaceRole.WallExterior, EnFaceSide.A, "castle/-/yard", "home", false, null, EnFaceSide.B)] // a facade is its building's
  [InlineData(EnSurfaceRole.WallExterior, EnFaceSide.A, "castle/-/yard", "home", false, EnFaceSide.A, EnFaceSide.A)]
  [InlineData(EnSurfaceRole.WallExterior, EnFaceSide.B, "home", "", false, EnFaceSide.B, EnFaceSide.A)] // free void never dresses
  [InlineData(EnSurfaceRole.Roof, EnFaceSide.B, "home", "", false, null, EnFaceSide.A)]
  [InlineData(EnSurfaceRole.Floor, EnFaceSide.B, "castle", "home/-/yard", false, null, EnFaceSide.B)]
  [InlineData(EnSurfaceRole.Underside, EnFaceSide.A, "home/-/balcony", "home/-/yard", false, null, EnFaceSide.B)] // of the floor above, dominant or not
  [InlineData(EnSurfaceRole.Underside, EnFaceSide.A, "home/-/balcony", "home/-/yard", false, EnFaceSide.A, EnFaceSide.A)] // unless one is chosen
  [InlineData(EnSurfaceRole.Underside, EnFaceSide.A, "home/-/balcony", "", false, null, EnFaceSide.A)] // or nothing is above
  [InlineData(EnSurfaceRole.Underside, EnFaceSide.A, "home/-/balcony", "home/-/yard", true, null, EnFaceSide.A)] // or it is glass: the dominant side
  [InlineData(EnSurfaceRole.WallExterior, EnFaceSide.A, "home/-/balcony", "home/-/yard", false, null, EnFaceSide.A)] // only slabs have a floor above
  public void DressingSide_IsTheSideASurfaceBelongsTo(EnSurfaceRole role, EnFaceSide side, string sideA, string sideB, bool isSeeThrough, EnFaceSide? chosen,
    EnFaceSide expected)
  {
    // Act/Assert: The side whose path gives the look.
    Assert.Equal(expected, ThemeBorders.DressingSide(role, side, Path(sideA), Path(sideB), isSeeThrough, chosen));
  }

  [Fact]
  public void DressingSide_BetweenTwoVoids_IsNone()
  {
    // Act/Assert: Nobody dresses it.
    Assert.Null(ThemeBorders.DressingSide(EnSurfaceRole.WallExterior, EnFaceSide.A, null, null, false, EnFaceSide.A));
  }

  [Fact]
  public void BorderBoundaryType_IsTheDominantPathsDefault()
  {
    // Act/Assert: By the rule, by choice, for a role without a default, and between two voids.
    Assert.Equal("castle.wall", ThemeBorders.BorderBoundaryType(Path("home"), Path("castle"), EnBoundaryRole.InteriorWall));
    Assert.Equal("home.wall", ThemeBorders.BorderBoundaryType(Path("home"), Path("castle"), EnBoundaryRole.InteriorWall, EnFaceSide.A));
    Assert.Null(ThemeBorders.BorderBoundaryType(Path("home"), Path("castle"), EnBoundaryRole.Railing));
    Assert.Null(ThemeBorders.BorderBoundaryType(null, null, EnBoundaryRole.InteriorWall));
  }

  #endregion
}
