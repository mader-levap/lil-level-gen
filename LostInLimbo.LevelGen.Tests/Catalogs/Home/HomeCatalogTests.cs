using System.Text.RegularExpressions;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Pictures.TopDown;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Catalogs.Home;

/// <summary>Tests the content of home's catalog: it is sound, every place has a complete look, and builders find what they ask for.</summary>
public sealed class HomeCatalogTests
{
  /// <summary>Degenerations to ask at: none, about half of what a level may have, and more than any has.</summary>
  private static readonly float[] Degenerations = [0f, 110f, 250f];

  [Fact]
  public void Catalog_HasNoIssues()
  {
    // Act: Read and check the files.
    var result = ThemeCatalogValidation.Validate(HomeCatalog.Shared);

    // Assert: Neither errors nor warnings.
    IssueAssert.Clean(result);
  }

  [Fact]
  public void Materials_AreClean()
  {
    // Arrange: All looks. Wear is added to clean materials when a level is drawn, so a worn look would wear out twice.
    var assets = HomeCatalog.Shared.Assets;
    var looks = assets.Materials.Select(material => (material.Key, material.Value.Tags))
      .Concat(assets.Assets.SelectMany(asset => asset.Value.Variants.Select(variant => (asset.Key, variant.Tags))));

    // Assert
    Assert.DoesNotContain(looks, look => look.Tags.Any(tag => tag.StartsWith("w.", StringComparison.Ordinal)));
  }

  [Fact]
  public void Block_ListsEveryZone()
  {
    // Act: What a block of flats may use.
    var zones = HomeLooks.Theme.Subthemes[HomeCatalog.Block].Zones;

    // Assert: So far all zones are for it.
    Assert.Equal(HomeLooks.Zones, zones.Order(StringComparer.Ordinal));
  }

  [Fact]
  public void SeamlessKinds_AreTilesLinoAndPaint_InEveryZone()
  {
    // Arrange: How many materials of each kind there are.
    var materials = HomeCatalog.Shared.Assets.Materials.Values;

    // Act/Assert: The same kinds everywhere; of each there are at least two that could meet, so none is misspelled.
    foreach (var zone in HomeLooks.Zones)
      Assert.Equal(["t.tile", "t.lino", "t.paint"], DefaultsResolver.Resolve(HomeLooks.Theme, HomeCatalog.Block, zone, new Dictionary<string, string>()).Seams!.Seamless);
    Assert.All(HomeLooks.Theme.Defaults!.Seams!.Seamless!, tag => Assert.True(materials.Count(material => material.Tags.Contains(tag)) >= 2, tag));
  }

  #region Looks

  [Fact]
  public void EveryPlace_HasACompleteLook()
  {
    foreach (var knobs in HomeLooks.AllKnobs)
      foreach (var path in HomeLooks.AllPaths)
      {
        // Act: Its default look.
        var look = DefaultsResolver.Resolve(HomeLooks.Theme, path.Subtheme, path.Zone, knobs);

        // Assert: Nothing that realization asks for is missing.
        var missing = MissingIn(look).ToList();
        Assert.True(missing.Count == 0, $"{path} ({HomeLooks.Text(knobs)}) has no {string.Join(", ", missing)}.");
      }
  }

  /// <summary>What a look lacks.</summary>
  private static IEnumerable<string> MissingIn(ThmDefaults look)
  {
    foreach (var role in Enum.GetValues<EnSurfaceRole>())
      if (!look.Finishes.ContainsKey(role)) yield return $"finish {role}";
    foreach (var role in Enum.GetValues<EnBoundaryRole>())
      if (!look.BoundaryTypes.ContainsKey(role)) yield return $"boundary type {role}";
    foreach (var (key, type) in HomeCatalog.Shared.Assets.BoundaryTypes)
    {
      var panels = DefaultsResolver.PanelsFor(look, key, type.Kind);
      if (panels?.TwoSided is null) yield return $"two-sided panel for {key}";
      if (panels?.Fill is null) yield return $"fill for {key}";
      // Both sides of a railing look the same, so it needs no halves.
      if (type.Kind != EnBoundaryKind.Railing && panels?.Half is null) yield return $"half panel for {key}";
    }
    if (look.Mass is null) yield return "mass";
    if (look.Filler is null) yield return "filler";
    if (look.Seams?.Floor is null) yield return "floor seam";
    if (look.Seams?.Wall is null) yield return "wall seam";
    if (look.Seams?.Ceiling is null) yield return "ceiling seam";
    foreach (var (kind, role) in new[] { (EnOpeningKind.Doorway, EnBoundaryRole.InteriorWall), (EnOpeningKind.Window, EnBoundaryRole.ExteriorWall) })
      if (!look.Openings.TryGetValue(kind, out var roles) || !roles.ContainsKey(role)) yield return $"{kind} in {role}";
  }

