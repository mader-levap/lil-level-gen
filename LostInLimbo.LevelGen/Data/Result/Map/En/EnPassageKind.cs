namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>How a passage between two areas is realized. Stored in map data as one byte.</summary>
public enum EnPassageKind : byte
{
  /// <summary>One or more doorway, arch or hole openings in vertical faces.</summary>
  Door = 0,
  /// <summary>No openings: faces without an opening between non-solid cells of the areas, whose boundary doesn't block movement.</summary>
  Open = 1,
  /// <summary>One or more stairs or ramp features.</summary>
  Stairs = 2,
  /// <summary>One or more vent openings.</summary>
  Vent = 3,
  /// <summary>One or more ladder or rope features, optionally with hatch or hole openings.</summary>
  Climb = 4,
  /// <summary>One-way drop through a hole or hatch in a horizontal face, without a climbing feature.</summary>
  Drop = 5,
  /// <summary>One or more portals.</summary>
  Portal = 6,
}
