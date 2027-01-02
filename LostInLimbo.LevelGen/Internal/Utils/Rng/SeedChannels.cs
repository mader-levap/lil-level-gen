namespace LostInLimbo.LevelGen.Internal.Utils.Rng;

/// <summary>
/// Well-known salt constants that identify independent sub-seed streams derived from
/// a single world seed via <see cref="SeedDerivation"/>.
/// </summary>
/// <remarks>
/// Salts are the ASCII bytes of the channel name encoded as a big-endian hex literal
/// (for example, <c>Graph</c> is <c>"graph"</c>), so each constant is self-documenting
/// and collision-free. New channels must use new names - never reuse or renumber salts,
/// because that would change every previously generated level.
/// </remarks>
internal static class SeedChannels
{
  /// <summary>Salt for the graph generation sub-seed.</summary>
  public const long Graph = 0x6772617068L; // "graph"

  /// <summary>Salt for the map generation sub-seed.</summary>
  public const long Map = 0x6D6170L; // "map"

  /// <summary>Salt for the seed of a later stage of a multi-step area (derived from the area's seed).</summary>
  public const long AreaStage = 0x7374616765L; // "stage"

  /// <summary>Salt for what an unnaturally large room becomes (derived from its area's seed).</summary>
  public const long LargeRoom = 0x6C61726765L; // "large"

  /// <summary>Salt for the look drawn for an asset (derived from an area's seed).</summary>
  public const long Variant = 0x76617269616E74L; // "variant"

  /// <summary>Salt for the number by which things in an area draw from color and texture sets (derived from the area's seed).</summary>
  public const long Color = 0x636F6C6F72L; // "color"

  /// <summary>Salt for the pictures that things draw from texture sets (derived from the number above); colors are drawn without a salt.</summary>
  public const long Texture = 0x74657874757265L; // "texture"

  /// <summary>Salt for whether a component of an opening has a look of its own (derived from an area's seed).</summary>
  public const long Mismatch = 0x6D69736D61746368L; // "mismatch"

  /// <summary>Salt for which of its alternatives a component of an opening is (derived from the seed of an area or its unit).</summary>
  public const long Alternative = 0x616C7465726EL; // "altern"
}