  #endregion

  #region Models and materials

  [Fact]
  public void EverythingToBeMade_IsDescribed()
  {
    // Act: What needs a model or a texture, but whose maker is told nothing.
    var assets = HomeCatalog.Shared.Assets;
    var silent = assets.Assets.Where(pair => pair.Value.Model is not null && string.IsNullOrWhiteSpace(pair.Value.Description)).Select(pair => pair.Key)
      .Concat(assets.Materials.Where(pair => string.IsNullOrWhiteSpace(pair.Value.Description)).Select(pair => pair.Key));

    // Assert: Nothing.
    Assert.Empty(silent);
    Assert.False(string.IsNullOrWhiteSpace(assets.Description), "The style isn't described.");
  }

  [Fact]
  public void EveryModel_HasATriangleBudget()
  {
    // Arrange: Assets by the model they share.
    var assets = HomeCatalog.Shared.Assets;
    var budget = assets.Meta!.TriangleBudget;
    var models = assets.Assets.Values.Where(asset => asset.Model is not null).GroupBy(asset => asset.Model!).ToList();
    Assert.NotEmpty(models);

    // Act: Models for which no asset says a budget itself or has a tag with one.
    var without = models.Where(model => !model.Any(asset => asset.Meta?.Triangles is not null || asset.Tags.Any(budget.ContainsKey))).Select(model => model.Key).ToList();

    // Assert: None.
    Assert.True(without.Count == 0, "No budget for: " + string.Join(", ", without));
  }

  [Fact]
  public void EveryShapeFromAbove_CanBeReadAndLiesWithinItsAssetsBox()
  {
    const float tolerance = 1e-4f;
    var shaped = HomeCatalog.Shared.Assets.Assets.Where(pair => pair.Value.TopDown is not null).ToList();
    Assert.NotEmpty(shaped);
    foreach (var (key, asset) in shaped)
    {
      // Act: Read its shapes; this throws for a text that is wrong.
      var points = TopDownShapes.Parse(asset.TopDown!).SelectMany(shape => shape).ToList();

      // Assert: They don't reach out of the box.
      Assert.True(asset.Box is not null, $"{key} has a shape but no box.");
      var (min, max) = asset.Box;
      Assert.True(points.All(point => point.X >= min.X - tolerance && point.X <= max.X + tolerance && point.Y >= min.Y - tolerance
        && point.Y <= max.Y + tolerance), $"The shape of {key} reaches out of its box.");
    }
  }

  [Fact]
  public void EveryMaterial_HasAColor()
  {
    // Act: Materials without a color that can be read, and those with a color set.
    var assets = HomeCatalog.Shared.Assets;
    var wrong = assets.Materials.Where(pair => MaterialColorSets.ColorOf(assets, pair.Value, 0) is not { } color
      || !Regex.IsMatch(color, "^#([0-9A-F]{6}|[0-9A-F]{8})$")).Select(pair => pair.Key);

    // Assert: None.
    Assert.Empty(wrong);
  }

