using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;
using Catalog = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Realizer;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of the strips <see cref="PieceHiddenSides"/> puts on the visible rims of walls and slabs.</summary>
public sealed class RimStripTests
{
  /// <summary>Half the thickness of the thin wall, meters.</summary>
  private const float Half = ThemePlan.WallThickness / 2;

  /// <summary>The corners of a strip in the world.</summary>
  private static (Vector3 Min, Vector3 Max) BoxOf(LilPiece strip)
  {
    var end = strip.Position + Vector3.Transform(new Vector3(strip.Scale.X, 0, strip.Scale.Z), strip.Rotation);
    return (Vector3.Min(strip.Position, end), Vector3.Max(strip.Position, end));
  }

  /// <summary>The strips that face a direction.</summary>
  private static LilPiece[] Facing(ThemePlan plan, Vector3 direction) => RimStripsOf(plan.Map).Where(strip => Near(FacingOf(strip), direction)).ToArray();

  /// <summary>Assert that exactly one strip covers a rectangle and faces a direction, with a key and material.</summary>
  private static void AssertStrip(ThemePlan plan, Vector3 min, Vector3 max, Vector3 facing, string key, string material)
  {
    var strip = Assert.Single(Facing(plan, facing), other => Near(BoxOf(other).Min, min) && Near(BoxOf(other).Max, max));
    Assert.Equal((key, material), (plan.KeyOf(strip), FinishKey(plan.Map, strip.Materials.M0)));
    Assert.Equal(EnPieceSides.None, strip.HiddenSides);
    Assert.True(strip.Scale.Y == 1f, $"A strip keeps its depth, got {strip.Scale}.");
  }

  [Fact]
  public void FreeEndOfAWall_HasAStripPerSide_InItsMaterial()
  {
    // Arrange: One cell of wall on plane Y = 0 between two themes.
    var plan = new ThemePlan().Split(EnDimension.Y, Catalog.Other, Catalog.Main);

    // Act: Realize.
    plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Realize();

    // Assert: On each of the four rims, half the thickness in each theme's fill panel and wallpaper.
    Assert.Equal(8, RimStripsOf(plan.Map).Length);
    foreach (var (y, key, material) in new[] { (-Half, Catalog.OtherFill, Catalog.OtherWallpaper), (0f, Catalog.Fill, DebugKeys.Wallpaper) })
    {
      AssertStrip(plan, new(1, y, 0), new(1, y + Half, 1), Vector3.UnitX, key, material);
      AssertStrip(plan, new(0, y, 0), new(0, y + Half, 1), -Vector3.UnitX, key, material);
      AssertStrip(plan, new(0, y, 1), new(1, y + Half, 1), Vector3.UnitZ, key, material);
      AssertStrip(plan, new(0, y, 0), new(1, y + Half, 0), -Vector3.UnitZ, key, material);
    }
  }

  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void PanelsBesideEachOther_HaveNoStripsBetweenThem(EnDimension axis)
  {
    // Arrange/Act: 3 × 3 faces of wall or slab in one plane.
    var plan = new ThemePlan().Split(axis, Catalog.Main, Catalog.Main);
    plan.Fill(axis, 0, 0, 0, 3, 3, axis == EnDimension.Z ? plan.Slab : plan.Wall).Realize();

    // Assert: Two strips per face on each outer side only.
    Assert.Equal(4 * 3 * 2, RimStripsOf(plan.Map).Length);
    Assert.All(RimStripsOf(plan.Map), strip =>
    {
      var (_, u, v) = PanelFrame.FromWorld(axis, strip.Position);
      Assert.True(new[] { u, v }.Any(at => MathF.Abs(at) <= Tolerance || MathF.Abs(at - 3) <= Tolerance), $"A strip at {strip.Position}.");
    });
  }

