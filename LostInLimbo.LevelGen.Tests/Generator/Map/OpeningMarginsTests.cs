using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests how far an opening's frame stays off the edges of its rect (<see cref="OpeningMargins"/>).</summary>
public sealed class OpeningMarginsTests
{
  /// <summary>The margins of all four edges, by kind of opening.</summary>
  public sealed class EdgeTests
  {
    /// <summary>Tolerance of float comparisons.</summary>
    private const float Tolerance = 1e-5f;

    /// <summary>A map owning cells −4..3 on every axis; boundary types are named by their thickness in centimeters.</summary>
    private static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(-4, -4, -4), new LilPoint(8, 8, 8)), area);
      return editor;
    }

    /// <summary>Fill faces with a boundary of a thickness in centimeters.</summary>
    private static void Fill(LevelMapEditor editor, LilFaceRect rect, int centimeters)
    {
      var kind = rect.Axis == EnDimension.Z ? EnBoundaryKind.Slab : EnBoundaryKind.Wall;
      var type = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = $"{kind}.{centimeters}", Kind = kind, Flags = EnBoundaryFlags.BlocksMovement, Thickness = centimeters / 100f,
      });
      editor.FillFaces(1, rect, new LilFace(type, 0, 0, 0));
    }

    /// <summary>Check the margins of a rect for a kind of opening.</summary>
    private static void AssertMargins(LilInset expected, LevelMapEditor editor, LilFaceRect rect, EnOpeningKind kind)
    {
      var margins = OpeningMargins.Of(editor.Map, editor.Map.Spaces[0], rect, kind);
      Assert.True(MathF.Abs(margins.MinU - expected.MinU) < Tolerance && MathF.Abs(margins.MinV - expected.MinV) < Tolerance
        && MathF.Abs(margins.MaxU - expected.MaxU) < Tolerance && MathF.Abs(margins.MaxV - expected.MaxV) < Tolerance,
        $"{kind}: margins {margins}, expected {expected}.");
    }

    [Theory]
    [InlineData(EnOpeningKind.Doorway, 0.115f)] // floor top and threshold
    [InlineData(EnOpeningKind.Arch, 0.1f)] // the floor alone
    [InlineData(EnOpeningKind.Window, 0.1f)]
    public void Of_IsWhatBoundariesCover_AndADoorwaysThreshold(EnOpeningKind kind, float bottom)
    {
      // Arrange: A rect 1 × 2 on plane X = 0, with a floor, a ceiling and a side wall of different thickness on both sides.
      var editor = CreateEditor();
      Fill(editor, new LilFaceRect(EnDimension.Z, 0, -1, 0, 2, 1), 20);
      Fill(editor, new LilFaceRect(EnDimension.Z, 2, -1, 0, 2, 1), 30);
      Fill(editor, new LilFaceRect(EnDimension.Y, 0, -1, 0, 2, 2), 50);

      // Act/Assert: Half of each thickness, on its own edge; the free side has none.
      AssertMargins(new LilInset(0.25f, bottom, 0f, 0.15f), editor, new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2), kind);
    }

    [Fact]
    public void Of_ADoorwayBetweenUnevenFloors_IsTheThresholdAlone()
    {
      // Arrange: Floors 0.1 and 0.2 m above the plane.
      var editor = CreateEditor();
      Fill(editor, new LilFaceRect(EnDimension.Z, 0, -1, 0, 1, 1), 20);
      Fill(editor, new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 1), 40);

      // Act/Assert: Halfway for a doorway, below the higher floor; an arch stays above it.
      var rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 2);
      AssertMargins(new LilInset(0f, 0.15f, 0f, 0f), editor, rect, EnOpeningKind.Doorway);
      AssertMargins(new LilInset(0f, 0.2f, 0f, 0f), editor, rect, EnOpeningKind.Arch);
    }

    [Fact]
    public void Of_AnOpeningInASlab_HasNoThreshold()
    {
      // Arrange: A slab with a wall under its minimum-Y edge.
      var editor = CreateEditor();
      Fill(editor, new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 1), 20);
      Fill(editor, new LilFaceRect(EnDimension.Y, 0, 0, -1, 1, 1), 30);

      // Act/Assert: Only the wall counts, whatever the kind says.
      var rect = new LilFaceRect(EnDimension.Z, 0, 0, 0, 1, 1);
      AssertMargins(new LilInset(0f, 0.15f, 0f, 0f), editor, rect, EnOpeningKind.Hatch);
      AssertMargins(new LilInset(0f, 0.15f, 0f, 0f), editor, rect, EnOpeningKind.Doorway);
    }
  }

  /// <summary>The height of a doorway's threshold over the floors on both sides.</summary>
  public sealed class ThresholdTests
  {
    /// <summary>Tolerance of float comparisons.</summary>
    private const float Tolerance = 1e-5f;

    /// <summary>Thicknesses of the thin and thick slab types, meters.</summary>
    private const float Thin = 0.2f, Thick = 0.4f;

    /// <summary>A 1×2 door on plane X = 0: cell (−1, 0, 0) is in front (side A), cell (0, 0, 0) behind (side B).</summary>
    private static readonly LilFaceRect DoorRect = new(EnDimension.X, 0, 0, 0, 1, 2);

    /// <summary>
    /// A space owning cells (−1..0, 0, 0..1) with the given floors (slab thickness, or null for none) in front of and
    /// behind <see cref="DoorRect"/>; returns the threshold.
    /// </summary>
    private static float Threshold(float? front, float? back)
    {
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(-1, 0, 0), new LilPoint(2, 1, 2)), area);
      AddFloor(editor, space, -1, front);
      AddFloor(editor, space, 0, back);
      return OpeningMargins.Threshold(editor.Map, editor.Map.Spaces[space - 1], DoorRect);
    }

    /// <summary>A slab floor of a thickness under cell (x, y, 0); nothing when the thickness is null.</summary>
    private static void AddFloor(LevelMapEditor editor, int space, int x, float? thickness, int y = 0)
    {
      if (thickness is not { } value) return;
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = $"slab.{value}", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = value,
      });
      editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 0, x, y, 1, 1), new LilFace(slab, 0, 0, 0));
    }

    [Fact]
    public void Threshold_SameFloors_IsJustAboveThem()
    {
      // Act: Equal floors on both sides.
      var threshold = Threshold(Thin, Thin);

      // Assert: Floor top plus the lift.
      var expected = Thin / 2 + OpeningMargins.ThresholdLift;
      Assert.True(MathF.Abs(threshold - expected) < Tolerance, $"Threshold {threshold}, expected {expected}.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Threshold_FloorsWithinTheTolerance_IsJustAboveTheHigher(bool higherInFront)
    {
      // Arrange: Two floors whose tops differ by three quarters of the tolerance.
      const float higher = Thin + 1.5f * OpeningMargins.FloorMatchTolerance;

      // Act: The threshold between them.
      var threshold = higherInFront ? Threshold(higher, Thin) : Threshold(Thin, higher);

      // Assert: Counted as the same floor, and never below either.
      const float expected = higher / 2 + OpeningMargins.ThresholdLift;
      Assert.True(MathF.Abs(threshold - expected) < Tolerance, $"Threshold {threshold}, expected {expected}.");
    }

    [Theory]
    [InlineData(Thin, Thick)]
    [InlineData(Thick, Thin)]
    public void Threshold_DifferentFloors_IsHalfwayBetweenThem(float front, float back)
    {
      // Act: Floors of different heights.
      var threshold = Threshold(front, back);

      // Assert: Halfway between the two floor tops, whichever side is higher.
      var expected = (front / 2 + back / 2) / 2;
      Assert.True(MathF.Abs(threshold - expected) < Tolerance, $"Front {front}, back {back}: threshold {threshold}, expected {expected}.");
    }

    [Theory]
    [InlineData(Thick, null)]
    [InlineData(null, Thick)]
    public void Threshold_OneFloorMissing_UsesTheOther(float? front, float? back)
    {
      // Act: A floor on one side only.
      var threshold = Threshold(front, back);

      // Assert: The present floor's top plus the lift.
      var expected = Thick / 2 + OpeningMargins.ThresholdLift;
      Assert.True(MathF.Abs(threshold - expected) < Tolerance, $"Front {front}, back {back}: threshold {threshold}, expected {expected}.");
    }

    [Theory]
    [InlineData(Thin, Thick)]
    [InlineData(Thick, Thin)]
    public void Threshold_WideDoorOverUnevenFloor_UsesItsHighestTop(float first, float second)
    {
      // Arrange: A 2x2 door with two floors of different thickness in front of it, and none behind.
      var editor = new LevelMapEditor(new LilMap(), 1);
      var space = editor.AddSpace();
      var area = editor.AddArea(new LilAreaSpec { SpaceId = space, Tags = ["s.room"] });
      editor.FillOwners(space, new LilBox(new LilPoint(-1, 0, 0), new LilPoint(2, 2, 2)), area);
      AddFloor(editor, space, -1, first);
      AddFloor(editor, space, -1, second, y: 1);

      // Act: The threshold over both.
      var threshold = OpeningMargins.Threshold(editor.Map, editor.Map.Spaces[space - 1], DoorRect with { SizeU = 2 });

      // Assert: The thick floor's top plus the lift, whichever cell it is in.
      var expected = Thick / 2 + OpeningMargins.ThresholdLift;
      Assert.True(MathF.Abs(threshold - expected) < Tolerance, $"Floors {first}, {second}: threshold {threshold}, expected {expected}.");
    }

    [Fact]
    public void Threshold_NoFloors_IsZero()
    {
      // Act: No floor on either side.
      var threshold = Threshold(null, null);

      // Assert: No threshold.
      Assert.True(threshold == 0f, $"Threshold {threshold}, expected 0.");
    }
  }
}