  [Fact]
  public void AllMats_GetTheirColorFromOneSet_WithTheirRoom()
  {
    // Arrange: The mats.
    var assets = HomeCatalog.Shared.Assets;
    var mats = assets.Assets.Where(pair => pair.Value.Tags.Contains("t.mat")).ToList();
    Assert.NotEmpty(mats);

    // Act/Assert: Each has only materials of the set, and shares its color with the other things in its room.
    Assert.All(mats, pair =>
    {
      Assert.Equal(EnVariantScope.Area, pair.Value.VariantScope);
      Assert.Empty(pair.Value.Variants);
      Assert.All(pair.Value.MaterialSlots, slot => Assert.Equal("bathmat", MaterialColorSets.SetOf(assets.Materials[slot.Material!])));
    });

    // Assert: The set has different colors to choose from.
    var colors = assets.ColorSets["bathmat"];
    Assert.True(colors.Count > 1 && colors.Select(color => color.Color).Distinct().Count() == colors.Count, "The same color twice, or only one.");
  }

  [Fact]
  public void WearSets_SayWhatTheirImagesShow()
  {
    // Arrange: The wear sets.
    var sets = HomeCatalog.Shared.Assets.WearSets;
    Assert.NotEmpty(sets);

    // Act/Assert: Each has a description, from which its images can be made again.
    Assert.All(sets, set => Assert.False(string.IsNullOrWhiteSpace(set.Value.Description), $"{set.Key} has no description."));
  }

  [Fact]
  public void TextureSets_HaveDifferentPictures_InTheShapeOfTheirSize()
  {
    // Arrange: The texture sets.
    const float tolerance = 0.01f;
    var sets = HomeCatalog.Shared.Assets.TextureSets;
    Assert.NotEmpty(sets);

    // Act/Assert: Several pictures, each with a description, none twice, and none stretched.
    Assert.All(sets.Values, set =>
    {
      Assert.True(set.Textures.Count > 1);
      Assert.Equal(set.Textures.Count, set.Textures.Select(texture => texture.Rect).Distinct().Count());
      Assert.All(set.Textures, texture =>
      {
        Assert.False(string.IsNullOrEmpty(texture.Description));
        Assert.Equal(1f, texture.Rect.Width * set.Size.Y / (texture.Rect.Height * set.Size.X), tolerance);
      });
    });
  }

  #endregion

  #region Selection

  [Theory]
  [InlineData("g.poi.start", "debug.poi.start")]
  [InlineData("g.poi.exit", "debug.poi.exit")]
  [InlineData("g.poi.goal", "debug.poi.goal")]
  [InlineData("g.poi.optional", "debug.poi.optional")]
  [InlineData("g.poi.solution", "debug.poi.solution")]
  public void GraphMarker_IsFoundEverywhereByItsTag(string tag, string key) =>
    AssertOnlyCandidate(new ThmQuery { Kind = EnThmAssetKind.Entity, Require = [tag] }, key);

  [Theory]
  [InlineData(EnOpeningKind.Doorway)]
  [InlineData(EnOpeningKind.Hatch)]
  public void LockMarker_IsFoundEverywhereByItsTag(EnOpeningKind kind) =>
    AssertOnlyCandidate(new ThmQuery { Kind = EnThmAssetKind.Dressing, Require = ["g.marker.lock"], Dresses = kind }, "shared.marker.lock");

  /// <summary>Assert that a query finds exactly one asset at every place, whatever the look and degeneration.</summary>
  private static void AssertOnlyCandidate(ThmQuery query, string key)
  {
    foreach (var knobs in HomeLooks.AllKnobs)
    {
      var selector = new ThemeSelector(HomeLooks.ResolverOf(knobs));
      foreach (var path in HomeLooks.AllPaths)
        foreach (var degeneration in Degenerations)
        {
          // Act: Ask for it.
          var found = selector.Candidates(query with { Path = path, Degeneration = degeneration }).Select(candidate => candidate.Key);

          // Assert: That and nothing else.
          Assert.True(found.SequenceEqual([key]), $"At {path} ({HomeLooks.Text(knobs)}, {degeneration}) found [{string.Join(", ", found)}].");
        }
    }
  }