  [Fact]
  public void Hole_ShowsAllItsSides_InItsWallsMaterials()
  {
    // Arrange: A hole in the middle of a wall with paint on side A.
    var plan = new ThemePlan().Split(EnDimension.Y, Catalog.Main, Catalog.Main);
    var paint = plan.Editor.AddFinish("paint");
    plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall, finishA: paint);
    plan.Open(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), EnOpeningKind.Hole);

    // Act: Realize.
    plan.Realize();

    // Assert: The rims around it face into it, on both halves.
    AssertStrip(plan, new(1, -Half, 1), new(1, 0, 2), Vector3.UnitX, Catalog.Fill, "paint");
    AssertStrip(plan, new(1, 0, 1), new(1, Half, 2), Vector3.UnitX, Catalog.Fill, DebugKeys.Wallpaper);
    AssertStrip(plan, new(2, 0, 1), new(2, Half, 2), -Vector3.UnitX, Catalog.Fill, DebugKeys.Wallpaper);
    AssertStrip(plan, new(1, 0, 1), new(2, Half, 1), Vector3.UnitZ, Catalog.Fill, DebugKeys.Wallpaper);
    AssertStrip(plan, new(1, 0, 2), new(2, Half, 2), -Vector3.UnitZ, Catalog.Fill, DebugKeys.Wallpaper);
  }

  [Fact]
  public void EdgeOfARoof_ShowsTheRoofsAndTheCeilingsMaterial()
  {
    // Arrange/Act: A slab with a flat below and free void above.
    var plan = new ThemePlan().Split(EnDimension.Z, Catalog.Main, null);
    plan.Fill(EnDimension.Z, 0, 0, 0, 1, 1, plan.Slab).Realize();

    // Assert: The upper half is roof, the lower one ceiling.
    const float half = ThemePlan.SlabThickness / 2;
    AssertStrip(plan, new(1, 0, 0), new(1, 1, half), Vector3.UnitX, Catalog.Fill, DebugKeys.Roof);
    AssertStrip(plan, new(1, 0, -half), new(1, 1, 0), Vector3.UnitX, Catalog.Fill, DebugKeys.Ceiling);
  }

  [Fact]
  public void StepBetweenTwoThicknesses_ShowsTheThickerWallsWholeRim_NotTheThinOnes()
  {
    // Arrange/Act: A thin wall beside a thick one.
    var plan = new ThemePlan().Split(EnDimension.Y, Catalog.Main, Catalog.Main);
    plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Fill(EnDimension.Y, 0, 1, 0, 1, 1, plan.ThickWall).Realize();

    // Assert: At the step, the thick wall's rim, covered only in part, has its whole strips; the thin one's has none.
    const float thick = ThemePlan.ThickWallThickness / 2;
    AssertStrip(plan, new(1, -thick, 0), new(1, 0, 1), -Vector3.UnitX, Catalog.Fill, DebugKeys.Wallpaper);
    AssertStrip(plan, new(1, 0, 0), new(1, thick, 1), -Vector3.UnitX, Catalog.Fill, DebugKeys.Wallpaper);
    Assert.DoesNotContain(Facing(plan, Vector3.UnitX), strip => MathF.Abs(strip.Position.X - 1) <= Tolerance);
  }

  [Theory]
  [InlineData(true, 8)]
  [InlineData(false, 0)]
  public void SeeThroughWall_HasStripsInTheDominantLook_IfItsThemeHasAFillPanel(bool hasFill, int expected)
  {
    // Arrange: A glass wall between two themes, the dominant one with or without a fill panel.
    var plan = new ThemePlan(new Catalog().ChangeWalls(walls => hasFill ? walls : walls with { Fill = null }).Create())
      .Split(EnDimension.Y, Catalog.Other, Catalog.Main);

    // Act: Realize.
    plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Glass).Realize();

    // Assert: Strips of that panel, or none and no stand-in either.
    var strips = RimStripsOf(plan.Map);
    Assert.Equal(expected, strips.Length);
    Assert.All(strips, strip => Assert.Equal(Catalog.Fill, plan.KeyOf(strip)));
    Assert.DoesNotContain(plan.Map.Pieces, piece => plan.KeyOf(piece) == DebugKeys.Missing);
  }

  [Fact]
  public void OpaqueWallWithoutAFillPanel_HasStandInsOnItsRims()
  {
    // Arrange: A wall whose theme forgot the fill panel.
    var plan = new ThemePlan(new Catalog().ChangeWalls(walls => walls with { Fill = null }).Create()).Split(EnDimension.Y, Catalog.Main, Catalog.Main);

    // Act: Realize.
    plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Realize();

    // Assert: The mistake shows, one stand-in per strip.
    var strips = RimStripsOf(plan.Map);
    Assert.Equal(8, strips.Length);
    Assert.All(strips, strip => Assert.Equal(DebugKeys.Missing, plan.KeyOf(strip)));
  }

  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void WallAddedBesideAnother_AcrossAChunkBorder_TakesItsStripsAway(EnDimension axis)
  {
    // Arrange: A panel at each side of a chunk border along U, the first one realized alone.
    var border = axis.GetU() == EnDimension.Z ? 4 : 16;
    var plan = new ThemePlan();
    plan.Area(new LilBox(new LilPoint(-1, -1, -1), new LilPoint(20, 20, 12)));
    var type = axis == EnDimension.Z ? plan.Slab : plan.Wall;
    plan.Fill(axis, 2, border - 1, 1, 1, 1, type).Realize();
    var panel = plan.Panel(axis, 2, border - 1, 1);
    var toward = Unit(axis.GetU());
    Assert.Equal(2, Facing(plan, toward).Length);

    // Act/Assert: The second panel covers the first one's rim; the panel itself isn't redone.
    plan.Fill(axis, 2, border, 1, 1, 1, type).RealizeAndCompare();
    Assert.DoesNotContain(Facing(plan, toward), strip => strip.Source == panel.Source);
    Assert.True(ReferenceEquals(panel, plan.Panel(axis, 2, border - 1, 1)), "The panel should not be redone.");

    // Act/Assert: Without it, the strips are back.
    plan.Fill(axis, 2, border, 1, 1, 1, 0).RealizeAndCompare();
    Assert.Equal(2, Facing(plan, toward).Count(strip => strip.Source == panel.Source));
  }

  [Fact]
  public void EditThatLeavesARimVisible_KeepsItsStripObjects()
  {
    // Arrange: Two panels with a cell between them.
    var plan = new ThemePlan().Split(EnDimension.Y, Catalog.Main, Catalog.Main);
    plan.Fill(EnDimension.Y, 0, -4, 0, 1, 1, plan.Wall).Realize();
    var before = RimStripsOf(plan.Map);

    // Act: Add a wall in the next chunk that touches nothing.
    plan.Fill(EnDimension.Y, 0, 2, 0, 1, 1, plan.Wall).RealizeAndCompare();

    // Assert: The same strips, not new ones.
    Assert.All(before, strip => Assert.Contains(plan.Map.Pieces, piece => ReferenceEquals(piece, strip)));
  }
}
