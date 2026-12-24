using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.RealizerMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="SeamEdge"/> and <see cref="PanelFrame.EdgeRotation"/>: what lies around an edge, and the way its seams face.</summary>
public sealed class SeamEdgeTests
{
  /// <summary>Every direction of an edge in every plane, on both sides.</summary>
  public static TheoryData<EnDimension, EnDimension, EnFaceSide> Edges
  {
    get
    {
      var data = new TheoryData<EnDimension, EnDimension, EnFaceSide>();
      foreach (var along in Enum.GetValues<EnDimension>())
        foreach (var normal in Enum.GetValues<EnDimension>().Where(axis => axis != along))
          foreach (var side in Enum.GetValues<EnFaceSide>())
            data.Add(along, normal, side);
      return data;
    }
  }

  [Theory]
  [MemberData(nameof(Edges))]
  public void Rotation_LaysTheModelAlongTheEdge_WithItsMinusZSideOverTheRightFace(EnDimension along, EnDimension normal, EnFaceSide side)
  {
    // Arrange: An edge; the direction out of the surface on that side.
    var edge = new SeamEdge(new LilPoint(3, 4, 5), along, normal);
    var outward = PanelFrame.SignOf(side) * Unit(normal);

    // Act: Rotate the model's axes.
    var rotation = PanelFrame.EdgeRotation(along, normal, side);
    var (x, y, z) = (Vector3.Transform(Vector3.UnitX, rotation), Vector3.Transform(Vector3.UnitY, rotation), Vector3.Transform(Vector3.UnitZ, rotation));

    // Assert: Local X along the edge, local Y out of the surface, and local Z from one face to the other, as X × Y says.
    Assert.True(Near(x, Unit(along)) && Near(y, outward), $"Local X → {x}, Y → {y}.");
    Assert.True(Near(z, Vector3.Cross(Unit(along), outward)), $"Local Z → {z}.");

    // Assert: The −Z side lies over the first face exactly when local Z points toward the second one.
    Assert.Equal(Vector3.Dot(z, Unit(edge.Across)) > 0, edge.IsFirstAtMinusZ(side));
  }

  [Theory]
  [MemberData(nameof(Edges))]
  public void Cells_AreThoseOfTheTwoFaces_AndOfTheFacesStandingOnTheEdge(EnDimension along, EnDimension normal, EnFaceSide side)
  {
    // Arrange: An edge.
    var edge = new SeamEdge(new LilPoint(3, 4, 5), along, normal);

    // Assert: The faces lie in the plane before and after the edge; the standing one starts at it.
    Assert.Equal((edge.Start, edge.Start.Move(edge.Across, -1)), (edge.Second.Cell, edge.First.Cell));
    Assert.Equal((edge.Across, normal, normal), (edge.Standing(side).Axis, edge.First.Axis, edge.Second.Axis));

    // Assert: The box holds the cells on both sides of each, and nothing else.
    LilFaceRef[] faces = [edge.First, edge.Second, edge.Standing(EnFaceSide.A), edge.Standing(EnFaceSide.B)];
    var cells = faces.SelectMany(face => new[] { face.GetCell(EnFaceSide.A), face.GetCell(EnFaceSide.B) }).Distinct().ToList();
    Assert.True(cells.Count == 4 && cells.All(edge.Cells.Contains), $"{string.Join(", ", cells)} in {edge.Cells}.");
    Assert.Equal(4, edge.Cells.Size.X * edge.Cells.Size.Y * edge.Cells.Size.Z);
  }

  [Theory]
  [MemberData(nameof(Edges))]
  public void Position_IsTheLowerEnd_OnTheSurface(EnDimension along, EnDimension normal, EnFaceSide side)
  {
    // Act/Assert: The vertex, moved out by half the thickness.
    var position = new SeamEdge(new LilPoint(3, 4, 5), along, normal).PositionAt(side, 0.25f);
    Assert.True(Near(position, new Vector3(3, 4, 5) + 0.25f * PanelFrame.SignOf(side) * Unit(normal)), $"At {position}.");
  }

  [Fact]
  public void Rotation_AlongTheNormal_Throws()
  {
    // Act/Assert: An edge lies in its plane.
    Assert.Throws<ArgumentException>(() => PanelFrame.EdgeRotation(EnDimension.X, EnDimension.X, EnFaceSide.A));
  }
}