  [Theory]
  [InlineData("t.paperholder")]
  [InlineData("t.paperroll.used")]
  [InlineData("t.paperroll.tube")]
  [InlineData("t.paperroll")]
  public void ToiletPaper_IsOnlyInBathroomsAndToilets(string role)
  {
    foreach (var knobs in HomeLooks.AllKnobs)
    {
      var selector = new ThemeSelector(HomeLooks.ResolverOf(knobs));
      foreach (var zone in HomeLooks.Zones)
      {
        // Act: Ask for it by its role, and for small things of any kind.
        bool IsFound(string tag) => selector.Candidates(new ThmQuery { Path = HomeLooks.InBlock(zone), Kind = EnThmAssetKind.Entity, Require = [tag] })
          .Any(candidate => candidate.Entry.Tags.Contains(role));

        // Assert: Both find it there, and nowhere else.
        var isExpected = zone is "bathroom" or "toilet";
        Assert.True(IsFound(role) == isExpected && IsFound("t.small") == isExpected, $"{role} in {zone} ({HomeLooks.Text(knobs)}).");
      }
    }
  }

  [Fact]
  public void Markers_AreNoClutter()
  {
    // Arrange: The markers of the graph.
    var selector = new ThemeSelector(HomeLooks.ResolverOf(HomeLooks.AllKnobs.First()));
    var markers = HomeCatalog.Shared.Assets.Assets.Where(pair => pair.Value.Tags.Any(tag => tag.StartsWith("g.poi.", StringComparison.Ordinal))).ToList();
    Assert.Equal(5, markers.Count);

    // Act/Assert: No tag of ordinary things, so a search for those never gives a marker; still the small ones can stand on furniture.
    Assert.All(markers, marker => Assert.True(marker.Value.Tags.Count == 1, $"{marker.Key} has other tags."));
    foreach (var small in new[] { "goal", "optional", "solution" })
      Assert.Equal(EnRestFaces.Bottom, AssetRules.RestFacesOf(HomeCatalog.Shared.Assets.Assets[$"debug.poi.{small}"]));
    Assert.Empty(selector.Candidates(new ThmQuery { Path = HomeLooks.InBlock("living"), Kind = EnThmAssetKind.Entity, Require = ["t.tabletop"] }));
  }

  /// <summary>Surfaces of a room, the tag of their materials and the fewest a builder should be able to choose from.</summary>
  public static TheoryData<EnSurfaceRole, string, int> RoomSurfaces => new()
  {
    { EnSurfaceRole.WallInterior, "t.wall", 3 }, { EnSurfaceRole.Floor, "t.floor", 2 }, { EnSurfaceRole.Ceiling, "t.ceiling", 1 },
    { EnSurfaceRole.WallExterior, "t.facade", 3 },
  };

  [Theory]
  [MemberData(nameof(RoomSurfaces))]
  public void EveryZone_HasFinishesToChooseFrom(EnSurfaceRole role, string tag, int fewest)
  {
    foreach (var knobs in HomeLooks.AllKnobs)
    {
      var selector = new ThemeSelector(HomeLooks.ResolverOf(knobs));
      foreach (var zone in HomeLooks.Zones)
      {
        // A place in the open has no walls and ceiling of its own.
        if (HomeLooks.Theme.Zones[zone].Enclosure == EnEnclosure.Attached && role is EnSurfaceRole.WallInterior or EnSurfaceRole.Ceiling) continue;

        // Arrange: What the zone looks like by default.
        var usual = DefaultsResolver.Resolve(HomeLooks.Theme, HomeCatalog.Block, zone, knobs).Finishes[role];

        // Act: Ask for the finishes.
        var found = selector.MaterialCandidates(new ThmQuery { Path = HomeLooks.InBlock(zone), Require = [tag] });

        // Assert: Enough, and the usual one among them.
        var place = $"{role} in {zone} ({HomeLooks.Text(knobs)}): [{string.Join(", ", found.Select(candidate => candidate.Key))}]";
        Assert.True(found.Count >= fewest, $"Too few: {place}.");
        Assert.True(found.Any(candidate => candidate.Key == usual), $"{usual} is missing: {place}.");
      }
    }
  }

