namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Kind of an opening; fixes what passes through and on which faces it may lie (see
/// <see cref="OpeningKinds.GetPasses"/>). Stored in map data as one byte.
/// </summary>
public enum EnOpeningKind : byte
{
  /// <summary>Door hole in a vertical face; passes movement and sight.</summary>
  Doorway = 0,
  /// <summary>Window in any face (on a slab: a skylight); passes sight only.</summary>
  Window = 1,
  /// <summary>Open archway in a vertical face; passes movement and sight.</summary>
  Arch = 2,
  /// <summary>Broken wall or hole in a floor, any face; passes movement and sight.</summary>
  Hole = 3,
  /// <summary>Vent in any face; passes movement (crawling) and sight (grate).</summary>
  Vent = 4,
  /// <summary>Trapdoor or attic hatch in a horizontal face; passes movement and sight.</summary>
  Hatch = 5,
}
