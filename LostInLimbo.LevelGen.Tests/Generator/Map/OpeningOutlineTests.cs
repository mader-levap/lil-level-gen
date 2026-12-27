using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Thickness;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests <see cref="OpeningOutline"/>: how much of its faces an opening takes.</summary>
public sealed class OpeningOutlineTests
{
  /// <summary>Tolerance of comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Another margin and frame on every side.</summary>
  private static readonly LilInset Inset = new(0.3f, 0.2f, 0.4f, 0.5f), Frame = new(0.01f, 0.02f, 0.03f, 0.04f);

  /// <summary>A map with one opening.</summary>
  private static LevelMapEditor With(EnOpeningKind kind, LilFaceRect rect, LilInset inset, LilInset frame)
  {
    var editor = CreateEditor(3);
    editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = rect, Kind = kind, Inset = inset, Frame = frame, PassableFrom = EnOpeningPass.Both });
    return editor;
  }

  /// <summary>The part of a face the only opening takes.</summary>
  private static PlaneSpan? InFace(LevelMapEditor editor, LilFaceRef face, EnFaceSide? side = null) => OpeningOutline.InFace(editor.Map, face, 1, side);

  /// <summary>Assert a part of a plane.</summary>
  private static void AssertSpan(PlaneSpan? actual, float minU, float maxU, float minV, float maxV, string what) => Assert.True(actual is { } span
    && MathF.Abs(span.MinU - minU) < Tolerance && MathF.Abs(span.MaxU - maxU) < Tolerance
    && MathF.Abs(span.MinV - minV) < Tolerance && MathF.Abs(span.MaxV - maxV) < Tolerance, $"{what}: {actual}");

  [Theory]
  [InlineData(EnDimension.X, 3, EnOpeningKind.Window)]
  [InlineData(EnDimension.Y, 0, EnOpeningKind.Window)]
  [InlineData(EnDimension.Z, 0, EnOpeningKind.Hatch)]
  public void InFace_IsTheClearAreaWithItsFrame_CutToTheFace(EnDimension axis, int plane, EnOpeningKind kind)
  {
    // Arrange: An opening of 2 x 2 faces from (1, 1).
    var rect = new LilFaceRect(axis, plane, 1, 1, 2, 2);
    var editor = With(kind, rect, Inset, Frame);

    // Act/Assert: The whole takes 1.29..2.63 and 1.18..2.54; each face its part.
    AssertSpan(OpeningOutline.Of(editor.Map.Openings[0]), 1.29f, 2.63f, 1.18f, 2.54f, "All");
    AssertSpan(InFace(editor, rect.GetFace(1, 1)), 1.29f, 2f, 1.18f, 2f, "Low, low");
    AssertSpan(InFace(editor, rect.GetFace(2, 1)), 2f, 2.63f, 1.18f, 2f, "High, low");
    AssertSpan(InFace(editor, rect.GetFace(1, 2)), 1.29f, 2f, 2f, 2.54f, "Low, high");
    AssertSpan(InFace(editor, rect.GetFace(2, 2)), 2f, 2.63f, 2f, 2.54f, "High, high");
  }

  [Theory]
  [InlineData(EnOpeningKind.Doorway, 0f)]
  [InlineData(EnOpeningKind.Arch, 0f)]
  [InlineData(EnOpeningKind.Window, 0.18f)]
  [InlineData(EnOpeningKind.Vent, 0.18f)]
  public void DoorsAndArches_ReachDownToTheirRectsEdge(EnOpeningKind kind, float bottom)
  {
    // Arrange: An opening that starts 0.18 m up.
    var rect = new LilFaceRect(EnDimension.X, 3, 1, 0, 1, 2);
    var editor = With(kind, rect, new LilInset(0.1f, 0.2f, 0.1f, 0.1f), new LilInset(0f, 0.02f, 0f, 0f));

    // Act/Assert: Only what stands on the floor takes what is below.
    AssertSpan(InFace(editor, rect.GetFace(1, 0)), 1.1f, 1.9f, bottom, 1f, $"{kind}");
  }

  [Fact]
  public void FaceItDoesntReach_IsFree()
  {
    // Arrange: A window over three faces that is only in the middle one, and touches the first.
    var rect = new LilFaceRect(EnDimension.X, 3, 0, 1, 3, 1);
    var editor = With(EnOpeningKind.Window, rect, new LilInset(1.1f, 0.1f, 1.2f, 0.1f), new LilInset(0.1f, 0f, 0f, 0f));

    // Act/Assert: Nothing in the outer ones.
    Assert.Null(InFace(editor, rect.GetFace(0, 1)));
    AssertSpan(InFace(editor, rect.GetFace(1, 1)), 1f, 1.8f, 1.1f, 1.9f, "Middle");
    Assert.Null(InFace(editor, rect.GetFace(2, 1)));
  }

  [Theory]
  [InlineData(EnFaceSide.A)]
  [InlineData(EnFaceSide.B)]
  public void Dressing_TakesTheWholeFace_OnItsSideOnly(EnFaceSide front)
  {
    // Arrange: A window with a dressing on its front.
    var rect = new LilFaceRect(EnDimension.X, 3, 1, 1, 1, 1);
    var editor = With(EnOpeningKind.Window, rect, new LilInset(0.2f, 0.2f, 0.2f, 0.2f), default);
    var window = editor.Map.Openings[0];
    (window.Front, window.DressingFront) = (front, editor.Intern("test.dressing"));

    // Act/Assert: Whole there; the clear area on the other side, and when nobody asks about dressings.
    AssertSpan(InFace(editor, rect.GetFace(1, 1), front), 1f, 2f, 1f, 2f, "Dressed");
    AssertSpan(InFace(editor, rect.GetFace(1, 1), front.Opposite()), 1.2f, 1.8f, 1.2f, 1.8f, "Bare");
    AssertSpan(InFace(editor, rect.GetFace(1, 1)), 1.2f, 1.8f, 1.2f, 1.8f, "Frame alone");
  }

  [Fact]
  public void WhateverIsBroken_TakesTheWholeFace()
  {
    // Arrange: A window that would leave wall on every side.
    var rect = new LilFaceRect(EnDimension.X, 3, 1, 1, 1, 1);
    var face = rect.GetFace(1, 1);

    // Act/Assert: No such opening; a face elsewhere; an invalid inset or frame; a removed opening.
    var editor = With(EnOpeningKind.Window, rect, Inset, Frame);
    AssertSpan(OpeningOutline.InFace(editor.Map, face, 2, null), 1f, 2f, 1f, 2f, "Unknown");
    AssertSpan(InFace(editor, rect.GetFace(2, 1)), 2f, 3f, 1f, 2f, "Outside its rect");
    AssertSpan(InFace(editor, new LilFaceRef(new LilPoint(2, 1, 1), EnDimension.X)), 1f, 2f, 1f, 2f, "On another plane");
    Break("Inset", window => window.Inset = window.Inset with { MinU = float.NaN });
    Break("Frame", window => window.Frame = window.Frame with { MinU = 0.5f });
    Break("Removed", window => window.Removed = true);

    void Break(string what, Action<LilOpening> change)
    {
      var broken = With(EnOpeningKind.Window, rect, Inset, Frame);
      change(broken.Map.Openings[0]);
      AssertSpan(InFace(broken, face), 1f, 2f, 1f, 2f, what);
    }
  }
}