  [Theory]
  [InlineData("living", "t.tile", false)]
  [InlineData("living", "t.dado", false)]
  [InlineData("living", "t.wallpaper", true)]
  [InlineData("bathroom", "t.tile", true)]
  [InlineData("bathroom", "t.wallpaper", false)]
  [InlineData("bathroom", "t.carpet", false)]
  [InlineData("stairwell", "t.dado", true)]
  [InlineData("stairwell", "t.wallpaper", false)]
  [InlineData("cellar", "t.brick", true)]
  [InlineData("cellar", "t.carpet", false)]
  public void Finishes_StayWhereTheyBelong(string zone, string tag, bool isThere)
  {
    foreach (var knobs in HomeLooks.AllKnobs)
      foreach (var degeneration in Degenerations)
      {
        // Act: Ask for a finish that is typical of some rooms.
        var query = new ThmQuery { Path = HomeLooks.InBlock(zone), Require = [tag], Degeneration = degeneration };
        var found = new ThemeSelector(HomeLooks.ResolverOf(knobs)).MaterialCandidates(query);

        // Assert: Only those rooms have it.
        Assert.True(found.Count > 0 == isThere, $"{tag} in {zone} ({HomeLooks.Text(knobs)}, {degeneration}): {found.Count} finishes.");
      }
  }

  [Theory]
  [InlineData("home.bath.shower.screen", "back", "back.left", "back.left.right", "back.right", "left", "left.right", "right")]
  [InlineData("home.bath.shower.curtain", "back", "back.left", "back.left.right", "back.right", "left", "left.right", "right")]
  [InlineData("home.bath.shower.cabin", "back", "back.left", "back.left.right", "back.right", "left", "left.right", "right")]
  [InlineData("home.bath.tub", "back", "back.left", "back.left.right", "back.right")]
  [InlineData("home.bath.toilet.highcistern", "back")]
  [InlineData("home.bath.sink.cabinet", "back")]
  [InlineData("home.bath.sink.iron", "back")]
  public void VersionsForWalls_AreNamedAfterTheirWalls(string key, params string[] expected)
  {
    // Act: All versions of an asset.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var versions = assets.Where(asset => asset.Value.VersionOf == key).ToList();

    // Assert: One for each combination of walls that matters, with a model of its own. The rest is checked in every catalog.
    Assert.Equal(expected.Select(name => $"{key}.{name}"), versions.Select(version => version.Key).Order(StringComparer.Ordinal));
    foreach (var (version, asset) in versions)
    {
      (EnThmSides Side, string Name)[] sides = [(EnThmSides.YMinus, ".back"), (EnThmSides.XMinus, ".left"), (EnThmSides.XPlus, ".right")];
      Assert.Equal(key + string.Concat(sides.Where(side => (asset.NeedsWalls & side.Side) != 0).Select(side => side.Name)), version);
      Assert.Equal(0, (int)(asset.NeedsWalls & EnThmSides.YPlus));
    }
    Assert.Equal(versions.Count + 1, versions.Select(version => version.Value.Model).Append(assets[key].Model).Distinct().Count());
  }

  [Fact]
  public void VersionsForWalls_AreThoseOfShowersSinksTubAndToilet() =>
    // Act/Assert: No other asset has any, or the test above lacks it.
    Assert.Equal(["home.bath.shower.cabin", "home.bath.shower.curtain", "home.bath.shower.screen", "home.bath.sink.cabinet", "home.bath.sink.iron", "home.bath.toilet.highcistern",
      "home.bath.tub"],
      HomeCatalog.Shared.Assets.Assets.Values.Select(asset => asset.VersionOf).OfType<string>().Distinct().Order(StringComparer.Ordinal));

  [Fact]
  public void CabinVersions_HaveOpaquePanes_AndOtherwiseTheSameSlots()
  {
    // Arrange: The cabin that stands free has clear glass only.
    var assets = HomeCatalog.Shared.Assets.Assets;
    var slots = assets["home.bath.shower.cabin"].MaterialSlots.Select(slot => slot.Slot).ToList();
    Assert.DoesNotContain("panel", slots);

    // Act/Assert: Each version has one slot more, whose material isn't transparent.
    foreach (var version in assets.Values.Where(asset => asset.VersionOf == "home.bath.shower.cabin"))
    {
      Assert.Equal([.. slots, "panel"], version.MaterialSlots.Select(slot => slot.Slot));
      Assert.DoesNotContain("opacity", HomeCatalog.Shared.Assets.Materials[version.MaterialSlots[^1].Material!].Params.Keys);
    }
  }

