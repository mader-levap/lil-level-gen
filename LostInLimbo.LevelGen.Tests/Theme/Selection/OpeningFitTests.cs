using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Theme.Selection;

/// <summary>Tests which openings fit a slot and where they stand in it.</summary>
public sealed class OpeningFitTests
{
  #region Helpers

  /// <summary>Tolerance of length comparisons, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>A door 0.8 × 1.7 m clear, with a frame of 0.1 m at U min, 0.05 m at U max and 0.1 m on top, 0.02 m deep, standing out 0.02 m.</summary>
  private static readonly ThmAsset Door = new()
  {
    Kind = EnThmAssetKind.Opening, Clear = new ThmClear(0.8f, 1.7f), Frame = new LilInset(0.1f, 0f, 0.05f, 0.1f), Depth = 0.02f, FrameProtrusion = 0.02f,
    Place = EnOpeningPlace.Front, Fits = Fitting(EnOpeningKind.Doorway, EnOpeningKind.Arch, EnOpeningKind.Vent),
  };

  /// <summary>Parts by key: <c>p</c> and a depth in centimeters.</summary>
  private static readonly Dictionary<string, ThmAsset> Parts = new[] { 2, 4, 10, 15, 17, 19, 20 }
    .ToDictionary(depth => $"p{depth}", depth => new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Depth = depth / 100f });

  /// <summary>Opening kinds in walls.</summary>
  private static ThmFits Fitting(params EnOpeningKind[] kinds) => new()
  {
    Openings = kinds.ToDictionary(kind => kind, _ => (IReadOnlyList<EnBoundaryKind>)[EnBoundaryKind.Wall]),
  };

  /// <summary>A slot 2 × 2 cells in a wall 0.15 m thick, with margins of 0.1, 0.115 (bottom), 0.05 and 0.08 m (top).</summary>
  private static OpeningSlot Slot(EnOpeningKind kind = EnOpeningKind.Doorway) =>
    new(kind, EnBoundaryKind.Wall, 0.15f, 2, 2, new LilInset(0.1f, 0.115f, 0.05f, 0.08f));

  /// <summary>Check an inset, edge by edge.</summary>
  private static void AssertInset(LilInset expected, LilInset? actual)
  {
    var inset = Assert.NotNull(actual);
    Assert.True(MathF.Abs(inset.MinU - expected.MinU) < Tolerance && MathF.Abs(inset.MinV - expected.MinV) < Tolerance
      && MathF.Abs(inset.MaxU - expected.MaxU) < Tolerance && MathF.Abs(inset.MaxV - expected.MaxV) < Tolerance, $"Inset {inset}, expected {expected}.");
  }

  #endregion

  #region Kind and size

  [Fact]
  public void Fits_NeedsTheOpeningAndBoundaryKind()
  {
    // Act/Assert: A listed kind, one not listed, and a listed one in a slab.
    Assert.True(OpeningFit.Fits(Parts, Door, Slot()), "A doorway in a wall is listed.");
    Assert.False(OpeningFit.Fits(Parts, Door, Slot(EnOpeningKind.Window)), "A window isn't listed.");
    Assert.False(OpeningFit.Fits(Parts, Door, Slot() with { Boundary = EnBoundaryKind.Slab }), "A slab isn't listed.");
  }

  [Theory]
  [InlineData(1f, true)] // 0.1 + 1.6 + 0.15 + 0.05 + 0.1
  [InlineData(1.0005f, true)]
  [InlineData(1.01f, false)]
  public void Fits_NeedsTheOutlineInsideTheMargins(float scale, bool fits)
  {
    // Arrange: Doors as wide, and as high, as the slot allows, and just over.
    var wide = Door with { Clear = new ThmClear(1.7f * scale, 1f) };
    var high = Door with { Clear = new ThmClear(0.8f, 1.705f * scale) };

    // Act/Assert: Exactly full fits, within the tolerance too.
    Assert.True(OpeningFit.Fits(Parts, wide, Slot()) == fits, $"Width {wide.Clear}.");
    Assert.True(OpeningFit.Fits(Parts, high, Slot()) == fits, $"Height {high.Clear}.");
  }

  #endregion

  #region Depth

  [Theory]
  [InlineData(EnOpeningPlace.Front, 0.19f, "", true)] // the wall's 0.15 m and 0.02 m on each side
  [InlineData(EnOpeningPlace.Front, 0.2f, "", false)]
  [InlineData(EnOpeningPlace.Middle, 0.2f, "", false)]
  [InlineData(EnOpeningPlace.Front, 0.02f, "Back:p17", true)] // together exactly as deep
  [InlineData(EnOpeningPlace.Front, 0.04f, "Back:p17", false)] // each fits, both overlap
  [InlineData(EnOpeningPlace.Middle, 0.11f, "Back:p4", true)] // middle from 0.04 to 0.15, back from 0.15
  [InlineData(EnOpeningPlace.Middle, 0.11f, "Back:p10", false)]
  [InlineData(EnOpeningPlace.Back, 0.04f, "Front:p2 Middle:p10", true)]
  [InlineData(EnOpeningPlace.Back, 0.04f, "Front:p10 Middle:p10", false)] // two components overlap
  [InlineData(EnOpeningPlace.Front, 0.04f, "leaf:p17", true)] // a leaf stands inside the clear area
  [InlineData(EnOpeningPlace.Front, 0.04f, "leaf:p19", true)] // up to its full depth
  [InlineData(EnOpeningPlace.Front, 0.04f, "leaf:p20", false)] // but must fit the wall on its own
  [InlineData(EnOpeningPlace.Front, 0.04f, "Through:p20", true)] // scaled to the wall
  [InlineData(EnOpeningPlace.Front, 0.04f, "Back:gone", false)]
  public void Fits_NeedsRoomForEveryPieceInTheWall(EnOpeningPlace place, float depth, string components, bool fits)
  {
    // Arrange: A door whose own model has a place and depth, with components.
    var door = Door with
    {
      Place = place, Depth = depth,
      Components = components.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(text => text.Split(':')).Select(part => part[0] == "leaf"
        ? new ThmOpeningComponent { Asset = part[1], Place = EnOpeningPlace.Front, Anchor = Vector2.Zero }
        : new ThmOpeningComponent { Asset = part[1], Place = Enum.Parse<EnOpeningPlace>(part[0]) }).ToArray(),
    };

    // Act/Assert: Pieces on the outline share the depth, others need it alone.
    Assert.Equal(fits, OpeningFit.Fits(Parts, door, Slot()));
  }

  [Theory]
  [InlineData(EnOpeningPlace.Back, null, "p4", true)]
  [InlineData(EnOpeningPlace.Back, null, "p10", false)] // reaches into the opening's own model
  [InlineData(EnOpeningPlace.Back, null, "gone", false)]
  [InlineData(EnOpeningPlace.Front, 0f, "p19", true)] // a leaf stands inside the clear area
  [InlineData(EnOpeningPlace.Front, 0f, "p20", false)]
  [InlineData(EnOpeningPlace.Through, null, "gone", true)] // scaled to the wall
  public void FitsDepth_CountsEveryAlternative(EnOpeningPlace place, float? anchor, string alternative, bool fits)
  {
    // Arrange: A door that fits with the component's own asset.
    var component = new ThmOpeningComponent { Asset = "p2", Place = place, Anchor = anchor is { } at ? new Vector2(at, at) : null };
    var door = Door with { Place = EnOpeningPlace.Middle, Depth = 0.11f, Components = [component] };
    Assert.True(OpeningFit.FitsDepth(Parts, door, 0.15f), "The own asset should fit.");

    // Act/Assert: Any of them may be drawn, so all must fit.
    door = door with { Components = [component with { Alternatives = [new ThmAlternative { Asset = alternative }] }] };
    Assert.Equal(fits, OpeningFit.FitsDepth(Parts, door, 0.15f));
  }

  [Fact]
  public void FitsDepth_WithUnknownDepth_IsFalse()
  {
    // Act/Assert: Nothing says whether it fits, so it doesn't: the opening's own depth, and a component's.
    var lining = new Dictionary<string, ThmAsset>(Parts) { ["lining"] = new() { Kind = EnThmAssetKind.OpeningPart } };
    var door = Door with { Components = [new ThmOpeningComponent { Asset = "lining", Place = EnOpeningPlace.Back }] };
    Assert.False(OpeningFit.FitsDepth(Parts, Door with { Depth = null }, 0.15f), "The opening has no depth.");
    Assert.False(OpeningFit.FitsDepth(lining, door, 0.15f), "Its component has no depth.");
  }

  #endregion

  #region Place

  [Fact]
  public void Place_ByDefault_CentersAndStandsDoorsOnTheBottomMargin()
  {
    // Act/Assert: 0.9 m are free sideways, 0.005 m vertically. A door and an arch stand at the bottom, a vent is centered.
    AssertInset(new LilInset(0.1f + 0.45f + 0.1f, 0.115f, 0.05f + 0.45f + 0.05f, 0.185f), OpeningFit.Place(Parts, Door, Slot()));
    AssertInset(new LilInset(0.65f, 0.115f, 0.55f, 0.185f), OpeningFit.Place(Parts, Door, Slot(EnOpeningKind.Arch)));
    AssertInset(new LilInset(0.65f, 0.1175f, 0.55f, 0.1825f), OpeningFit.Place(Parts, Door, Slot(EnOpeningKind.Vent)));
  }

  [Theory]
  [InlineData(false, false, 0.2f, 1f)]
  [InlineData(true, false, 1.1f, 0.1f)]
  [InlineData(false, true, 0.15f, 1.05f)] // turned, so the narrow side of the frame comes first
  [InlineData(true, true, 1.05f, 0.15f)]
  public void Place_AtAnEnd_PutsTheFrameAgainstTheMargin(bool atMax, bool turned, float minU, float maxU)
  {
    // Act: Push the door to one end and to the top.
    var inset = OpeningFit.Place(Parts, Door, Slot(), atMax ? EnOpeningAlign.Max : EnOpeningAlign.Min, EnOpeningAlign.Max, turned);

    // Assert: Margin and frame before the clear area on that side.
    AssertInset(new LilInset(minU, 0.12f, maxU, 0.18f), inset);
  }

  [Fact]
  public void Place_LeavesTheAssetsClearSize_InsideTheMargins()
  {
    // Act/Assert: For every alignment, turned or not.
    var slot = Slot();
    foreach (var alignU in Enum.GetValues<EnOpeningAlign>())
    foreach (var alignV in Enum.GetValues<EnOpeningAlign>())
    foreach (var turned in new[] { false, true })
    {
      var inset = Assert.NotNull(OpeningFit.Place(Parts, Door, slot, alignU, alignV, turned));
      var (left, right) = turned ? (0.05f, 0.1f) : (0.1f, 0.05f);
      Assert.True(MathF.Abs(2 - inset.MinU - inset.MaxU - 0.8f) < Tolerance && MathF.Abs(2 - inset.MinV - inset.MaxV - 1.7f) < Tolerance,
        $"{alignU}, {alignV}, turned {turned}: {inset} leaves another clear size.");
      Assert.True(inset.MinU - left >= slot.Margins.MinU - Tolerance && inset.MaxU - right >= slot.Margins.MaxU - Tolerance
        && inset.MinV >= slot.Margins.MinV - Tolerance && inset.MaxV - 0.1f >= slot.Margins.MaxV - Tolerance,
        $"{alignU}, {alignV}, turned {turned}: the outline of {inset} leaves the margins.");
    }
  }

  [Fact]
  public void Place_OfWhatDoesNotFit_IsNull()
  {
    // Act/Assert: Too wide, too deep.
    Assert.Null(OpeningFit.Place(Parts, Door with { Clear = new ThmClear(1.8f, 1.7f) }, Slot()));
    Assert.Null(OpeningFit.Place(Parts, Door with { Depth = 0.3f }, Slot()));
  }

  [Fact]
  public void Place_WithUndefinedAlignment_Throws()
  {
    // Act/Assert: Along either axis.
    Assert.Throws<ArgumentOutOfRangeException>("align", () => OpeningFit.Place(Parts, Door, Slot(), (EnOpeningAlign)9));
    Assert.Throws<ArgumentOutOfRangeException>("align", () => OpeningFit.Place(Parts, Door, Slot(), alignV: (EnOpeningAlign)9));
  }

  [Fact]
  public void FitOpening_FindsTheAssetByKey()
  {
    // Arrange: The sound catalog, whose window is 0.9 m clear with a frame of 0.05 m.
    var selector = new ThemeSelector(new ThemeResolver(new TestCatalogs.Valid().Create()));
    var slot = new OpeningSlot(EnOpeningKind.Window, EnBoundaryKind.Wall, 0.15f, 1, 1, default);

    // Act/Assert: The window fills the cell; a sofa, a component and an unknown key are refused.
    AssertInset(new LilInset(0.05f, 0.05f, 0.05f, 0.05f), selector.FitOpening("window", slot));
    foreach (var key in new[] { "sofa", "door.leaf", "gone", null! })
      Assert.Throws<ArgumentException>("assetKey", () => selector.FitOpening(key, slot));
  }

  #endregion
}
