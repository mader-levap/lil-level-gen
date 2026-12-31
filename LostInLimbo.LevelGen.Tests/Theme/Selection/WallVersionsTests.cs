using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using static LostInLimbo.LevelGen.Data.Theme.En.EnThmSides;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests <see cref="WallVersions"/>.</summary>
public sealed class WallVersionsTests
{
  /// <summary>An entity; with walls, a version of the tub.</summary>
  private static ThmAsset Tub(EnThmSides walls = None) => new() { Kind = EnThmAssetKind.Entity, VersionOf = walls == None ? null : "tub", NeedsWalls = walls };

  /// <summary>A tub with versions for some walls, and a chair without any.</summary>
  private static Dictionary<string, ThmAsset> Assets => new()
  {
    ["chair"] = Tub(), ["tub"] = Tub(), ["tub.a.left"] = Tub(XMinus), ["tub.b.right"] = Tub(XPlus), ["tub.c.back"] = Tub(YMinus),
    ["tub.d.sides"] = Tub(XMinus | XPlus), ["tub.e.corner"] = Tub(YMinus | XPlus),
  };

  [Theory]
  [InlineData(None, "tub")]
  [InlineData(XMinus, "tub.a.left")]
  [InlineData(YMinus | XPlus, "tub.e.corner")]
  [InlineData(YPlus, "tub")] // none is for that wall
  [InlineData(YPlus | XPlus, "tub.b.right")] // one for fewer walls
  [InlineData(YMinus | XMinus, "tub.c.back")] // two for one wall each: the wall behind goes first
  [InlineData(XMinus | XPlus | YMinus | YPlus, "tub.e.corner")] // two for two walls each
  public void For_IsTheVersionThatUsesMostWalls_AndNeedsNoOther(EnThmSides walls, string expected)
  {
    // Arrange: The same assets in both orders.
    foreach (var assets in new[] { Assets, Assets.Reverse().ToDictionary(asset => asset.Key, asset => asset.Value) })
    {
      var versions = new WallVersions(assets);

      // Act/Assert: Asked for the tub, or for any version of it.
      foreach (var key in assets.Keys.Where(key => key != "chair")) Assert.Equal(expected, versions.For(key, walls));
    }
  }

  [Fact]
  public void For_WithEqualChoices_TakesTheFirstKey()
  {
    // Arrange: Two versions with a wall at one side each.
    var assets = new Dictionary<string, ThmAsset> { ["tub"] = Tub(), ["tub.right"] = Tub(XPlus), ["tub.left"] = Tub(XMinus) };

    // Act/Assert: Both walls are there.
    Assert.Equal("tub.left", new WallVersions(assets).For("tub", XMinus | XPlus));
  }

  [Fact]
  public void AssetWithoutVersions_StaysAsItIs()
  {
    // Act/Assert: Also a key that isn't there.
    var versions = new WallVersions(Assets);
    foreach (var key in new[] { "chair", "gone" })
    {
      Assert.False(versions.HasVersions(key));
      Assert.Equal(key, versions.For(key, YMinus));
      Assert.Equal(key, versions.BaseOf(key));
    }
    Assert.True(versions.HasVersions("tub") && versions.HasVersions("tub.c.back"));
    Assert.Equal("tub", versions.BaseOf("tub.c.back"));
  }

  [Fact]
  public void BrokenVersions_AreLeftOut()
  {
    // Arrange: Versions of an asset that isn't there, of a panel, of a version, and for no wall.
    var assets = Assets;
    assets["panel"] = new ThmAsset { Kind = EnThmAssetKind.Panel };
    assets["lost"] = Tub(YMinus) with { VersionOf = "gone" };
    assets["flat"] = Tub(YMinus) with { VersionOf = "panel" };
    assets["second"] = Tub(YPlus) with { VersionOf = "tub.c.back" };
    assets["tub.z"] = Tub() with { VersionOf = "tub" };

    // Act: Ask for all of them.
    var versions = new WallVersions(assets);

    // Assert: Nobody gets them, and those with an unusable base stand for themselves.
    Assert.All(new[] { "gone", "panel", "lost", "flat", "second" }, key => Assert.Equal(key, versions.For(key, YMinus | YPlus)));
    Assert.Equal("tub.c.back", versions.For("tub.z", YMinus | YPlus));
    Assert.Equal("tub", versions.For("tub", YPlus));
  }

  [Fact]
  public void Constructor_WithoutAssets_Throws() => Assert.Throws<ArgumentNullException>("assets", () => new WallVersions(null!));
}
