using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Placeholder;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Placeholder;

/// <summary>
/// Tests of <see cref="LilPiece.HiddenSides"/> as placeholder realization sets it (<see cref="PlaceholderHiddenSides"/>,
/// <see cref="PlaceholderPieceBoxes"/>): on hand-made maps, and after edits.
/// </summary>
public sealed class PlaceholderHiddenSidesTests
{
  #region Helpers

  /// <summary>The four thin sides of a panel, along its local axes.</summary>
  private const EnPieceSides Rims = EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MinZ | EnPieceSides.MaxZ;

  /// <summary>A map of one space whose cells around the origin all belong to one area, with walls set by hand.</summary>
  private sealed class Plan
  {
    /// <summary>Boundary types: opaque walls and slabs of two thicknesses, and a glass wall as thick as the thin one.</summary>
    public readonly ushort Wall, ThickWall, Slab, ThickSlab, Glass;

    /// <summary>Create without faces.</summary>
    public Plan()
    {
      Editor.AddSpace();
      var area = Editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
      Editor.FillOwners(1, new LilBox(new LilPoint(-20, -20, -8), new LilPoint(80, 40, 28)), area);
      const EnBoundaryFlags opaque = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;
      ushort Type(string key, EnBoundaryKind kind, float thickness, EnBoundaryFlags flags) =>
        Editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = key, Kind = kind, Flags = flags, Thickness = thickness });
      Wall = Type("wall", EnBoundaryKind.Wall, 0.2f, opaque);
      ThickWall = Type("wall.thick", EnBoundaryKind.Wall, 0.5f, opaque);
      Slab = Type("slab", EnBoundaryKind.Slab, 0.2f, opaque);
      ThickSlab = Type("slab.thick", EnBoundaryKind.Slab, 0.4f, opaque);
      Glass = Type("glass", EnBoundaryKind.Wall, 0.2f, EnBoundaryFlags.BlocksMovement);
    }

    /// <summary>Editor of the map.</summary>
    public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

    /// <summary>The map.</summary>
    public LilMap Map => Editor.Map;

    /// <summary>Put a boundary on a rect of faces.</summary>
    public Plan Fill(EnDimension axis, int plane, int minU, int minV, int sizeU, int sizeV, ushort type)
    {
      Editor.FillFaces(1, new LilFaceRect(axis, plane, minU, minV, sizeU, sizeV), new LilFace(type, 0, 0, 0));
      return this;
    }

    /// <summary>Cut a window or door; returns its id.</summary>
    public int Cut(LilFaceRect rect, LilInset inset, EnOpeningKind kind = EnOpeningKind.Window) =>
      Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = rect, Kind = kind, Inset = inset, PassableFrom = EnOpeningPass.Both });

    /// <summary>Make a cell solid.</summary>
    public Plan Solid(int x, int y, int z)
    {
      Editor.SetCell(1, new LilPoint(x, y, z), LilCell.Solid());
      return this;
    }

    /// <summary>Realize.</summary>
    public Plan Realize()
    {
      MapRealizerPlaceholder.Realize(Editor);
      return this;
    }

    /// <summary>The panel at in-plane coordinates of a plane.</summary>
    public LilPiece Panel(EnDimension axis, int plane, int u, int v) =>
      Assert.Single(Map.Pieces, piece => piece.Source.Rect == new LilFaceRect(axis, plane, u, v, 1, 1));

    /// <summary>The panels.</summary>
    public IEnumerable<LilPiece> Panels => Map.Pieces.Where(piece => piece.Source.Kind == EnPieceSource.Faces);

    /// <summary>The notch and strip fillers.</summary>
    public IEnumerable<LilPiece> Fillers =>
      Map.Pieces.Where(piece => Map.Strings[piece.AssetKey] is MapRealizerPlaceholder.FillerKey or MapRealizerPlaceholder.Filler3Key);

    /// <summary>Pieces of a full realization of the same content.</summary>
    public LilMap FullyRealized()
    {
      var copy = WorldCopy.Copy(new LilWorld { Map = Map })!.Map;
      copy.Pieces.Clear();
      copy.RealizedRevision = -1;
      MapRealizerPlaceholder.Realize(new LevelMapEditor(copy, 1));
      return copy;
    }
  }

  /// <summary>Assert the hidden sides of a piece.</summary>
  private static void AssertHidden(EnPieceSides expected, LilPiece piece, string what) =>
    Assert.True(piece.HiddenSides == expected, $"{what}: hidden {piece.HiddenSides}, expected {expected}.");

  /// <summary>Number of hidden sides.</summary>
  private static int Count(EnPieceSides sides) => BitOperations.PopCount((uint)sides);

  #endregion

  /// <summary>Hidden sides after one full realization.</summary>
  public sealed class HandMadeMapTests
  {
    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    [InlineData(EnDimension.Z)]
    public void PanelsInLine_HideTheRimsBetweenThem_AlongLocalAxes(EnDimension axis)
    {
      // Arrange/Act: 2 × 2 panels on one plane, realized.
      var plan = new Plan();
      plan.Fill(axis, 0, 0, 0, 2, 2, axis == EnDimension.Z ? plan.Slab : plan.Wall).Realize();

      // Assert: Local X runs along U and local Z along V on every axis; free ends and large sides stay.
      AssertHidden(EnPieceSides.MaxX | EnPieceSides.MaxZ, plan.Panel(axis, 0, 0, 0), "(0, 0)");
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxZ, plan.Panel(axis, 0, 1, 0), "(1, 0)");
      AssertHidden(EnPieceSides.MaxX | EnPieceSides.MinZ, plan.Panel(axis, 0, 0, 1), "(0, 1)");
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MinZ, plan.Panel(axis, 0, 1, 1), "(1, 1)");
    }

    [Theory]
    [InlineData(EnDimension.X, EnPieceSides.MaxY, EnPieceSides.MinY)]
    [InlineData(EnDimension.Y, EnPieceSides.MinY, EnPieceSides.MaxY)]
    [InlineData(EnDimension.Z, EnPieceSides.MaxY, EnPieceSides.MinY)]
    public void PanelAgainstSolidCells_HidesItsLargeSideThere(EnDimension axis, EnPieceSides sideA, EnPieceSides sideB)
    {
      // Arrange: One panel on plane 1; a solid cell before it (side A), behind it (side B), or both.
      LilPiece Panel(bool before, bool behind)
      {
        var plan = new Plan();
        plan.Fill(axis, 1, 0, 0, 1, 1, axis == EnDimension.Z ? plan.Slab : plan.Wall);
        if (before) plan.Editor.SetCell(1, FaceAddressing.ToPoint(axis, 0, 0, 0), LilCell.Solid());
        if (behind) plan.Editor.SetCell(1, FaceAddressing.ToPoint(axis, 1, 0, 0), LilCell.Solid());
        return plan.Realize().Panel(axis, 1, 0, 0);
      }

      // Act/Assert: The local side that faces the solid cell; the rims lie on the cells' planes and stay.
      AssertHidden(sideA, Panel(true, false), "Solid before");
      AssertHidden(sideB, Panel(false, true), "Solid behind");
      AssertHidden(sideA | sideB, Panel(true, true), "Solid on both sides");
    }

    [Fact]
    public void LoneWall_HidesNothing()
    {
      // Arrange/Act: One panel.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Realize();

      // Assert: Everything shows.
      AssertHidden(EnPieceSides.None, plan.Panel(EnDimension.Y, 0, 0, 0), "Lone wall");
    }

    [Fact]
    public void PanelsOfDifferentThickness_OnlyTheThickerOnesRimStays()
    {
      // Arrange: A thin and a thick wall in line.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Fill(EnDimension.Y, 0, 1, 0, 1, 1, plan.ThickWall);

      // Act: Realize.
      plan.Realize();

      // Assert: The thin one's end lies within the thick one, not the other way round.
      AssertHidden(EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 0, 0, 0), "Thin wall");
      AssertHidden(EnPieceSides.None, plan.Panel(EnDimension.Y, 0, 1, 0), "Thick wall");
    }

    [Fact]
    public void GlassWall_HidesNothingBesideIt_ButItsOwnRimIsHidden()
    {
      // Arrange: An opaque and a see-through wall in line, equally thick.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall).Fill(EnDimension.Y, 0, 1, 0, 1, 1, plan.Glass);

      // Act: Realize.
      plan.Realize();

      // Assert: The wall's end shows through the glass.
      AssertHidden(EnPieceSides.None, plan.Panel(EnDimension.Y, 0, 0, 0), "Opaque wall");
      AssertHidden(EnPieceSides.MinX, plan.Panel(EnDimension.Y, 0, 1, 0), "Glass wall");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosedHouseWithPartitions_ShowsNoRim_AndFillersOnlyTheirOuterSides(bool isThick)
    {
      // Arrange: A closed 4 × 4 × 2 house: L corners of walls and slabs all around; inside two walls that cross at
      // (2, 2), T joints where they meet the outer walls, floor and roof.
      var plan = new Plan();
      var (wall, slab) = isThick ? (plan.ThickWall, plan.ThickSlab) : (plan.Wall, plan.Slab);
      foreach (var plane in new[] { 0, 4 }) plan.Fill(EnDimension.X, plane, 0, 0, 4, 2, wall).Fill(EnDimension.Y, plane, 0, 0, 4, 2, wall);
      plan.Fill(EnDimension.Z, 0, 0, 0, 4, 4, slab).Fill(EnDimension.Z, 2, 0, 0, 4, 4, slab);
      plan.Fill(EnDimension.X, 2, 0, 0, 4, 2, plan.Wall).Fill(EnDimension.Y, 2, 0, 0, 4, 2, plan.Wall);

      // Act: Realize.
      plan.Realize();

      // Assert: Panels show exactly their two large sides.
      foreach (var panel in plan.Panels) AssertHidden(Rims, panel, $"Panel {panel.Source.Rect}");

      // Assert: Fillers close the outer edges: two sides show along an edge, three at one of the 8 corners.
      var visible = plan.Fillers.Select(filler => 6 - Count(filler.HiddenSides)).ToArray();
      Assert.True(visible.Length > 8, $"{visible.Length} fillers.");
      Assert.True(visible.All(count => count is 2 or 3), $"Visible sides per filler: {string.Join(", ", visible)}.");
      Assert.True(visible.Count(count => count == 3) == 8, $"{visible.Count(count => count == 3)} fillers show three sides.");

      // Assert: They face away from the house, whose middle is (2, 2, 1).
      foreach (var filler in plan.Fillers)
      {
        var middle = filler.Position + filler.Scale / 2 - new Vector3(2, 2, 1);
        foreach (var (side, outward) in new[]
          {
            (EnPieceSides.MinX, -middle.X), (EnPieceSides.MaxX, middle.X), (EnPieceSides.MinY, -middle.Y), (EnPieceSides.MaxY, middle.Y),
            (EnPieceSides.MinZ, -middle.Z), (EnPieceSides.MaxZ, middle.Z),
          })
          Assert.True((filler.HiddenSides & side) != 0 || outward > 0, $"Filler at {filler.Position}, size {filler.Scale}, shows {side} toward the inside.");
      }
    }

    [Fact]
    public void HoleInAWall_LeavesItsFourSidesOpen()
    {
      // Arrange: A 3 × 3 wall with a hole in the middle.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), default, EnOpeningKind.Hole);

      // Act: Realize.
      plan.Realize();

      // Assert: Each neighbor shows its rim toward the hole and its free outer one.
      AssertHidden(EnPieceSides.MinZ | EnPieceSides.MaxZ, plan.Panel(EnDimension.Y, 0, 0, 1), "Left");
      AssertHidden(EnPieceSides.MinZ | EnPieceSides.MaxZ, plan.Panel(EnDimension.Y, 0, 2, 1), "Right");
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 0, 1, 0), "Below");
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 0, 1, 2), "Above");
    }

    [Fact]
    public void RoofReachingPastItsWall_ShowsItsEdge_NotTheWallsTop()
    {
      // Arrange: A wall on plane y = 2 with a roof on it that ends one cell past it.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 2, 0, 0, 3, 1, plan.Wall).Fill(EnDimension.Z, 1, 0, 0, 3, 3, plan.Slab);

      // Act: Realize.
      plan.Realize();

      // Assert: The roof's outermost blocks show the rim at y = 3; the wall's top is under the roof.
      AssertHidden(Rims & ~EnPieceSides.MaxZ, plan.Panel(EnDimension.Z, 1, 1, 2), "Roof's edge");
      AssertHidden(Rims, plan.Panel(EnDimension.Z, 1, 1, 1), "Roof beside the wall");
      AssertHidden(Rims & ~EnPieceSides.MinZ, plan.Panel(EnDimension.Y, 2, 1, 0), "Wall");
    }

    [Theory]
    [InlineData(EnDimension.X)]
    [InlineData(EnDimension.Y)]
    public void WallAroundAWindow_HidesItsRimsOnlyWhereTheFrameIs(EnDimension axis)
    {
      // Arrange: A 3 × 3 wall with a window in the middle that has a jamb at minimum U and a sill, nothing else.
      var plan = new Plan();
      plan.Fill(axis, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(axis, 0, 1, 1, 1, 1), new LilInset(0.1f, 0.05f, 0, 0));

      // Act: Realize.
      plan.Realize();

      // Assert: Hidden toward jamb and sill; open toward the clear area on the two other sides.
      AssertHidden(EnPieceSides.MinZ | EnPieceSides.MaxZ | EnPieceSides.MaxX, plan.Panel(axis, 0, 0, 1), "At the jamb");
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX | EnPieceSides.MaxZ, plan.Panel(axis, 0, 1, 0), "At the sill");
      AssertHidden(EnPieceSides.MinZ | EnPieceSides.MaxZ, plan.Panel(axis, 0, 2, 1), "At the open side");
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(axis, 0, 1, 2), "At the open top");
    }

    [Fact]
    public void JambCutOffByTheClearArea_DoesntHideTheWholeRimAbove()
    {
      // Arrange: A window with jambs but no lintel: the wall above touches the jambs' tops and the clear area.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), new LilInset(0.2f, 0.1f, 0.2f, 0));

      // Act/Assert: Partly covered is not hidden.
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, plan.Realize().Panel(EnDimension.Y, 0, 1, 2), "Above");
    }

    [Fact]
    public void OpeningsAndEntities_HaveNoHiddenSides()
    {
      // Arrange: A window whose frame lies in a wall, and a crate in the corner of a floor and that wall.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall).Fill(EnDimension.Z, 0, 0, 0, 3, 3, plan.Slab);
      plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), new LilInset(0.1f, 0.1f, 0.1f, 0.1f));
      var crate = plan.Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "crate", BoxMin = new(-0.3f, -0.3f, 0), BoxMax = new(0.3f, 0.3f, 0.6f), Occupancy = EnOccupancy.Body,
      });
      plan.Editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = crate, SpaceId = 1, Position = new(0.5f, 0.5f, 0), Anchor = new(0, 0, 0), Mount = EnMount.Floor,
        Rotation = Quaternion.Identity,
      });

      // Act: Realize.
      plan.Realize();

      // Assert: The consumer draws both whole.
      var others = plan.Map.Pieces.Except(plan.Panels).Except(plan.Fillers).ToArray();
      Assert.True(others.Length == 2, $"{others.Length} pieces.");
      Assert.All(others, piece => AssertHidden(EnPieceSides.None, piece, $"{piece.Source.Kind}"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PlaceholderRoom_HidesNoSpotThatCanBeSeen(long seed)
    {
      // Arrange: A completed placeholder map: opaque boxes of its panels and fillers, and its openings' frames as the
      // piece's rect less the clear area.
      var map = CompletedMap(seed);
      var boxes = map.Pieces.Select(piece => (Piece: piece, Box: BoxOf(map, piece))).Where(entry => entry.Box is not null)
        .Select(entry => (entry.Piece, Box: entry.Box!.Value)).ToList();
      const float step = 0.002f; // more than the tolerance
      const float rounding = 0.0001f; // spots lie on joints between boxes too
      var hiddenSides = 0;

      // Act/Assert: Just outside many spots of every hidden side lies another box, or the spot lies on another drawn side.
      foreach (var (piece, box) in boxes.Where(entry => entry.Piece.HiddenSides != EnPieceSides.None))
      {
        var size = box.Max - box.Min;
        foreach (var (side, normal, u, v) in new[]
          {
            (EnPieceSides.MinX, -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ), (EnPieceSides.MaxX, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            (EnPieceSides.MinY, -Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ), (EnPieceSides.MaxY, Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
            (EnPieceSides.MinZ, -Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (EnPieceSides.MaxZ, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
          })
        {
          if (!IsHidden(piece, normal)) continue;
          hiddenSides++;
          var middle = (box.Min + box.Max) / 2 + normal * MathF.Abs(Vector3.Dot(size, normal)) / 2;
          for (var i = -4; i <= 4; i++)
          for (var j = -4; j <= 4; j++)
          {
            var spot = middle + u * (Vector3.Dot(size, u) - 2 * step) * i / 8 + v * (Vector3.Dot(size, v) - 2 * step) * j / 8;
            var isCovered = boxes.Any(other => !ReferenceEquals(other.Piece, piece) && (Holds(other.Box, other.Piece, spot + normal * step)
              || (Holds(other.Box, other.Piece, spot - normal * step) && !IsHidden(other.Piece, normal))));
            Assert.True(isCovered, $"Seed {seed}: {piece} hides {side}, but {spot} can be seen.");
          }
        }
      }
      Assert.True(hiddenSides > 500, $"Only {hiddenSides} hidden sides.");

      bool Holds((Vector3 Min, Vector3 Max) box, LilPiece piece, Vector3 spot) =>
        Vector3.Min(spot, box.Min - new Vector3(rounding)) == box.Min - new Vector3(rounding)
        && Vector3.Max(spot, box.Max + new Vector3(rounding)) == box.Max + new Vector3(rounding) && !IsClear(map, piece, spot);
    }

    /// <summary>A completed and realized placeholder map.</summary>
    private static LilMap CompletedMap(long seed)
    {
      var world = MapRunHelpers.NewWorld();
      var generator = new LevelGen.Internal.Generator.Map.MapGenerator(
        LevelGen.Data.Config.CnfLevelGeneration.Default with { General = new LevelGen.Data.Config.CnfGeneral { Seed = seed } }, world,
        new LevelGen.Internal.Generator.Map.Builders.Placeholder.MapBuilderPlaceholder(),
        name => LevelGen.Internal.Generator.Map.Builders.MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
      MapRunHelpers.RunToCompletion(generator);
      generator.Realize();
      return world.Map;
    }

    /// <summary>Whether a piece hides its side facing a world direction, by turning each of its local sides.</summary>
    private static bool IsHidden(LilPiece piece, Vector3 direction)
    {
      (EnPieceSides Side, Vector3 Outward)[] sides =
      [
        (EnPieceSides.MinX, -Vector3.UnitX), (EnPieceSides.MaxX, Vector3.UnitX), (EnPieceSides.MinY, -Vector3.UnitY),
        (EnPieceSides.MaxY, Vector3.UnitY), (EnPieceSides.MinZ, -Vector3.UnitZ), (EnPieceSides.MaxZ, Vector3.UnitZ),
      ];
      return (piece.HiddenSides & sides.Single(side => Vector3.Dot(Vector3.Transform(side.Outward, piece.Rotation), direction) > 0.9f).Side) != 0;
    }

    /// <summary>The box of a panel, filler, door or window (clear area included); null for other pieces.</summary>
    private static (Vector3 Min, Vector3 Max)? BoxOf(LilMap map, LilPiece piece)
    {
      if (map.Strings[piece.AssetKey] is MapRealizerPlaceholder.FillerKey or MapRealizerPlaceholder.Filler3Key)
        return (piece.Position, piece.Position + piece.Scale);
      if ((piece.Source.Rect ?? (piece.Source.Kind == EnPieceSource.Opening ? map.Openings[piece.Source.Id - 1].Rect : null)) is not { } rect) return null;
      var half = map.BoundaryTypes[map.Spaces[0].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType].Thickness / 2;
      var a = piece.Position + Vector3.Transform(new Vector3(0, -half, 0), piece.Rotation);
      var b = piece.Position + Vector3.Transform(new Vector3(piece.Scale.X, half, piece.Scale.Z), piece.Rotation);
      return (Vector3.Min(a, b), Vector3.Max(a, b));
    }

    /// <summary>Whether a spot lies in the clear area of a door or window.</summary>
    private static bool IsClear(LilMap map, LilPiece piece, Vector3 spot)
    {
      if (piece.Source.Kind != EnPieceSource.Opening || map.Strings[piece.AssetKey] is MapRealizerPlaceholder.FillerKey or MapRealizerPlaceholder.Filler3Key)
        return false;
      var opening = map.Openings[piece.Source.Id - 1];
      var (rect, inset, key) = (opening.Rect, opening.Inset, map.Strings[piece.AssetKey]);
      var (u, v) = rect.Axis switch { EnDimension.X => (spot.Y, spot.Z), EnDimension.Y => (spot.X, spot.Z), _ => (spot.X, spot.Y) };
      var isJoinedMin = key is MapRealizerPlaceholder.WindowMiddleKey or MapRealizerPlaceholder.WindowRightKey;
      var isJoinedMax = key is MapRealizerPlaceholder.WindowMiddleKey or MapRealizerPlaceholder.WindowLeftKey;
      return (isJoinedMin || u > rect.MinU + inset.MinU) && (isJoinedMax || u < rect.MaxU - inset.MaxU) && v > rect.MinV + inset.MinV
        && v < rect.MaxV - inset.MaxV;
    }
  }

  /// <summary>The boxes of doors and windows.</summary>
  public sealed class FrameTests
  {
    /// <summary>Number of frame boxes of an opening's piece in a realized plan.</summary>
    private static int Bands(Plan plan, int opening)
    {
      var boxes = new HiddenSides();
      var piece = plan.Map.Pieces.Except(plan.Fillers).Single(piece => piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == opening);
      var pieceBoxes = new PlaceholderPieceBoxes(plan.Editor);
      Assert.True(pieceBoxes.ShapeOf(piece) == EnPieceShape.Opening, $"Shape {pieceBoxes.ShapeOf(piece)}.");
      var faces = plan.Map.Spaces[0].CreateAccessor();
      pieceBoxes.AddFrame(boxes, ref faces, piece);
      return boxes.Count;
    }

    [Theory]
    [InlineData(0.1f, 0.1f, 0.1f, 0.1f, 4)]
    [InlineData(0.1f, 0f, 0.1f, 0.1f, 3)]
    [InlineData(0f, 0f, 0f, 0f, 0)]
    public void Window_HasABandPerMargin(float minU, float minV, float maxU, float maxV, int expected)
    {
      // Arrange: A window in a 3 × 3 wall.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall);
      var window = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), new LilInset(minU, minV, maxU, maxV));

      // Act/Assert: One box per margin above 0.
      Assert.Equal(expected, Bands(plan.Realize(), window));
    }

    [Fact]
    public void WindowInACorner_HasNoJambWhereThePieceIsTrimmedFurther()
    {
      // Arrange: A window beside a thick wall that covers more of its rect (0.25 m) than its margin.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 3, 3, plan.Wall).Fill(EnDimension.X, 0, 0, 0, 3, 3, plan.ThickWall);
      var window = plan.Cut(new LilFaceRect(EnDimension.Y, 0, 0, 1, 1, 1), new LilInset(0.1f, 0.1f, 0.1f, 0.1f));

      // Act/Assert: Jamb at maximum U, sill and lintel.
      Assert.Equal(3, Bands(plan.Realize(), window));
    }

    [Fact]
    public void JoinedWindows_HaveNoJambBetweenThem()
    {
      // Arrange: Three joined windows with margins all around.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 5, 3, plan.Wall);
      var windows = Enumerable.Range(1, 3).Select(u => plan.Cut(new LilFaceRect(EnDimension.Y, 0, u, 1, 1, 1), new LilInset(0.1f, 0.1f, 0.1f, 0.1f))).ToArray();
      foreach (var (a, b) in windows.Zip(windows.Skip(1)))
        plan.Editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Joined, A = LilMapObjectRef.Opening(a), B = LilMapObjectRef.Opening(b) });

      // Act: Realize.
      plan.Realize();

      // Assert: The ends have one jamb each, the middle none; every part has a sill and a lintel.
      Assert.Equal([3, 2, 3], windows.Select(window => Bands(plan, window)));
    }
  }

  /// <summary>Realization after edits.</summary>
  public sealed class UpdateTests
  {
    /// <summary>Assert that a realized plan has the pieces of its full realization, hidden sides included, in any order.</summary>
    private static void AssertLikeFull(Plan plan)
    {
      var left = plan.Map.Pieces.ToHashSet();
      foreach (var piece in plan.FullyRealized().Pieces) Assert.True(left.Remove(piece), $"Missing: {piece}.");
      Assert.True(left.Count == 0, $"Too many: {string.Join("; ", left)}.");
    }

    /// <summary>Realize after an edit; returns the chunks a consumer must redraw.</summary>
    private static LilPoint[] RealizeAfter(Plan plan, Action edit)
    {
      var drawn = plan.Map.RealizedRevision;
      edit();
      Assert.True(MapRealizerPlaceholder.Realize(plan.Editor), "Nothing to realize.");
      return [.. plan.Map.Spaces[0].ChunksChangedSince(drawn)];
    }

    /// <summary>A realized wall along X through chunks 0 and 1, one cell high.</summary>
    private static Plan LongWall()
    {
      var plan = new Plan();
      return plan.Fill(EnDimension.Y, 4, 4, 1, 24, 1, plan.Wall).Realize();
    }

    [Fact]
    public void WallRemovedInTheNextChunk_ChangesOnlyTheNeighborsSides_AndStampsItsChunk()
    {
      // Arrange: Panels 15 and 16 of a wall lie in different chunks.
      var plan = LongWall();
      var before = plan.Panel(EnDimension.Y, 4, 15, 1);
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, before, "Before");

      // Act: Take panel 16 out.
      var redrawn = RealizeAfter(plan, () => plan.Fill(EnDimension.Y, 4, 16, 1, 1, 1, 0));

      // Assert: The same piece shows its end now, and both chunks are redrawn.
      var after = plan.Panel(EnDimension.Y, 4, 15, 1);
      Assert.True(ReferenceEquals(before, after), "Panel 15 should not be redone.");
      AssertHidden(EnPieceSides.MinX, after, "After");
      Assert.True(redrawn.SequenceEqual([new LilPoint(0, 0, 0), new LilPoint(1, 0, 0)]), $"Redrawn: {string.Join(", ", redrawn)}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void EditThatChangesNoNeighborsSides_StampsNoNeighborChunk()
    {
      // Arrange: The wall again.
      var plan = LongWall();
      var finish = plan.Editor.AddFinish("paint");

      // Act: Paint panel 16, right beside the chunk border.
      var redrawn = RealizeAfter(plan,
        () => plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(16, 4, 1), EnDimension.Y), new LilFace(plan.Wall, finish, finish, 0)));

      // Assert: Only its own chunk.
      Assert.True(redrawn.SequenceEqual([new LilPoint(1, 0, 0)]), $"Redrawn: {string.Join(", ", redrawn)}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void SolidCellInTheNextChunk_HidesTheWallsSide()
    {
      // Arrange: A wall on plane x = 16, whose faces belong to chunk 1.
      var plan = new Plan();
      plan.Fill(EnDimension.X, 16, 4, 1, 1, 1, plan.Wall).Realize();

      // Act/Assert: Fill the cell before it, in chunk 0: the wall's side there is hidden.
      RealizeAfter(plan, () => plan.Solid(15, 4, 1));
      AssertHidden(EnPieceSides.MaxY, plan.Panel(EnDimension.X, 16, 4, 1), "Solid");
      AssertLikeFull(plan);
      // Act: Empty it again.
      RealizeAfter(plan, () => plan.Editor.SetCell(1, new LilPoint(15, 4, 1), default));

      // Assert: The side shows again.
      AssertHidden(EnPieceSides.None, plan.Panel(EnDimension.X, 16, 4, 1), "Emptied");
      AssertLikeFull(plan);
    }

    [Fact]
    public void WideWindow_EditFarFromItsPosition_ReachesItsStrip()
    {
      // Arrange: A 40 m wide window on a floor that lies on one side only: a strip filler as long as the window runs along
      // its bottom on the other side, over a row of walls that hides its bottom. The strip's position lies in chunk 0.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 0, -1, 42, 4, plan.Wall).Fill(EnDimension.Z, 0, 0, 4, 42, 2, plan.Slab);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 1, 0, 40, 2), default);
      plan.Realize();
      LilPiece Strip() => Assert.Single(plan.Fillers, piece => piece.Scale.X > 39);
      Assert.True((Strip().HiddenSides & EnPieceSides.MinZ) != 0, $"Before: hidden {Strip().HiddenSides}.");
      var strip = Strip();

      // Act: Turn the wall under its far end, in chunk 2, into glass.
      RealizeAfter(plan, () => plan.Fill(EnDimension.Y, 4, 38, -1, 1, 1, plan.Glass));

      // Assert: The strip isn't redone, but shows its bottom.
      Assert.True(ReferenceEquals(strip, Strip()), "The strip should not be redone.");
      Assert.True((Strip().HiddenSides & EnPieceSides.MinZ) == 0, $"After: hidden {Strip().HiddenSides}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void HighWindow_EditFarFromItsPosition_ReachesItsStrip()
    {
      // Arrange: A 12 m high window beside a wall that stands on one side only: a strip filler as high as the window, with
      // a column of walls beside it, in the next chunks. The strip's position lies in the lowest layer of chunks.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 15, 0, 4, 14, plan.Wall).Fill(EnDimension.X, 16, 4, 0, 2, 14, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 16, 0, 1, 12), default);
      plan.Realize();
      LilPiece Strip() => Assert.Single(plan.Fillers, piece => piece.Scale.Z > 11);
      Assert.True((Strip().HiddenSides & EnPieceSides.MinX) != 0, $"Before: hidden {Strip().HiddenSides}.");
      var strip = Strip();

      // Act: Turn the wall beside its top, two layers of chunks higher, into glass.
      RealizeAfter(plan, () => plan.Fill(EnDimension.Y, 4, 15, 10, 1, 1, plan.Glass));

      // Assert: The strip isn't redone, but shows its side.
      Assert.True(ReferenceEquals(strip, Strip()), "The strip should not be redone.");
      Assert.True((Strip().HiddenSides & EnPieceSides.MinX) == 0, $"After: hidden {Strip().HiddenSides}.");
      AssertLikeFull(plan);
    }

    [Fact]
    public void WallRedoneBesideTheTopOfAHighWindow_StaysHiddenByItsJamb()
    {
      // Arrange: A 12 m high window with jambs, right behind the chunk border x = 16. Its position lies in the lowest layer.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 15, 0, 3, 14, plan.Wall);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 16, 0, 1, 12), new LilInset(0.15f, 0, 0.15f, 0));
      plan.Realize();
      const EnPieceSides hidden = EnPieceSides.MaxX | EnPieceSides.MinZ | EnPieceSides.MaxZ;
      var before = plan.Panel(EnDimension.Y, 4, 15, 10);
      AssertHidden(hidden, before, "Before");

      // Act: Paint the wall beside its top, before the border and two layers of chunks higher, so that only it is redone.
      var finish = plan.Editor.AddFinish("paint");
      RealizeAfter(plan, () => plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(15, 4, 10), EnDimension.Y), new LilFace(plan.Wall, finish, finish, 0)));

      // Assert: The window, which wasn't redone, still covers the wall's side.
      var after = plan.Panel(EnDimension.Y, 4, 15, 10);
      Assert.False(ReferenceEquals(before, after), "The wall should be redone.");
      AssertHidden(hidden, after, "After");
      AssertLikeFull(plan);
    }

    [Fact]
    public void SolidCellsBeforeAWallsEnd_InTheNextChunk_CoverIt()
    {
      // Arrange: A wall that starts at the chunk border x = 16, with solid cells before its end, in chunk 0.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 16, 1, 3, 1, plan.Wall).Solid(15, 3, 1).Solid(15, 4, 1).Realize();
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 4, 16, 1), "Before");

      // Act/Assert: Redone, it is still covered by them.
      var finish = plan.Editor.AddFinish("paint");
      RealizeAfter(plan, () => plan.Editor.SetFace(1, new LilFaceRef(new LilPoint(16, 4, 1), EnDimension.Y), new LilFace(plan.Wall, finish, finish, 0)));
      AssertHidden(EnPieceSides.MinX | EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 4, 16, 1), "Painted");
      AssertLikeFull(plan);

      // Act/Assert: With one of them emptied, it shows its end.
      RealizeAfter(plan, () => plan.Editor.SetCell(1, new LilPoint(15, 3, 1), default));
      AssertHidden(EnPieceSides.MaxX, plan.Panel(EnDimension.Y, 4, 16, 1), "Emptied");
      AssertLikeFull(plan);
    }

    [Fact]
    public void ThickerSlabUnderOneEndOfAWideWindow_MovesItsFrameEverywhere()
    {
      // Arrange: A 40 m wide window with a floor under it; its sill hides the tops of the walls below.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 4, 0, -1, 42, 4, plan.Wall).Fill(EnDimension.Z, 0, 0, 3, 42, 2, plan.Slab);
      plan.Cut(new LilFaceRect(EnDimension.Y, 4, 1, 0, 40, 2), new LilInset(0, 0.15f, 0, 0));
      plan.Realize();

      // Act: One thicker block of floor at its near end trims the whole window above the sill.
      RealizeAfter(plan, () => plan.Fill(EnDimension.Z, 0, 1, 3, 1, 1, plan.ThickSlab));

      // Assert: Like a full realization, also at the far end.
      AssertLikeFull(plan);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RandomEdits_AcrossChunkBorders_EqualFullRealizationAfterEach(int seed)
    {
      // Arrange: Random walls, slabs, glass and solid cells around the point where eight chunks meet.
      var random = new Random(seed);
      var plan = new Plan();
      var origin = new LilPoint(14, 14, 2);
      LilPoint Cell() => new(origin.X + random.Next(4), origin.Y + random.Next(4), origin.Z + random.Next(4));
      void Edit()
      {
        var cell = Cell();
        if (random.Next(5) == 0)
        {
          plan.Editor.SetCell(1, cell, random.Next(2) == 0 ? LilCell.Solid() : default);
          return;
        }
        var axis = (EnDimension)random.Next(3);
        ushort[] types = axis == EnDimension.Z ? [plan.Slab, plan.ThickSlab] : [plan.Wall, plan.ThickWall, plan.Glass];
        plan.Editor.SetFace(1, new LilFaceRef(cell, axis), random.Next(4) == 0 ? default : new LilFace(types[random.Next(types.Length)], 0, 0, 0));
      }
      for (var edit = 0; edit < 120; edit++) Edit();
      plan.Realize();

      for (var round = 0; round < 60; round++)
      {
        // Act: One to three edits, then realization.
        for (var edits = random.Next(1, 4); edits > 0; edits--) Edit();
        plan.Realize();

        // Assert: The same pieces, hidden sides included.
        AssertLikeFull(plan);
      }
    }

    [Fact]
    public void SecondSpace_IsLookedAtByItself()
    {
      // Arrange: Two spaces with a wall panel each at coordinates that lie beside each other.
      var plan = new Plan();
      plan.Fill(EnDimension.Y, 0, 0, 0, 1, 1, plan.Wall);
      plan.Editor.AddSpace();
      var area = plan.Editor.AddArea(new LilAreaSpec { SpaceId = 2, Tags = ["s.room"] });
      plan.Editor.FillOwners(2, new LilBox(new LilPoint(0, 0, 0), new LilPoint(4, 4, 4)), area);
      plan.Editor.SetFace(2, new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.Y), new LilFace(plan.Wall, 0, 0, 0));

      // Act: Realize.
      plan.Realize();

      // Assert: Neither hides anything of the other.
      Assert.True(plan.Map.Pieces.Count == 2, $"{plan.Map.Pieces.Count} pieces.");
      Assert.All(plan.Map.Pieces, piece => AssertHidden(EnPieceSides.None, piece, $"Space {piece.SpaceId}"));
    }
  }
}
