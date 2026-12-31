using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests which assets a default look and an asset name.</summary>
public sealed class DefaultKeysTests
{
  [Fact]
  public void AssetsOf_ListsEveryPlaceOfALook()
  {
    // Arrange: A look with another key in every place that takes an asset; finishes and boundary types name none.
    var defaults = new ThmDefaults
    {
      Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = "material" },
      BoundaryTypes = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.Railing] = "type" },
      Panels = new ThmPanelDefaults
      {
        ByType = new Dictionary<string, ThmPanelSet> { ["glass"] = new() { TwoSided = "type.two", Half = "type.half", Fill = "type.fill" } },
        ByKind = new Dictionary<EnBoundaryKind, ThmPanelSet> { [EnBoundaryKind.Wall] = new() { TwoSided = "kind.two", Half = "kind.half", Fill = "kind.fill" } },
      },
      Mass = "mass",
      Filler = "filler",
      Seams = new ThmSeamDefaults { Floor = "seam.floor", Wall = "seam.wall", Ceiling = "seam.ceiling", Threshold = "seam.threshold" },
      Openings = Openings(EnOpeningKind.Doorway, "door"),
      SecretOpenings = Openings(EnOpeningKind.Doorway, "secret"),
      Features = new ThmFeatureDefaults
      {
        ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Spiral] = "stairs" },
        ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Ladder] = "ladder" },
      },
    };

    // Act: List them.
    var keys = DefaultKeys.AssetsOf(defaults).ToList();

    // Assert: All, in a fixed order.
    Assert.Equal(
    [
      "type.two", "type.half", "type.fill", "kind.two", "kind.half", "kind.fill", "mass", "filler", "seam.floor", "seam.wall", "seam.ceiling",
      "seam.threshold", "door", "secret", "stairs", "ladder",
    ], keys);
  }

  [Fact]
  public void AssetsOf_ALookThatSetsNothing_IsEmpty()
  {
    // Act/Assert: Neither missing groups nor missing keys count.
    Assert.Empty(DefaultKeys.AssetsOf(new ThmDefaults()));
    Assert.Empty(DefaultKeys.AssetsOf(new ThmDefaults { Panels = new ThmPanelDefaults(), Seams = new ThmSeamDefaults(), Features = new ThmFeatureDefaults() }));
  }

  [Theory]
  [InlineData(EnOpeningKind.Doorway, EnBoundaryRole.ExteriorWall, false, "door")]
  [InlineData(EnOpeningKind.Doorway, EnBoundaryRole.ExteriorWall, true, "secret")]
  [InlineData(EnOpeningKind.Doorway, EnBoundaryRole.InteriorWall, false, null)]
  [InlineData(EnOpeningKind.Window, EnBoundaryRole.ExteriorWall, true, null)]
  public void OpeningOf_LooksUpKindAndRole(EnOpeningKind kind, EnBoundaryRole role, bool isSecret, string? expected)
  {
    // Arrange: A plain and a disguised door for exterior walls.
    var defaults = new ThmDefaults { Openings = Openings(EnOpeningKind.Doorway, "door"), SecretOpenings = Openings(EnOpeningKind.Doorway, "secret") };

    // Act/Assert: Disguised openings have a table of their own.
    Assert.Equal(expected, DefaultKeys.OpeningOf(defaults, kind, role, isSecret));
  }

  [Fact]
  public void WithRealized_FollowsEveryReferenceOnce()
  {
    // Arrange: A cabinet with a door and a drawer, a joined window with a twin, whose parts have components, one with an alternative, a threshold and a reference back; a version of the cabinet, which is
    // realized only for entities of its own type; and an unrelated asset.
    var assets = new Dictionary<string, ThmAsset>
    {
      ["window"] = new() { Parts = new ThmOpeningParts { Left = "left", Middle = "middle", Right = "right" }, Mirror = "twin" },
      ["left"] = new() { Components = [new ThmOpeningComponent { Asset = "pane" }, new ThmOpeningComponent { Asset = "sill" }] },
      ["middle"] = new() { Components = [new ThmOpeningComponent { Asset = "pane", Alternatives = [new ThmAlternative { Asset = "blind" }] }] },
      ["right"] = new() { Threshold = "strip" },
      ["twin"] = new() { Mirror = "window" },
      ["pane"] = new(), ["blind"] = new(), ["sill"] = new(), ["strip"] = new(), ["sofa"] = new(),
      ["cabinet"] = new() { MovingParts = [new ThmMovingPart { Asset = "cabinet.door" }, new ThmMovingPart { Asset = "drawer" }] },
      ["cabinet.door"] = new(), ["drawer"] = new(), ["cabinet.back"] = new() { VersionOf = "cabinet" },
    };

    // Act: Start with the window, twice, a key the table lacks, and the cabinet.
    var keys = DefaultKeys.WithRealized(assets, ["window", "gone", "window", "cabinet"]);

    // Assert: Everything it leads to, in the order found and without repeats.
    Assert.Equal(["window", "gone", "cabinet", "left", "middle", "right", "twin", "cabinet.door", "drawer", "pane", "sill", "blind", "strip"], keys);
  }

  /// <summary>One opening for exterior walls.</summary>
  private static Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>> Openings(EnOpeningKind kind, string key) =>
    new() { [kind] = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.ExteriorWall] = key } };
}
