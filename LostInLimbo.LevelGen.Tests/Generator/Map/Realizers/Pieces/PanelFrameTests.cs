using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="PanelFrame"/>: rotations of flat pieces on the three kinds of planes.</summary>
public sealed class PanelFrameTests
{
  /// <summary>Every normal, unturned and turned.</summary>
  public static TheoryData<EnDimension, bool> Frames => new()
  {
    { EnDimension.X, false }, { EnDimension.X, true }, { EnDimension.Y, false }, { EnDimension.Y, true }, { EnDimension.Z, false }, { EnDimension.Z, true },
  };

  [Theory]
  [MemberData(nameof(Frames))]
  public void Rotation_MapsLocalXToUAndLocalZToV_AndFacesItsFront(EnDimension normal, bool isTurned)
  {
    // Act: Rotate the local axes.
    var rotation = PanelFrame.Rotation(normal, isTurned);
    var (x, y, z) = (Vector3.Transform(Vector3.UnitX, rotation), Vector3.Transform(Vector3.UnitY, rotation), Vector3.Transform(Vector3.UnitZ, rotation));

    // Assert: Local X runs along U, against it when turned; local Z along V always; local Y along the normal, toward the front side.
    Assert.True(Near(x, isTurned ? -Unit(normal.GetU()) : Unit(normal.GetU())), $"Local X → {x}.");
    Assert.True(Near(z, Unit(normal.GetV())), $"Local Z → {z}.");
    Assert.True(Near(y, PanelFrame.SignOf(PanelFrame.FrontOf(normal, isTurned)) * Unit(normal)), $"Local Y → {y}.");
  }

  [Theory]
  [MemberData(nameof(Frames))]
  public void StepToWorld_IsTheStepRotated(EnDimension normal, bool isTurned)
  {
    // Arrange: Another length along each axis.
    var step = new Vector3(0.1f, 0.2f, -0.3f);

    // Act/Assert: The same as with the rotation of the model.
    var world = PanelFrame.StepToWorld(normal, isTurned, step);
    Assert.True(Near(world, Vector3.Transform(step, PanelFrame.Rotation(normal, isTurned))), $"{world}.");
  }

  [Theory]
  [MemberData(nameof(Frames))]
  public void TryRead_GivesBackWhatTheRotationIsFor(EnDimension normal, bool isTurned)
  {
    // Act/Assert: The rotation says which it is; facing its front needs exactly that turn.
    Assert.True(PanelFrame.TryRead(PanelFrame.Rotation(normal, isTurned), out var readNormal, out var readTurned));
    Assert.Equal((normal, isTurned), (readNormal, readTurned));
    Assert.Equal(isTurned, PanelFrame.IsTurned(normal, PanelFrame.FrontOf(normal, isTurned)));
  }

  [Fact]
  public void TryRead_OfAnotherRotation_IsFalse()
  {
    // Act/Assert: 45° about Z lies on no plane.
    Assert.False(PanelFrame.TryRead(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4), out _, out _));
  }

  [Theory]
  [MemberData(nameof(Frames))]
  public void ToLocal_NamesTheLocalSideThatFacesAWorldSide(EnDimension normal, bool isTurned)
  {
    // Arrange: The world directions by side.
    (EnPieceSides Side, Vector3 Outward)[] sides =
    [
      (EnPieceSides.MinX, -Vector3.UnitX), (EnPieceSides.MaxX, Vector3.UnitX), (EnPieceSides.MinY, -Vector3.UnitY),
      (EnPieceSides.MaxY, Vector3.UnitY), (EnPieceSides.MinZ, -Vector3.UnitZ), (EnPieceSides.MaxZ, Vector3.UnitZ),
    ];
    foreach (var (side, outward) in sides)
    {
      // Act: The local side.
      var local = PanelFrame.ToLocal(side, normal, isTurned);

      // Assert: Turned into the world, it faces that way.
      var turned = Vector3.Transform(sides.Single(entry => entry.Side == local).Outward, PanelFrame.Rotation(normal, isTurned));
      Assert.True(Near(turned, outward), $"{side} → {local}, which faces {turned}.");
    }

    // Act/Assert: Several sides at once.
    Assert.Equal(EnPieceSides.All, PanelFrame.ToLocal(EnPieceSides.All, normal, isTurned));
  }

  [Theory]
  [MemberData(nameof(Frames))]
  public void Corner_IsWhereTheRotatedPieceStarts(EnDimension normal, bool isTurned)
  {
    // Arrange: A rectangle at some depth.
    var span = new PlaneSpan(1f, 3f, 2f, 2.5f);

    // Act: Lay a piece from its corner over it.
    var corner = PanelFrame.Corner(normal, isTurned, 0.4f, span);
    var end = corner + Vector3.Transform(new Vector3(span.SizeU, 0, span.SizeV), PanelFrame.Rotation(normal, isTurned));

    // Assert: It covers just the rectangle.
    Assert.True(Near(Vector3.Min(corner, end), PanelFrame.ToWorld(normal, 0.4f, 1f, 2f)) && Near(Vector3.Max(corner, end), PanelFrame.ToWorld(normal, 0.4f, 3f, 2.5f)),
      $"From {corner} to {end}.");
    Assert.Equal((0.4f, isTurned ? 3f : 1f, 2f), PanelFrame.FromWorld(normal, corner));
  }
}