  [Theory]
  [InlineData("modern", "home.bath.toilet.enclosed")]
  [InlineData("old", "home.bath.toilet", "home.bath.toilet.highcistern")]
  [InlineData("soviet", "home.bath.toilet", "home.bath.toilet.highcistern")]
  public void Toilets_ShowTheirCistern_OnlyInTheOlderEras(string era, params string[] expected)
  {
    foreach (var knobs in HomeLooks.AllKnobs.Where(knobs => knobs[HomeLooks.Era] == era))
      foreach (var zone in new[] { "bathroom", "toilet" })
      {
        // Act: What a builder may choose from.
        var found = new ThemeSelector(HomeLooks.ResolverOf(knobs)).Candidates(new ThmQuery
        {
          Kind = EnThmAssetKind.Entity, Path = HomeLooks.InBlock(zone), Require = ["t.toilet"],
        });

        // Assert: A modern one has its cistern enclosed; the others are old or soviet.
        Assert.True(found.Select(candidate => candidate.Key).Order(StringComparer.Ordinal).SequenceEqual(expected),
          $"{zone} ({HomeLooks.Text(knobs)}): {string.Join(", ", found.Select(candidate => candidate.Key))}");
      }
  }

  [Theory]
  [InlineData("modern", false, false)]
  [InlineData("old", true, true)]
  [InlineData("soviet", true, false)]
  public void FreestandingTub_IsNotInModernHomes_AndPreferredOnlyInOldOnes(string era, bool isThere, bool isPreferred)
  {
    foreach (var knobs in HomeLooks.AllKnobs.Where(knobs => knobs[HomeLooks.Era] == era))
    {
      // Act: What a builder may choose from.
      var found = new ThemeSelector(HomeLooks.ResolverOf(knobs)).Candidates(new ThmQuery
      {
        Kind = EnThmAssetKind.Entity, Path = HomeLooks.InBlock("bathroom"), Require = ["t.tub"],
      });

      // Assert: The built-in tub always; the freestanding one beside it only in older homes, and more likely only in old ones.
      string[] expected = isThere ? ["home.bath.tub", "home.bath.tub.freestanding"] : ["home.bath.tub"];
      Assert.True(found.Select(candidate => candidate.Key).Order(StringComparer.Ordinal).SequenceEqual(expected),
        $"{HomeLooks.Text(knobs)}: {string.Join(", ", found.Select(candidate => candidate.Key))}");
      if (!isThere) continue;
      var (builtIn, freestanding) = (found.Single(candidate => candidate.Key == expected[0]), found.Single(candidate => candidate.Key == expected[1]));
      Assert.True(freestanding.Weight > builtIn.Weight == isPreferred, $"{HomeLooks.Text(knobs)}: {freestanding.Weight} and {builtIn.Weight}.");
    }
  }

  [Theory]
  [InlineData("modern", false)]
  [InlineData("old", true)]
  [InlineData("soviet", true)]
  public void IronSink_IsOnlyInOlderHomes_AndPreferredThere(string era, bool isThere)
  {
    foreach (var knobs in HomeLooks.AllKnobs.Where(knobs => knobs[HomeLooks.Era] == era))
    {
      // Act: What a builder may choose from.
      var found = new ThemeSelector(HomeLooks.ResolverOf(knobs)).Candidates(new ThmQuery
      {
        Kind = EnThmAssetKind.Entity, Path = HomeLooks.InBlock("bathroom"), Require = ["t.sink"],
      });
      var iron = found.Where(candidate => candidate.Key == "home.bath.sink.iron").ToList();

      // Assert: Not in modern homes; in the others the most likely sink. The one on a pedestal is everywhere.
      Assert.Contains(found, candidate => candidate.Key == "home.bath.sink");
      Assert.True(iron.Count == (isThere ? 1 : 0), $"{HomeLooks.Text(knobs)}: {string.Join(", ", found.Select(candidate => candidate.Key))}");
      Assert.All(iron, it => Assert.Equal(found.Max(candidate => candidate.Weight), it.Weight));
      Assert.All(iron, it => Assert.Single(found, candidate => candidate.Weight >= it.Weight));
    }
  }

