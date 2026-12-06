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
    // Assert: Each enum lists exactly these members at values 0, 1, 2...
    AssertSequential<EnBoundaryKind>("None", "Wall", "Slab", "Railing");
    AssertSequential<EnOpeningKind>("Doorway", "Window", "Arch", "Hole", "Vent", "Hatch");
    AssertSequential<EnOpeningPass>("Both", "FromSideA", "FromSideB");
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
    // Assert: One bit per behaviour, None at 0.
    Assert.Equal(0, (int)EnBoundaryFlags.None);
    Assert.Equal(1, (int)EnBoundaryFlags.BlocksMovement);
    Assert.Equal(2, (int)EnBoundaryFlags.BlocksSight);
    Assert.Equal(4, (int)EnBoundaryFlags.Mountable);
    Assert.Equal(4, Enum.GetValues<EnBoundaryFlags>().Length);
  }

  [Fact]
  public void EnOccupancy_HasPinnedBitValues()
  {
    // Assert: One bit per slot kind, None at 0.
    Assert.Equal(0, (int)EnOccupancy.None);
    Assert.Equal(1, (int)EnOccupancy.Surface);
    Assert.Equal(2, (int)EnOccupancy.Body);
    Assert.Equal(3, Enum.GetValues<EnOccupancy>().Length);
  }

  /// <summary>Asserts the enum's members, in value order, are exactly <paramref name="names"/> at 0, 1, 2...</summary>
  private static void AssertSequential<T>(params string[] names) where T : struct, Enum
  {
    var values = Enum.GetValues<T>().OrderBy(value => Convert.ToInt32(value)).ToArray();
    Assert.Equal(names, values.Select(value => value.ToString()));
    Assert.Equal(Enumerable.Range(0, names.Length), values.Select(value => Convert.ToInt32(value)));
  }
}
