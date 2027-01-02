using System.Numerics;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Tests.Helpers;
using static System.FormattableString;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Tests of <see cref="MapCatalogChecks"/>, the stage of <see cref="MapValidator"/> that compares a map with its theme catalog: each breaks
/// one thing in a sound map or its catalog and expects exactly the issues of that.
/// </summary>
public sealed class MapCatalogChecksTests
{
  #region Helpers

  /// <summary>Ids of the openings of <see cref="House"/>, all in its wall: a door and window that take their theme's default, two joined windows,
  /// and a door with its own asset.</summary>
  private const int Door = 1, Window = 2, RowMin = 3, RowMax = 4, OwnDoor = 5;

  /// <summary>Ids of the areas of <see cref="House"/>: a room of the stronger theme on side A of the wall, one of the other on side B.</summary>
  private const int Room = 1, OtherRoom = 2;

  /// <summary>Id of the chair, the first entity; the second is a reservation.</summary>
  private const int Chair = 1;

  /// <summary>Clear height left by the insets of a door with <see cref="Catalog.WideDoor"/>, which start 0.2 m up.</summary>
  private static readonly LilInset OwnDoorInset = new(0.1f, 0.2f, 0.1f, 0.1f);

  /// <summary>The frame of that door: none at the bottom.</summary>
  private static readonly LilInset OwnDoorFrame = OwnDoorInset with { MinV = 0f };

  /// <summary>A realized map of two rooms with floors, whose wall on plane Y = 0 holds the openings.</summary>
  private static ThemePlan House(ThmCatalog catalog)
  {
    var plan = new ThemePlan(catalog).Split(EnDimension.Y, Catalog.Main, Catalog.Other);
    plan.Fill(EnDimension.Z, 0, -8, -8, 16, 16, plan.Slab).Fill(EnDimension.Y, 0, -8, 0, 16, 4, plan.Wall);
    var doorInset = new LilInset(0.1f, 2 - DebugOpenings.DoorClearHeight - 0.1f, 0.1f, 0.1f);
    plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with
    {
      Inset = doorInset, Frame = doorInset with { MinV = 0f }, FrameProtrusion = DebugOpenings.FrameProtrusion,
    });
    // A lone window, and two joined ones without a frame where they meet.
    foreach (var (u, minU, maxU) in new[] { (2, 0.05f, 0.05f), (4, 0.05f, 0f), (5, 0f, 0.05f) })
      plan.Open(new LilFaceRect(EnDimension.Y, 0, u, 1, 1, 1), EnOpeningKind.Window,
        spec => spec with
        {
          Inset = new LilInset(minU, 0.05f, maxU, 0.05f), Frame = new LilInset(minU, 0.05f, maxU, 0.05f), FrameProtrusion = DebugOpenings.FrameProtrusion,
        });
    plan.Join(RowMin, RowMax);
    plan.Open(new LilFaceRect(EnDimension.Y, 0, 7, 0, 1, 2), change: spec => spec with
    {
      Asset = Catalog.WideDoor, Front = EnFaceSide.B, Inset = OwnDoorInset, Frame = OwnDoorFrame,
    });