  [Fact]
  public void Bidets_AreOnlyInRichHomes_TheHungOneWhereTheHungToiletIs()
  {
    foreach (var knobs in HomeLooks.AllKnobs)
    {
      // Act: The bidets and toilets a builder may choose from.
      IReadOnlyList<ThmAsset> Find(string role) => new ThemeSelector(HomeLooks.ResolverOf(knobs)).Candidates(new ThmQuery
      {
        Kind = EnThmAssetKind.Entity, Path = HomeLooks.InBlock("bathroom"), Require = [role],
      }).Select(candidate => candidate.Entry).ToList();
      var (bidets, toilets) = (Find("t.bidet"), Find("t.toilet"));

      // Assert: None in other homes; in rich ones there is one to match each toilet.
      if (knobs[HomeLooks.Wealth] != "rich") Assert.Empty(bidets);
      else
        Assert.All(toilets, toilet => Assert.Contains(bidets, bidet => bidet.Tags.Contains("t.bidet.hung") == toilet.Tags.Contains("t.toilet.hung")));
    }
  }

  [Theory]
  [InlineData("modern", false)]
  [InlineData("old", false)]
  [InlineData("soviet", true)]
  public void BalconyFloor_IsTiled_OrBareInTheSovietEra(string era, bool mayBeBare)
  {
    foreach (var knobs in HomeLooks.AllKnobs.Where(knobs => knobs[HomeLooks.Era] == era))
    {
      // Act: The usual floor of a balcony, and what a builder may choose from.
      var assets = HomeCatalog.Shared.Assets;
      var usual = DefaultsResolver.Resolve(HomeLooks.Theme, HomeCatalog.Block, "balcony", knobs).Finishes[EnSurfaceRole.Floor];
      var found = new ThemeSelector(HomeLooks.ResolverOf(knobs)).MaterialCandidates(new ThmQuery { Path = HomeLooks.InBlock("balcony"), Require = ["t.floor"] });

      // Assert: Tiles by default; otherwise only tiles, and in one era also concrete, which then is the most likely.
      Assert.Contains("t.tile", assets.Materials[usual].Tags);
      Assert.All(found, candidate => Assert.True(candidate.Entry.Tags.Contains("t.tile") || (mayBeBare && candidate.Entry.Tags.Contains("t.concrete")),
        $"{candidate.Key} ({HomeLooks.Text(knobs)})."));
      if (mayBeBare) Assert.Contains("t.concrete", found.MaxBy(candidate => candidate.Weight)!.Entry.Tags);
    }
  }

  [Fact]
  public void ModelMaterials_AreNoFinishes()
  {
    // Arrange: What the default look uses for surfaces, and the tags to ask for them.
    var finishes = HomeCatalog.Shared.Assets.Materials.Where(pair => pair.Key.StartsWith("home.fin.", StringComparison.Ordinal)).ToList();
    var others = HomeCatalog.Shared.Assets.Materials.Where(pair => !pair.Key.StartsWith("home.fin.", StringComparison.Ordinal)).ToList();
    string[] surfaces = ["t.wall", "t.floor", "t.ceiling", "t.facade", "t.roof", "t.underside", "t.mass", "t.railing"];

    // Act/Assert: Every finish says which surface it is for; the materials of models never do.
    Assert.All(finishes, pair => Assert.True(pair.Value.Tags.Intersect(surfaces).Any(), $"{pair.Key} is for no surface."));
    Assert.All(others, pair => Assert.False(pair.Value.Tags.Intersect(surfaces).Any(), $"{pair.Key} is offered as a finish."));
  }

  #endregion
}
