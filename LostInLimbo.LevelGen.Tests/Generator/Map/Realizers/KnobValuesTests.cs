using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// Tests that the knob values of a level's style reach the realizer and the map checks: two rooms with a wall and a door that name no
/// finish and no asset, where a knob of the theme <see cref="Catalog.Main"/> changes both defaults.
/// </summary>
public sealed class KnobValuesTests
{
  #region Helpers

  /// <summary>The knob and its values; the first is the default.</summary>
  private const string Era = "era", New = "new", Old = "old";

  /// <summary>Id of the door.</summary>
  private const int Door = 1;

  /// <summary>A catalog whose knob value <see cref="Old"/> has other wallpaper and another door.</summary>
  private static Catalog Parts()
  {
    var catalog = new Catalog();
    catalog.Knobs[Era] = new ThmKnob
    {
      Default = New,
      Values = new Dictionary<string, ThmKnobValue>
      {
        [New] = new(),
        [Old] = new()
        {
          Defaults = new ThmDefaults
          {
            Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.WallInterior] = Catalog.Tiles },
            Openings = new Dictionary<EnOpeningKind, IReadOnlyDictionary<EnBoundaryRole, string>>
            {
              [EnOpeningKind.Doorway] = new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.InteriorWall] = Catalog.WideDoor },
            },
          },
        },
      },
    };
    return catalog;
  }

  /// <summary>A style that gives a theme a value of the knob.</summary>
  private static CnfStyle Style(string era, string theme = Catalog.Main) =>
    new() { Themes = [new CnfStyleTheme { Theme = theme, Knobs = new Dictionary<string, string> { [Era] = era } }] };

  /// <summary>The two rooms, not realized; the door's clear area is that of the debug door.</summary>
  private static ThemePlan Rooms(CnfStyle? style)
  {
    var plan = new ThemePlan(Parts().Create(), style: style).Split(EnDimension.Y, Catalog.Main, Catalog.Other);
    plan.Fill(EnDimension.Z, 0, -8, -8, 16, 16, plan.Slab).Fill(EnDimension.Y, 0, -8, 0, 16, 4, plan.Wall);
    plan.Open(new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 2), change: spec => spec with
    {
      Inset = new LilInset(0.1f, 2 - DebugOpenings.DoorClearHeight - 0.1f, 0.1f, 0.1f), Frame = new LilInset(0.1f, 0f, 0.1f, 0.1f),
      FrameProtrusion = DebugOpenings.FrameProtrusion,
    });
    return plan;
  }

  /// <summary>Key of the door's own piece, the one with the opening's asset.</summary>
  private static bool HasDoor(ThemePlan plan, string key) =>
    plan.Map.Pieces.Any(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == Door && plan.KeyOf(piece) == key);

  #endregion

  /// <summary>Styles and whether the theme then has the value <see cref="Old"/>.</summary>
  public static TheoryData<string?, string, bool> Styles => new()
  {
    { null, Catalog.Main, false }, { New, Catalog.Main, false }, { Old, Catalog.Main, true }, { Old, Catalog.Other, false }, { "gone", Catalog.Main, false },
  };

  [Theory]
  [MemberData(nameof(Styles))]
  public void Realize_TakesTheKnobValuesOfTheStyle(string? era, string theme, bool isOld)
  {
    // Act: Realize the rooms with a style; null for none.
    var plan = Rooms(era is null ? null : Style(era, theme)).Realize();

    // Assert: The room's side of the wall and the door have the defaults of the value; an unknown value counts as the default one.
    var panels = plan.Panels(EnDimension.Y, 0, -4, 1);
    var inMain = panels.Single(panel => System.Numerics.Vector3.Dot(RealizerMaps.FacingOf(panel), -System.Numerics.Vector3.UnitY) > 0.5f);
    Assert.Equal(isOld ? Catalog.Tiles : DebugKeys.Wallpaper, plan.MaterialToward(inMain, -System.Numerics.Vector3.UnitY));
    Assert.True(HasDoor(plan, isOld ? Catalog.WideDoor : DebugKeys.Door), "The door isn't that of the knob value.");
    Assert.False(HasDoor(plan, isOld ? DebugKeys.Door : Catalog.WideDoor), "The door of the other knob value is there too.");
  }

  [Fact]
  public void Realize_OfAChange_GivesTheSameAsAFullRealization()
  {
    // Arrange: Realized rooms, then a second door.
    var plan = Rooms(Style(Old)).Realize();
    plan.Open(new LilFaceRect(EnDimension.Y, 0, 4, 0, 1, 2), change: spec => spec with { Inset = new LilInset(0.1f, 0.2f, 0.1f, 0.1f) });

    // Act/Assert: Redoing what changed equals redoing everything with the same style.
    plan.RealizeAndCompare();
    Assert.Equal(2, plan.Map.Pieces.Count(piece => plan.KeyOf(piece) == Catalog.WideDoor));
  }

  [Theory]
  [InlineData(null, false)]
  [InlineData(New, false)]
  [InlineData(Old, true)]
  public void Validate_ComparesOpeningsWithTheDefaultOfTheKnobValue(string? era, bool differs)
  {
    // Arrange: The rooms, whose door has the clear area of the debug door.
    var style = era is null ? null : Style(era);
    var plan = Rooms(style).Realize();

    // Act: Validate the map with the same style.
    var result = new MapValidator(plan.Map, CnfValidMapOpt.Default, Parts().Create(), style).Validate();

    // Assert: The other door has another size.
    Assert.Equal(differs, result.Issues.Any(issue => issue.Code == EnIssueCode.MapOpeningClearDiffers && issue.Message.Contains(Catalog.WideDoor)));
    if (!differs) IssueAssert.Clean(result);
  }
}
