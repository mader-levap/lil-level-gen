using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Stacking;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of <see cref="SupportFrame"/>: the face a support rests on, its rest frame, and the compartment cap of a chain.
/// Room and types: <see cref="Helpers.TestMaps.Stacking"/>.
/// </summary>
public sealed class SupportFrameTests
{
  /// <summary>Tolerance of vector and height comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>A crate on its side (resting on −X).</summary>
  private static readonly Quaternion OnItsSide = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);

  /// <summary>The resting face of one entity of the editor's map.</summary>
  private static EnRestFaces Face(LevelMapEditor editor, int id) => SupportFrame.RestingFace(editor.Map, editor.Map.Entities[id - 1]);

  /// <summary>Roots: on the floor or unmounted, on the ceiling, on a wall, on their side, tilted.</summary>
  public sealed class RootTests
  {
    [Fact]
    public void RestingFace_OfRoots_FollowsTheirMount()
    {
      // Arrange: An unmounted table, a nightstand fixed upside down to the ceiling, a wall shelf, a crate on its side
      // on the floor, and a crate tipped onto an edge on the floor.
      var editor = CreateEditor();
      var table = editor.AddEntity(Grid(Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
      var nightstand = editor.AddEntity(Grid(Nightstand, new Vector3(0.5f, 2.5f, 2f), new LilPoint(0, 2, 1), EnMount.Ceiling, UpsideDown));
      var shelf = editor.AddEntity(Grid(WallShelf, new Vector3(1.5f, 0f, 1.5f), new LilPoint(1, 0, 1), EnMount.YMinus));
      var side = editor.AddEntity(Grid(SideCrate, new Vector3(2.7f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor, OnItsSide));
      var tipped = editor.AddEntity(Grid(SideCrate, new Vector3(2.2f, 2.5f, 0f), new LilPoint(2, 2, 0), EnMount.Floor,
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.3f)));

      // Act/Assert: Bottom unless the floor or ceiling mount turns another face toward it; none when tilted on it.
      Assert.Equal(EnRestFaces.Bottom, Face(editor, table));
      Assert.Equal(EnRestFaces.Bottom, Face(editor, nightstand));
      Assert.Equal(EnRestFaces.Bottom, Face(editor, shelf));
      Assert.Equal(EnRestFaces.XMinus, Face(editor, side));
      Assert.Equal(EnRestFaces.None, Face(editor, tipped));
    }

    [Fact]
    public void Frame_TurnsTheRestingFaceDown()
    {
      // Arrange: The crate on its side on the floor, and the nightstand on the ceiling.
      var editor = CreateEditor();
      var side = editor.Map.Entities[editor.AddEntity(Grid(SideCrate, new Vector3(2.7f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor, OnItsSide)) - 1];
      var nightstand = editor.Map.Entities[editor.AddEntity(Grid(Nightstand, new Vector3(0.5f, 2.5f, 2f), new LilPoint(0, 2, 1), EnMount.Ceiling,
        UpsideDown)) - 1];

      // Act: Each frame's +Z, and the up from the face.
      var sideUp = Vector3.Transform(Vector3.UnitZ, SupportFrame.Frame(side, EnRestFaces.XMinus));
      var nightstandUp = Vector3.Transform(Vector3.UnitZ, SupportFrame.Frame(nightstand, EnRestFaces.Bottom));

      // Assert: Up for the crate, down for the upside-down nightstand; UpOf agrees.
      Assert.True(Vector3.Distance(sideUp, Vector3.UnitZ) <= Tolerance, $"Side crate up {sideUp}.");
      Assert.True(Vector3.Distance(nightstandUp, -Vector3.UnitZ) <= Tolerance, $"Nightstand up {nightstandUp}.");
      Assert.True(Vector3.Distance(SupportFrame.UpOf(side, EnRestFaces.XMinus), sideUp) <= Tolerance, "UpOf matches the frame.");
    }

    [Fact]
    public void SurfaceBounds_OfASideSurface_StandsFlatAtItsHeight()
    {
      // Arrange: The side crate's surface for resting on −X: the plane x = 0.6 of its local box.
      var editor = CreateEditor();
      var surface = editor.Map.EntityTypes[SideCrate].Surfaces[1];

      // Act: Its bounds in the rest frame.
      var (min, max) = SupportFrame.SurfaceBounds(surface);

      // Assert: In the rest frame it lies at height 0.6 m, flat, 0.6 × 0.6 m.
      Assert.True(MathF.Abs(min.Z - SideCrateSize) <= Tolerance && max.Z == min.Z, $"Bounds {min}..{max}.");
      Assert.True(MathF.Abs(max.X - min.X - SideCrateSize) <= Tolerance && MathF.Abs(max.Y - min.Y - SideCrateSize) <= Tolerance, $"Bounds {min}..{max}.");
    }
  }

  /// <summary>Carried supports and the compartments below them.</summary>
  public sealed class ChainTests
  {
    [Fact]
    public void RestingFace_OfCarried_IsTheRestFaceTurnedDown()
    {
      // Arrange: A lying and a standing book on the table.
      var editor = CreateEditor();
      var table = editor.AddEntity(Grid(Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
      var lying = editor.AddEntity(On(table, PileBook, new Vector3(1.3f, 1.5f, TableTop), new LilPoint(1, 1, 0)));
      var standing = editor.AddEntity(On(table, PileBook, new Vector3(1.7f, 1.5f, TableTop + BookHalfHeight), new LilPoint(1, 1, 0), BookStanding));

      // Act/Assert: Bottom for the lying one, XMinus for the standing one.
      Assert.Equal(EnRestFaces.Bottom, Face(editor, lying));
      Assert.Equal(EnRestFaces.XMinus, Face(editor, standing));
    }

    [Fact]
    public void CompartmentCap_IsTheTopOfTheCompartmentBelow_OrNoneOnATable()
    {
      // Arrange: A book in the bookcase's compartment, and a book on the table.
      var editor = CreateEditor();
      var bookcase = editor.AddEntity(Grid(Bookcase, new Vector3(1.5f, 0f, 0f), new LilPoint(1, 0, 0)));
      var inCompartment = editor.AddEntity(On(bookcase, PileBook, new Vector3(1.5f, 0.15f, CompartmentBottom), new LilPoint(1, 0, 0)));
      var table = editor.AddEntity(Grid(Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
      var onTable = editor.AddEntity(On(table, PileBook, new Vector3(1.5f, 1.5f, TableTop), new LilPoint(1, 1, 0)));
      var map = editor.Map;

      // Act: The cap above each book.
      var capped = SupportFrame.CompartmentCap(map, map.Entities[inCompartment - 1], Vector3.UnitZ);
      var open = SupportFrame.CompartmentCap(map, map.Entities[onTable - 1], Vector3.UnitZ);

      // Assert: The board above the compartment, at 0.45 m; nothing on the open table top.
      Assert.True(MathF.Abs(capped - CompartmentTop) <= Tolerance, $"Cap {capped}.");
      Assert.True(float.IsPositiveInfinity(open), $"Cap {open}.");
    }
  }
}
