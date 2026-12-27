using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Pins the numeric values of the map record enums. They are stored in map data (one byte each), so a
/// changed value would silently corrupt saved worlds. Enums without a "nothing" member start at 0 with
/// their first listed member.
/// </summary>
public sealed class MapEnumValuesTests
{
  [Fact]
  public void SequentialEnums_HavePinnedValues()
  {
    // Act/Assert: Each enum lists exactly these members at values 0, 1, 2...
    AssertSequential<EnBoundaryKind>("None", "Wall", "Slab", "Railing");
    AssertSequential<EnOpeningKind>("Doorway", "Window", "Arch", "Hole", "Vent", "Hatch");
    AssertSequential<EnOpeningPass>("Both", "FromSideA", "FromSideB", "None");
    AssertSequential<EnFeatureKind>("Stairs", "Ramp", "Ladder", "Rope");
    AssertSequential<EnAreaRole>("Normal", "Reserved");
    AssertSequential<EnAreaState>("Planned", "Expanded", "Finalized", "Building");
    AssertSequential<EnPassageKind>("Door", "Open", "Stairs", "Vent", "Climb", "Drop", "Portal");
    AssertSequential<EnPassageState>("Planned", "Realized");
    AssertSequential<EnEntityKind>("Marker", "Prop", "Spawn", "Poi", "Reserve");
    AssertSequential<EnObjectLinkKind>("None", "Bound", "Joined");
    AssertSequential<EnPieceSource>("None", "Cells", "Faces", "Opening", "Feature", "Entity");
    AssertSequential<EnPortalEnd>("From", "To");
  }

  [Fact]
  public void EnBoundaryFlags_HasPinnedBitValues()
  {
    // Act/Assert: One bit per behavior, None at 0.
    Assert.Equal(0, (int)EnBoundaryFlags.None);
    Assert.Equal(1, (int)EnBoundaryFlags.BlocksMovement);
    Assert.Equal(2, (int)EnBoundaryFlags.BlocksSight);
    Assert.Equal(4, (int)EnBoundaryFlags.Mountable);
    Assert.Equal(4, Enum.GetValues<EnBoundaryFlags>().Length);
  }

  [Fact]
  public void EnOccupancy_HasPinnedBitValues()
  {
    // Act/Assert: One bit per slot kind; None at 0.
    Assert.Equal(0, (int)EnOccupancy.None);
    Assert.Equal(1, (int)EnOccupancy.Surface);
    Assert.Equal(2, (int)EnOccupancy.Body);
    Assert.Equal(4, (int)EnOccupancy.Exact);
    Assert.Equal(4, Enum.GetValues<EnOccupancy>().Length);
  }

  [Fact]
  public void EnRestFaces_HasPinnedBitValues()
  {
    // Act/Assert: One bit per face of the box, None at 0.
    Assert.True((int)EnRestFaces.None == 0, "None is 0.");
    Assert.True((int)EnRestFaces.Bottom == 1 && (int)EnRestFaces.Top == 2, "Bottom 1, Top 2.");
    Assert.True((int)EnRestFaces.XMinus == 4 && (int)EnRestFaces.XPlus == 8, "XMinus 4, XPlus 8.");
    Assert.True((int)EnRestFaces.YMinus == 16 && (int)EnRestFaces.YPlus == 32, "YMinus 16, YPlus 32.");
    Assert.True(Enum.GetValues<EnRestFaces>().Length == 7, "Seven members.");
  }

  [Fact]
  public void EnPieceSides_HasPinnedBitValues()
  {
    // Act/Assert: One bit per side of the box, None at 0, All their union.
    Assert.True((int)EnPieceSides.None == 0, "None is 0.");
    Assert.True((int)EnPieceSides.MinX == 1 && (int)EnPieceSides.MaxX == 2, "MinX 1, MaxX 2.");
    Assert.True((int)EnPieceSides.MinY == 4 && (int)EnPieceSides.MaxY == 8, "MinY 4, MaxY 8.");
    Assert.True((int)EnPieceSides.MinZ == 16 && (int)EnPieceSides.MaxZ == 32, "MinZ 16, MaxZ 32.");
    Assert.True((int)EnPieceSides.All == 63, "All is every bit.");
    Assert.True(Enum.GetValues<EnPieceSides>().Length == 8, "Eight members.");
  }

  /// <summary>Asserts the enum's members, in value order, are exactly <paramref name="names"/> at 0, 1, 2...</summary>
  private static void AssertSequential<T>(params string[] names) where T : struct, Enum
  {
    var values = Enum.GetValues<T>().OrderBy(value => Convert.ToInt32(value)).ToArray();
    Assert.Equal(names, values.Select(value => value.ToString()));
    Assert.Equal(Enumerable.Range(0, names.Length), values.Select(value => Convert.ToInt32(value)));
  }
}