    // The chair's type comes from the debug catalog, which has it whatever a test changes; a reservation isn't in any.
    var chair = CatalogEntries.AddEntityType(plan.Editor, DebugThemeCatalogShared, DebugKeys.Chair);
    RealizerMaps.Add(plan.Editor, EnEntityKind.Prop, chair, new(-4.5f, -4.5f, 0), new(-5, -5, 0), EnMount.Floor);
    var reserve = RealizerMaps.AddType(plan.Editor, "reserve.test", new(-0.3f, -0.3f, 0.2f), new(0.3f, 0.3f, 0.8f), EnOccupancy.Body);
    RealizerMaps.Add(plan.Editor, EnEntityKind.Reserve, reserve, new(-2.5f, -4.5f, 0), new(-3, -5, 0), EnMount.None);
    return plan.Realize();
  }

  /// <summary>The debug catalog.</summary>
  private static ThmCatalog DebugThemeCatalogShared => DebugThemeCatalog.Shared;

  /// <summary>Validate a map against a catalog, without a cap.</summary>
  private static LilResult Validate(LilMap map, ThmCatalog? catalog) => new MapValidator(map, CnfValidMapOpt.Default with { MaxIssuesPerCode = 0 }, catalog).Validate();

  /// <summary>Assert that a house has exactly some issues after a change.</summary>
  /// <param name="change">Breaks the map.</param>
  /// <param name="changeCatalog">Breaks the catalog before the house is built with it.</param>
  /// <param name="expected">The issues, in order.</param>
  private static void AssertIssues(Action<ThemePlan>? change, Action<Catalog>? changeCatalog, params (EnIssueSeverity Severity, EnIssueCode Code, string Message)[] expected)
  {
    // Arrange: The house and its catalog.
    var parts = new Catalog();
    changeCatalog?.Invoke(parts);
    var catalog = parts.Create();
    var plan = House(catalog);
    change?.Invoke(plan);

    // Act: Validate it.
    var result = Validate(plan.Map, catalog);

    // Assert: These issues and no others.
    static string Join(IEnumerable<string> lines) => string.Join("\n", lines);
    Assert.Equal(Join(expected.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}")),
      Join(result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}")));
  }

  /// <summary>Assert one error after a change of the map.</summary>
  private static void AssertError(EnIssueCode code, string message, Action<ThemePlan> change, Action<Catalog>? changeCatalog = null) =>
    AssertIssues(change, changeCatalog, (EnIssueSeverity.Error, code, message));

  /// <summary>Assert one warning after a change of the map.</summary>
  private static void AssertWarning(EnIssueCode code, string message, Action<ThemePlan> change, Action<Catalog>? changeCatalog = null) =>
    AssertIssues(change, changeCatalog, (EnIssueSeverity.Warning, code, message));

  /// <summary>An opening of a plan.</summary>
  private static LilOpening OpeningOf(ThemePlan plan, int id) => plan.Map.Openings[id - 1];

  #endregion

  #region Stage

  /// <summary>When the stage runs, and what it leaves alone.</summary>
  public sealed class StageTests
  {
    [Fact]
    public void SoundMap_HasNoIssues_AndStaysAsItIs()
    {
      // Arrange: The house, and a copy.
      var plan = House(Catalog.Shared);
      var copy = WorldCopy.Copy(new LilWorld { Map = plan.Map })!.Map;

      // Act/Assert: Clean, and only read.
      IssueAssert.Clean(Validate(plan.Map, Catalog.Shared));
      DeepAssert.Equal(copy, plan.Map);
    }

    [Theory]
    [InlineData(true, false, 4)]
    [InlineData(false, false, 3)]
    [InlineData(true, true, 3)]
    public void Stage_RunsWithACatalog_AfterStagesWithoutErrors(bool hasCatalog, bool isBroken, int expected)
    {
      // Arrange: A house with a finish the catalog lacks, and with a rule of the map itself broken.
      var plan = House(Catalog.Shared);
      plan.Editor.AddFinish("gone");
      if (isBroken) plan.Map.Areas[0].Degeneration = -1;
      var stages = 0;
      var validator = new MapValidator(plan.Map, CnfValidMapOpt.Default, hasCatalog ? Catalog.Shared : null) { AfterStageHook = stage => stages = stage };

      // Act: Validate it.
      var result = validator.Validate();

      // Assert: How far it came, and the finish only reported by the last stage.
      Assert.Equal(expected, stages);
      Assert.Equal(expected == 4, result.Issues.Any(issue => issue.Code == EnIssueCode.MapFinishUnknown));
    }

    [Fact]
    public void BrokenCatalog_IsReported_NotThrown()
    {
      // Arrange: Catalogs without anything, without assets, and with assets that lack all fields.
      var full = new Catalog();
      var hollow = new Catalog();
      foreach (var key in hollow.Assets.Keys.ToList()) hollow.Change(key, asset => new ThmAsset { Kind = asset.Kind });
      ThmCatalog[] catalogs =
      [
        ThmCatalog.CreateUnchecked(new ThmAssets(), new ThmDegeneration(), []), ThmCatalog.CreateUnchecked(new ThmAssets(), new ThmDegeneration(), full.Themes),
        hollow.Create(),
      ];
      var plan = House(Catalog.Shared);
      foreach (var catalog in catalogs)
      {
        // Act/Assert: Errors, no exception.
        IssueAssert.Failure(Validate(plan.Map, catalog));
      }
    }

    [Fact]
    public void CancelledToken_Throws()
    {
      // Arrange: A token canceled when the last stage starts.
      var plan = House(Catalog.Shared);
      using var source = new CancellationTokenSource();
      var validator = new MapValidator(plan.Map, CnfValidMapOpt.Default, Catalog.Shared) { AfterStageHook = stage => { if (stage == 3) source.Cancel(); } };

      // Act/Assert: It stops.
      Assert.Throws<OperationCanceledException>(() => validator.Validate(source.Token));
    }

    [Fact]
    public void PlaceholderMaps_FitTheDebugCatalog()
    {
      foreach (var seed in Enumerable.Range(0, 20))
      {
        // Arrange/Act: A completed placeholder map.
        var world = RealizerMaps.CompletedWorld(seed);

        // Assert: Nothing to report.
        IssueAssert.Clean(Validate(world.Map, DebugThemeCatalogShared));
      }
    }
  }

  #endregion

  #region Areas

  /// <summary>Theme paths.</summary>
  public sealed class AreaTests
  {
    /// <summary>Set the path of the first room.</summary>
    private static Action<ThemePlan> Path(string? theme, string? subtheme = null, string? zone = null) => plan =>
    {
      var area = plan.Map.Areas[Room - 1];
      (area.Theme, area.Subtheme, area.Zone) = (Id(theme), Id(subtheme), Id(zone));

      int Id(string? key) => key is null ? 0 : plan.Editor.Intern(key);
    };

    [Fact]
    public void LeafWithoutATheme_IsAnError() =>
      AssertError(EnIssueCode.MapAreaThemeMissing, "Area 1 has no theme, and neither has any area above it.", Path(null));

    [Fact]
    public void ReservedLeafWithoutATheme_AndAParentWithout_AreFine() => AssertIssues(plan =>
    {
      // A child that has its own theme, and a reserved one.
      Path(null)(plan);
      plan.Area(new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 8, 16)), parent: Room);
      plan.Area(new LilBox(new LilPoint(-8, -8, 7), new LilPoint(1, 1, 1)), theme: null, parent: Room, role: EnAreaRole.Reserved);
    }, null);

    [Fact]
    public void UnknownNames_AreErrors()
    {
      AssertError(EnIssueCode.MapAreaThemeUnknown, "Area 1 has theme \"gone\", but the catalog has none of that key.", Path("gone"));
      AssertError(EnIssueCode.MapAreaThemeUnknown, "Area 1 has subtheme \"gone\", but theme \"test\" has none of that key.", Path(Catalog.Main, "gone"));
      AssertError(EnIssueCode.MapAreaThemeUnknown, "Area 1 has zone \"gone\", but theme \"test\" has none of that key.", Path(Catalog.Main, Catalog.Flat, "gone"));
    }

    [Fact]
    public void UnknownThemeOfAParent_IsReportedThereOnly() => AssertError(EnIssueCode.MapAreaThemeUnknown,
      "Area 1 has theme \"gone\", but the catalog has none of that key.", plan =>
      {
        Path("gone")(plan);
        plan.Area(new LilBox(new LilPoint(-8, -8, -8), new LilPoint(16, 8, 16)), theme: null, parent: Room);
      });

    [Fact]
    public void ZoneTheSubthemeDoesntAllow_IsAnError()
    {
      // A subtheme with a list of zones.
      static void Strict(Catalog catalog) => catalog.MoreSubthemes["strict"] = new ThmSubtheme { Name = "Strict", Zones = [Catalog.Balcony] };
      AssertError(EnIssueCode.MapAreaZoneNotAllowed, "Area 1 has zone \"bath\", which subtheme \"strict\" of theme \"test\" doesn't allow.",
        Path(Catalog.Main, "strict", Catalog.Bath), Strict);
      AssertIssues(Path(Catalog.Main, Catalog.Flat, Catalog.Bath), Strict);
    }

    [Fact]
    public void ZoneWithoutASubtheme_IsAnError_WhenTheThemeHasSubthemes() => AssertError(EnIssueCode.MapAreaZoneNotAllowed,
      "Area 1 has zone \"bath\" without a subtheme, but theme \"test\" has subthemes.", Path(Catalog.Main, null, Catalog.Bath));
  }

  #endregion

  #region Entities, pieces and finishes

  /// <summary>What names an asset or a material.</summary>
  public sealed class KeyTests
  {
    /// <summary>The chair's type.</summary>
    private static LilEntityType TypeOf(ThemePlan plan) => plan.Map.EntityTypes[plan.Map.Entities[Chair - 1].Type];

    /// <summary>Give the chair's type another box.</summary>
    private static void SetBox(ThemePlan plan, Vector3 min, Vector3 max)
    {
      TypeOf(plan).Box = new(min, max);
    }

    [Theory]
    [InlineData("gone")]
    [InlineData(DebugKeys.Lock)]
    public void EntityTypeThatIsNoEntityAsset_IsAnError_Once(string key) => AssertError(EnIssueCode.MapEntityTypeNotInCatalog,
      $"Entity type 1 \"{key}\" (first used by entity 1) is no entity asset of the catalog.", plan =>
      {
        // Two entities of the type, whose pieces show it too.
        var type = plan.Map.Entities[Chair - 1].Type;
        RealizerMaps.Add(plan.Editor, EnEntityKind.Prop, type, new(-6.5f, -4.5f, 0), new(-7, -5, 0), EnMount.Floor);
        TypeOf(plan).Key = plan.Editor.Intern(key);
        foreach (var piece in plan.Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Entity)) piece.AssetKey = TypeOf(plan).Key;
      });

    [Fact]
    public void EntityTypeUnlikeItsAsset_IsAnError()
    {
      // Arrange: Texts of the asset's box.
      var asset = DebugThemeCatalogShared.Assets.Assets[DebugKeys.Chair];
      var (min, max) = asset.Box!;
      var higher = max with { Z = max.Z + 0.1f };

      // Act/Assert: Another box; another occupancy; a difference within rounding.
      AssertError(EnIssueCode.MapEntityTypeDiffers,
        Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the box {min}..{higher}, its asset {min}..{max}."),
        plan => SetBox(plan, min, higher));
      AssertError(EnIssueCode.MapEntityTypeDiffers, $"Entity type 1 \"{DebugKeys.Chair}\" has occupancy Surface, its asset Body.",
        plan => TypeOf(plan).Occupancy = EnOccupancy.Surface);
      AssertIssues(plan => TypeOf(plan).Box = TypeOf(plan).Box with { Max = max with { Z = max.Z + 0.0005f } }, null);

      // Act/Assert: The right box, but another map collision box, at either corner.
      AssertError(EnIssueCode.MapEntityTypeDiffers,
        Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the map collision boxes [{min}..{higher}], its asset []."),
        plan => TypeOf(plan).MapCollisions = [new(min, higher)]);
      AssertError(EnIssueCode.MapEntityTypeDiffers,
        Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the map collision boxes [{min}..{max}, {min}..{higher} clear], its asset []."),
        plan => TypeOf(plan).MapCollisions = [new(min, max), new(min, higher, true)]);

      // Act/Assert: The right corners, but solid in the map and clear in the catalog.
      AssertError(EnIssueCode.MapEntityTypeDiffers,
        Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the map collision boxes [{min}..{higher}], its asset [{min}..{higher} clear]."),
        plan => TypeOf(plan).MapCollisions = [new(min, higher)],
        catalog => catalog.Assets[DebugKeys.Chair] = asset with { MapCollisions = [new(min, higher, true)] });

      // Act/Assert: Either corner, on every axis; a lower bottom would reach through the floor, which is another error.
      foreach (var step in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
      {
        var (low, high) = (min - 0.1f * step, max + 0.1f * step);
        AssertError(EnIssueCode.MapEntityTypeDiffers,
          Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the box {min}..{high}, its asset {min}..{max}."),
          plan => SetBox(plan, min, high));
        if (step == Vector3.UnitZ) continue;
        AssertError(EnIssueCode.MapEntityTypeDiffers,
          Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the box {low}..{max}, its asset {min}..{max}."),
          plan => SetBox(plan, low, max));
      }
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void VariantTheAssetLacks_IsAnError(int variant, bool isKnown)
    {
      // Arrange: A chair with two looks besides its base look.
      static void Looks(Catalog catalog) => catalog.Change(DebugKeys.Chair, asset => asset with { Variants = [new ThmVariant(), new ThmVariant()] });
      void Choose(ThemePlan plan) => plan.Map.Entities[Chair - 1].Variant = variant;

      // Act/Assert: Looks are numbered from 1.
      if (isKnown) AssertIssues(Choose, Looks);
      else AssertError(EnIssueCode.MapEntityVariantUnknown, $"Entity 1 has Variant 3, but \"{DebugKeys.Chair}\" has 2 besides its base look 0.", Choose, Looks);
    }

    [Theory]
    [InlineData("t.held", true)]
    [InlineData("t.other", false)]
    public void HeldEntityWithoutTheTagOfItsHold_IsAnError(string tag, bool isTaken)
    {
      // Arrange: The chair holds a second chair above its seat; the catalog says what it takes.
      const int held = 3; // after the chair and a reservation
      var box = DebugThemeCatalogShared.Assets.Assets[DebugKeys.Chair].Box!;
      var hold = new Vector3(0f, 0f, box.Max.Z);
      void Takes(Catalog catalog) => catalog.Change(DebugKeys.Chair, asset => asset with { Tags = [.. asset.Tags, "t.held"], Holds = [new ThmHold { Position = hold, Takes = tag }] });
      void Put(ThemePlan plan)
      {
        var chair = plan.Map.Entities[Chair - 1];
        plan.Map.EntityTypes[chair.Type].Holds.Add(hold);
        var id = plan.Editor.AddEntity(new LilEntitySpec
        {
          Kind = chair.Kind, Type = chair.Type, SpaceId = chair.SpaceId, Position = StackingRules.HoldPosition(chair, hold), Rotation = chair.Rotation, Anchor = chair.Anchor,
          Support = chair.Id, Hold = 0,
        });
        Assert.Equal(held, id);
        plan.Realize();
      }

      // Act/Assert: Only what has the tag may be there.
      if (isTaken) AssertIssues(Put, Takes);
      else AssertError(EnIssueCode.MapEntityHoldInvalid, $"Entity {held} \"{DebugKeys.Chair}\" is held at hold 0 of entity {Chair}, which takes only what has the tag {tag}.", Put, Takes);

      // Act/Assert: Without that the asset has a hold, and the type in the map none.
      AssertError(EnIssueCode.MapEntityTypeDiffers,
        Invariant($"Entity type 1 \"{DebugKeys.Chair}\" has the holds [], its asset [{hold}]."), _ => { }, Takes);
    }

    [Theory]
    [InlineData(EnThmSides.None, null)]
    [InlineData(EnThmSides.YMinus, null)]
    [InlineData(EnThmSides.YPlus, EnThmSides.YPlus)]
    [InlineData(EnThmSides.YMinus | EnThmSides.XMinus, EnThmSides.XMinus)]
    public void VersionWithoutAWallItNeeds_IsAWarning(EnThmSides needed, EnThmSides? missing)
    {
      // Arrange: The catalog says that the chair needs walls; a second chair, with its back to the wall of the house, beside the openings.
      void Needs(Catalog catalog) => catalog.Change(DebugKeys.Chair, asset => asset with { NeedsWalls = needed });
      var back = DebugThemeCatalogShared.Assets.Assets[DebugKeys.Chair].Box!.Min.Y;
      static string Message(int id, EnThmSides needed, EnThmSides missing) =>
        $"Entity {id} \"{DebugKeys.Chair}\" needs a wall at its side {needed}, but touches none at {missing}.";
      void MoveToWall(ThemePlan plan)
      {
        // Realized anew, so the piece moves along.
        (plan.Map.Entities[Chair - 1].Position, plan.Map.Entities[Chair - 1].Anchor) = (new Vector3(-4.5f, -back, 0f), new LilPoint(-5, 0, 0));
        plan.Realize();
      }

      // Act/Assert: Each wall it needs has to be there; the message names those that aren't.
      if (missing is { } side) AssertWarning(EnIssueCode.MapEntityWallMissing, Message(Chair, needed, side), MoveToWall, Needs);
      else AssertIssues(MoveToWall, Needs);

      // Act/Assert: In the middle of the room there is none.
      if (needed != EnThmSides.None) AssertWarning(EnIssueCode.MapEntityWallMissing, Message(Chair, needed, needed), _ => { }, Needs);
    }

    [Fact]
    public void PieceOfAnUnknownAsset_IsAnError_AndAStandInAWarning()
    {
      // Arrange: Three pieces show the same key, the first of them at index 4.
      static void Show(ThemePlan plan, string key)
      {
        foreach (var index in new[] { 4, 5, 9 }) plan.Map.Pieces[index].AssetKey = plan.Editor.Intern(key);
      }

      // Act/Assert: One issue for all three.
      AssertError(EnIssueCode.MapPieceAssetUnknown, "3 piece(s) show \"gone\", which is no asset of the catalog, first piece 4.", plan => Show(plan, "gone"));
      AssertWarning(EnIssueCode.MapPieceAssetUnknown,
        "3 piece(s) stand in for something the catalog lacks, first piece 4 (on faces Z 0 at (-4, -8)).", plan => Show(plan, DebugKeys.Missing));

      // Act/Assert: A piece that comes from nothing is named by its place.
      var position = new Vector3(-1.5f, -2.5f, 0.5f);
      AssertWarning(EnIssueCode.MapPieceAssetUnknown, Invariant($"1 piece(s) stand in for something the catalog lacks, first piece 4 (at {position})."),
        plan => plan.Map.Pieces[4] = new LilPiece { AssetKey = plan.Editor.Intern(DebugKeys.Missing), SpaceId = 1, Position = position });
    }

    [Fact]
    public void FinishThatIsNoMaterial_IsAnError() => AssertIssues(plan =>
    {
      plan.Editor.AddFinish("gone.paint");
      plan.Editor.AddFinish(Catalog.Tiles);
    }, null, (EnIssueSeverity.Error, EnIssueCode.MapFinishUnknown, $"Finish {FinishCount()} \"gone.paint\" is no material of the catalog."));

    [Fact]
    public void FinishWithAColorSet_IsAnError() => AssertIssues(plan => plan.Editor.AddFinish("terry"), catalog =>
    {
      catalog.ColorSets["towels"] = [new ThmColor { Color = "#102030" }];
      catalog.ColorSetMaterials["terry"] = "towels";
    }, (EnIssueSeverity.Error, EnIssueCode.MapFinishColorSet,
      $"Finish {FinishCount()} \"terry\" has the color set \"towels\", but walls and floors need one color."));

    [Fact]
    public void FinishWithATextureSet_IsAnError() => AssertIssues(plan => plan.Editor.AddFinish("paper"), catalog =>
    {
      catalog.TextureSets["label"] = new ThmTextureSet
      {
        Image = new ThmPixelSize(8, 8), Size = System.Numerics.Vector2.One, Textures = [new ThmTexture { Rect = new ThmPixelRect(0, 0, 8, 8) }],
      };
      catalog.TextureSetMaterials["paper"] = "label";
    }, (EnIssueSeverity.Error, EnIssueCode.MapFinishTextureSet,
      $"Finish {FinishCount()} \"paper\" has the texture set \"label\", but walls and floors can't show single pictures."));

    /// <summary>Number of finishes the house has, so the index of the next one.</summary>
    private static int FinishCount() => House(Catalog.Shared).Map.Finishes.Count;
  }

  #endregion

  #region Openings

  /// <summary>Assets, frames and dressings of openings, and the side that decides.</summary>
  public sealed class OpeningTests
  {
    /// <summary>Give the last door another asset.</summary>
    private static Action<ThemePlan> Asset(string key, LilInset? inset = null, EnFaceSide front = EnFaceSide.B, LilInset? frame = null) => plan =>
    {
      var opening = OpeningOf(plan, OwnDoor);
      (opening.Asset, opening.Inset, opening.Frame, opening.Front) = (plan.Editor.Intern(key), inset ?? OwnDoorInset, frame ?? OwnDoorFrame, front);
    };

    [Theory]
    [InlineData("gone")]
    [InlineData(DebugKeys.Lock)]
    public void AssetThatIsNoOpening_IsAnError(string key) =>
      AssertError(EnIssueCode.MapOpeningAssetMisfit, $"Opening 5: its asset \"{key}\" is no opening asset of the catalog.", Asset(key));

    [Fact]
    public void AssetForAnotherKindOrWall_IsAnError()
    {
      // Act/Assert: A door that can only be an arch, and one that can only stand in a railing.
      AssertError(EnIssueCode.MapOpeningAssetMisfit, $"Opening 5: its asset \"{Catalog.WideDoor}\" can't be a Doorway in a Wall.", _ => { }, FitsOnly(EnOpeningKind.Arch, EnBoundaryKind.Wall));
      AssertError(EnIssueCode.MapOpeningAssetMisfit, $"Opening 5: its asset \"{Catalog.WideDoor}\" can't be a Doorway in a Wall.", _ => { }, FitsOnly(EnOpeningKind.Doorway, EnBoundaryKind.Railing));

      static Action<Catalog> FitsOnly(EnOpeningKind kind, EnBoundaryKind boundary) => catalog => catalog.Change(Catalog.WideDoor,
        asset => asset with { Fits = new ThmFits { Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [kind] = [boundary] } } });
    }

    [Fact]
    public void AssetDeeperThanTheWall_IsAnError() => AssertError(EnIssueCode.MapOpeningAssetMisfit,
      $"Opening 5: its asset \"{Catalog.WideDoor}\" is too deep for a thickness of 0.2 m.", _ => { }, catalog => catalog.Change(Catalog.WideDoor, asset => asset with { Depth = 0.25f }));

    [Fact]
    public void ClearAreaOfAnotherSize_IsAnError()
    {
      // Act/Assert: Narrower, and higher.
      AssertError(EnIssueCode.MapOpeningClearDiffers, $"Opening 5: its Inset leaves 0.7 × 1.7 m, but its asset \"{Catalog.WideDoor}\" is 0.8 × 1.7 m.",
        Asset(Catalog.WideDoor, OwnDoorInset with { MinU = 0.2f }));
      AssertError(EnIssueCode.MapOpeningClearDiffers, $"Opening 5: its Inset leaves 0.8 × 1.8 m, but its asset \"{Catalog.WideDoor}\" is 0.8 × 1.7 m.",
        Asset(Catalog.WideDoor, OwnDoorInset with { MinV = 0.1f }));
    }

    [Fact]
    public void FrameWithoutRoom_IsAnError()
    {
      // Act/Assert: On either side, and at the top.
      Expect("MinU", OwnDoorInset with { MinU = 0.05f, MaxU = 0.15f });
      Expect("MaxU", OwnDoorInset with { MinU = 0.15f, MaxU = 0.05f });
      Expect("MaxV", OwnDoorInset with { MinV = 0.25f, MaxV = 0.05f });

      static void Expect(string edge, LilInset inset) => AssertError(EnIssueCode.MapOpeningFrameUnfit,
        $"Opening 5: its Inset has no room for the frame of its asset \"{Catalog.WideDoor}\" beside what the walls and slabs around cover: {edge} 0.05 < 0 + 0.1.",
        Asset(Catalog.WideDoor, inset, frame: default(LilInset))); // that the map has no frame isn't said as well
    }

    [Fact]
    public void FrameBesideAWall_NeedsRoomForBoth() => AssertError(EnIssueCode.MapOpeningFrameUnfit,
      $"Opening 5: its Inset has no room for the frame of its asset \"{Catalog.WideDoor}\" beside what the walls and slabs around cover: MinU 0.1 < 0.1 + 0.1.",
      plan => plan.Fill(EnDimension.X, 7, 0, 0, 2, 2, plan.Wall));

    [Fact]
    public void UnevenFrame_SwapsItsSides_WhenTheDoorIsSeenFromTheOtherSide()
    {
      // Act/Assert: A door with a narrow jamb of 0.05 m and a wide one of 0.2 m, with 0.1 m and 0.2 m beside its clear area.
      var inset = new LilInset(0.1f, 0.1f, 0.2f, 0.1f);
      AssertIssues(Asset(Catalog.LeftDoor, inset, frame: new LilInset(0.05f, 0f, 0.2f, 0.1f)), null);
      AssertError(EnIssueCode.MapOpeningFrameUnfit,
        $"Opening 5: its Inset has no room for the frame of its asset \"{Catalog.LeftDoor}\" beside what the walls and slabs around cover: MinU 0.1 < 0 + 0.2.",
        Asset(Catalog.LeftDoor, inset, EnFaceSide.A, new LilInset(0.05f, 0f, 0.2f, 0.1f)));
    }

    [Fact]
    public void DoorStartingBelowTheFloorsTop_IsFine_ButAWindowsFrameNeedsRoom()
    {
      // Act/Assert: A frame without a lower edge has nothing to fit there. The door is high enough to be walked through above the floor.
      AssertIssues(Asset(Catalog.WideDoor, OwnDoorInset with { MinV = 0.05f, MaxV = 0.15f }),
        catalog => catalog.Change(Catalog.WideDoor, asset => asset with { Clear = new ThmClear(0.8f, 1.8f) }));
      // A slab under the window's sill.
      AssertWarning(EnIssueCode.MapOpeningFrameUnfit,
        $"Opening 2: its Inset has no room for the frame of its default asset \"{DebugKeys.Window}\" beside what the walls and slabs around cover: MinV 0.1 < 0.1 + 0.05.",
        plan =>
        {
          (OpeningOf(plan, Window).Inset, OpeningOf(plan, Window).Frame) = (new LilInset(0.05f, 0.1f, 0.05f, 0f), new LilInset(0.05f, 0.05f, 0.05f, 0f));
          plan.Fill(EnDimension.Z, 1, 2, 0, 1, 1, plan.Slab);
        }, catalog => catalog.Change(DebugKeys.Window, asset => asset with { Frame = asset.Frame!.Value with { MaxV = 0f } }));
    }

    [Fact]
    public void DefaultThatDoesntFit_IsOnlyAWarning()
    {
      // Act/Assert: Another clear size; a wrong kind.
      AssertWarning(EnIssueCode.MapOpeningClearDiffers, $"Opening 2: its Inset leaves 0.7 × 0.9 m, but its default asset \"{DebugKeys.Window}\" is 0.9 × 0.9 m.",
        plan => OpeningOf(plan, Window).Inset = new LilInset(0.15f, 0.05f, 0.15f, 0.05f));
      AssertWarning(EnIssueCode.MapOpeningAssetMisfit, $"Opening 1: its default asset \"{DebugKeys.Door}\" is too deep for a thickness of 0.2 m.",
        _ => { }, catalog => catalog.Change(DebugKeys.Door, asset => asset with { Depth = 0.25f }));
    }

    [Fact]
    public void ThemeWithoutADefault_IsAWarning()
    {
      // Act/Assert: No secret window in the stronger theme.
      AssertWarning(EnIssueCode.MapOpeningAssetMisfit, "Opening 2 (Window) has no Asset, and theme \"test\" has no default secret Window for InteriorWall.",
        plan => OpeningOf(plan, Window).Secret = true);
      // A window between areas that need no theme.
      AssertWarning(EnIssueCode.MapOpeningAssetMisfit, "Opening 6 (Window) has no Asset, and no theme is on either side of it.", plan =>
      {
        plan.Area(new LilBox(new LilPoint(-1, 5, 3), new LilPoint(2, 1, 1)), theme: null, role: EnAreaRole.Reserved);
        plan.Fill(EnDimension.X, 0, 5, 3, 1, 1, plan.Wall);
        plan.Open(new LilFaceRect(EnDimension.X, 0, 5, 3, 1, 1), EnOpeningKind.Window, spec => spec with { Inset = new LilInset(0.05f, 0.05f, 0.05f, 0.05f) });
      });
    }

    [Fact]
    public void Default_ComesFromTheSideTheFaceNames()
    {
      // Arrange: Only the weaker theme's doors are too deep.
      static void Deep(Catalog catalog)
      {
        catalog.Assets["other.door"] = catalog.Assets[DebugKeys.Door] with { Depth = 0.25f };
        var openings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>(catalog.OtherDefaults.Openings)
        {
          [EnOpeningKind.Doorway] = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.InteriorWall] = "other.door" },
        };
        catalog.OtherDefaults = catalog.OtherDefaults with { Openings = openings };
      }

      // Act/Assert: Nobody cares until the door's faces name its side.
      AssertIssues(null, Deep);
      AssertWarning(EnIssueCode.MapOpeningAssetMisfit, "Opening 1: its default asset \"other.door\" is too deep for a thickness of 0.2 m.", plan => Choose(plan, 2), Deep);
    }

    /// <summary>Name side B as dominant on some of the default door's two faces, from below.</summary>
    private static void Choose(ThemePlan plan, int faces)
    {
      for (var z = 0; z < faces; z++)
      {
        var at = new LilFaceRef(new LilPoint(0, 0, z), EnDimension.Y);
        plan.Editor.SetFace(1, at, plan.Map.Spaces[0].GetFace(at) with { Dominant = EnFaceSide.B });
      }
    }

    [Fact]
    public void FacesOfOneOpening_NamingDifferentSides_AreAWarning() =>
      AssertWarning(EnIssueCode.MapOpeningDominantMixed, "Opening 1: its faces name different dominant sides.", plan => Choose(plan, 1));

    [Fact]
    public void DominantSideWithoutATheme_IsAWarning() => AssertWarning(EnIssueCode.MapFaceDominantWithoutTheme,
      "Face ((-8, 3, 1), X) of space 1 names side A as dominant, but no theme is there.", plan =>
        // The room's outer wall: side A is free void, side B the room.
        plan.Fill(EnDimension.X, -8, 3, 1, 1, 1, plan.Wall, dominant: EnFaceSide.A).Fill(EnDimension.X, -8, 5, 1, 1, 1, plan.Wall, dominant: EnFaceSide.B));

    [Fact]
    public void FrameProtrusionUnlikeTheAssets_IsAWarning() => AssertWarning(EnIssueCode.MapOpeningProtrusionDiffers,
      $"Opening 5: its FrameProtrusion is 0.03 m, but that of its asset \"{Catalog.WideDoor}\" is 0 m.", plan => OpeningOf(plan, OwnDoor).FrameProtrusion = 0.03f);

    [Theory]
    [InlineData(0.09f, 0f, 0.1f, 0.1f, "0.09, 0, 0.1, 0.1")]
    [InlineData(0.1f, 0.05f, 0.1f, 0.1f, "0.1, 0.05, 0.1, 0.1")]
    [InlineData(0.1f, 0f, 0.09f, 0.1f, "0.1, 0, 0.09, 0.1")]
    [InlineData(0.1f, 0f, 0.1f, 0f, "0.1, 0, 0.1, 0")]
    public void FrameUnlikeTheAssets_IsAWarning(float minU, float minV, float maxU, float maxV, string text) => AssertWarning(
      EnIssueCode.MapOpeningFrameDiffers,
      $"Opening 5: its Frame is ({text}) m, but that of its asset \"{Catalog.WideDoor}\" is (0.1, 0, 0.1, 0.1) m (MinU, MinV, MaxU, MaxV).",
      plan => OpeningOf(plan, OwnDoor).Frame = new LilInset(minU, minV, maxU, maxV));

    [Fact]
    public void SecretOpeningWithAnOrdinaryAsset_IsAWarning()
    {
      AssertWarning(EnIssueCode.MapOpeningSecretUntagged, $"Opening 5: it is secret, but its asset \"{Catalog.WideDoor}\" lacks the tag g.secret.",
        plan => OpeningOf(plan, OwnDoor).Secret = true);
      AssertIssues(plan => OpeningOf(plan, OwnDoor).Secret = true, catalog => catalog.Change(Catalog.WideDoor, asset => asset with { Tags = [.. asset.Tags, "g.secret"] }));
    }

    [Fact]
    public void JoinedRow_WithDifferentAssetsOrSides_IsAWarning()
    {
      AssertWarning(EnIssueCode.MapOpeningRowMixed, "Openings 3 and 4 are joined but differ in Front.", plan => OpeningOf(plan, RowMax).Front = EnFaceSide.B);
      AssertWarning(EnIssueCode.MapOpeningRowMixed, "Openings 3 and 4 are joined but differ in Asset, Mirrored.", plan =>
      {
        OpeningOf(plan, RowMin).Asset = plan.Editor.Intern(DebugKeys.Window);
        OpeningOf(plan, RowMin).Mirrored = true;
      });
    }

    [Fact]
    public void JoinedOpenings_AreMeasuredByTheirParts()
    {
      // Act/Assert: The windows are seen from side A, so turned: the one at minimum U shows the right part, which is narrower here.
      AssertWarning(EnIssueCode.MapOpeningClearDiffers, $"Opening 3: its Inset leaves 0.95 × 0.9 m, but its default asset \"{DebugKeys.WindowRight}\" is 0.9 × 0.9 m.",
        _ => { }, catalog => catalog.Change(DebugKeys.WindowRight, asset => asset with { Clear = new ThmClear(0.9f, 0.9f) }));
      AssertIssues(plan =>
        {
          foreach (var id in new[] { RowMin, RowMax }) OpeningOf(plan, id).Asset = plan.Editor.Intern(DebugKeys.Window);
        }, catalog => catalog.Change(DebugKeys.WindowRight, asset => new ThmAsset { Kind = EnThmAssetKind.Panel }),
        (EnIssueSeverity.Error, EnIssueCode.MapOpeningAssetMisfit, $"Opening 3: its asset \"{DebugKeys.WindowRight}\" is no opening asset of the catalog."),
        (EnIssueSeverity.Warning, EnIssueCode.MapPieceAssetUnknown, $"1 piece(s) stand in for something the catalog lacks, first piece {FirstMissing()} (of Opening 3)."));

      static int FirstMissing() => House(new Catalog().Change(DebugKeys.WindowRight, asset => new ThmAsset { Kind = EnThmAssetKind.Panel }).Create()) is var plan
        ? plan.Map.Pieces.FindIndex(piece => plan.KeyOf(piece) == DebugKeys.Missing) : -1;
    }

    [Theory]
    [InlineData("gone", "is no dressing asset of the catalog")]
    [InlineData(DebugKeys.Window, "is no dressing asset of the catalog")]
    [InlineData(DebugKeys.Lock, "can't dress a Window")]
    public void DressingThatDoesntFit_IsAnError(string key, string problem)
    {
      AssertError(EnIssueCode.MapOpeningDressingUnfit, $"Opening 2: its DressingFront \"{key}\" {problem}.", plan => OpeningOf(plan, Window).DressingFront = plan.Editor.Intern(key));
      AssertError(EnIssueCode.MapOpeningDressingUnfit, $"Opening 2: its DressingBack \"{key}\" {problem}.", plan => OpeningOf(plan, Window).DressingBack = plan.Editor.Intern(key));
      AssertIssues(plan => (OpeningOf(plan, Window).DressingBack, OpeningOf(plan, Window).DressingBackDepth) = (plan.Editor.Intern(DebugKeys.Curtain), DebugOpenings.DressingDepth), null);
    }

    [Fact]
    public void DressingDepthUnlikeTheAsset_IsAWarning()
    {
      // Act/Assert: A curtain that stands out 0.04 m, on either side of the window.
      AssertWarning(EnIssueCode.MapOpeningDressingDepthDiffers, $"Opening 2: its DressingBackDepth is 0.1 m, but \"{DebugKeys.Curtain}\" stands out 0.04 m there.",
        plan => (OpeningOf(plan, Window).DressingBack, OpeningOf(plan, Window).DressingBackDepth) = (plan.Editor.Intern(DebugKeys.Curtain), 0.1f));
      AssertWarning(EnIssueCode.MapOpeningDressingDepthDiffers, $"Opening 2: its DressingFrontDepth is 0 m, but \"{DebugKeys.Curtain}\" stands out 0.04 m there.",
        plan => OpeningOf(plan, Window).DressingFront = plan.Editor.Intern(DebugKeys.Curtain));
    }

    [Theory]
    [InlineData(false, RowMax)]
    [InlineData(true, RowMin)]
    public void DressingDepthInAJoinedRow_IsThatOfThePartDrawnThere(bool isBack, int deep)
    {
      // Arrange: Curtains with parts, of which the left one, as seen from its own side, stands out further. The windows are seen from side A,
      // so turned; a curtain on their back is not.
      static void Split(Catalog catalog)
      {
        var curtain = DebugThemeCatalog.Shared.Assets.Assets[DebugKeys.Curtain];
        catalog.Assets["test.curtain.left"] = curtain with { Parts = null, Box = curtain.Box! with { Max = curtain.Box.Max with { Y = 0.1f } } };
        catalog.Assets["test.curtain.other"] = curtain with { Parts = null };
        catalog.Change(DebugKeys.Curtain, asset => asset with
        {
          Parts = new ThmOpeningParts { Left = "test.curtain.left", Middle = "test.curtain.other", Right = "test.curtain.other" },
        });
      }
      void Dress(ThemePlan plan, int deeper)
      {
        foreach (var id in new[] { RowMin, RowMax })
        {
          var (opening, depth) = (OpeningOf(plan, id), id == deeper ? 0.1f : DebugOpenings.DressingDepth);
          if (isBack) (opening.DressingBack, opening.DressingBackDepth) = (plan.Editor.Intern(DebugKeys.Curtain), depth);
          else (opening.DressingFront, opening.DressingFrontDepth) = (plan.Editor.Intern(DebugKeys.Curtain), depth);
        }
      }
      var field = isBack ? "DressingBackDepth" : "DressingFrontDepth";
      var shallow = deep == RowMin ? RowMax : RowMin;

      // Act/Assert: Sound with the depth at that end; the other way round both are wrong.
      AssertIssues(plan => Dress(plan, deep), Split);
      AssertIssues(plan => Dress(plan, shallow), Split, new[] { RowMin, RowMax }.Select(id => (EnIssueSeverity.Warning, EnIssueCode.MapOpeningDressingDepthDiffers,
        $"Opening {id}: its {field} is {(id == deep ? "0.04" : "0.1")} m, but \"{DebugKeys.Curtain}\" stands out {(id == deep ? "0.1" : "0.04")} m there.")).ToArray());
    }

    [Fact]
    public void PlainHole_NeedsNoAsset() => AssertIssues(plan =>
      plan.Open(new LilFaceRect(EnDimension.Y, 0, -3, 0, 1, 1), EnOpeningKind.Hole), null);
  }

  #endregion
}
