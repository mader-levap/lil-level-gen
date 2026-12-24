using System;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers.Graph;
using LostInLimbo.LevelGen.Internal.Prop.Resolvers.Map;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Prop;

/// <summary>
/// Main class handling config generation.
/// </summary>
internal sealed class ConfigGenerator
{
  /// <summary>Salt for the resolver sub-seed; keeps this pass off other passes' streams.</summary>
  private const long SaltResolver = 0x63666767656e6572; // "cfggener"

  /// <summary>
  /// Salt deriving the internal supporting seed from the world seed; keeps it distinct
  /// from <see cref="CnfGeneral.Seed"/>, so config draws and generation draws never share a stream.
  /// </summary>
  internal const long SaltPropSeed = 0x70726F7073656564; // "propseed"

  /// <summary>Smallest graph size config generation draws (inclusive).</summary>
  private const int MinGraphSize = 2;

  /// <summary>
  /// Number of difficulty steps per +1 of the lower size bound:
  /// <c>min = MinGraphSize + Difficulty / step</c> (integer division). Higher value = slower growth.
  /// </summary>
  private const int SizeMinDifficultyStep = 3;

  /// <summary>
  /// Scale of the upper size bound curve:
  /// <c>max = MinGraphSize + floor(factor * (sqrt(Difficulty + 1) - 1))</c>.
  /// The shifted square root starts almost linear (no jump from difficulty 0 to 1) and flattens
  /// at high difficulties. Higher value = faster growth.
  /// </summary>
  private const double SizeMaxSqrtFactor = 6.0;

  /// <summary>Property dataset.</summary>
  private readonly PropMain _propMain;
  /// <summary>Theme catalog the style is drawn from.</summary>
  private readonly ThmCatalog _catalog;
  /// <summary>Supporting data.</summary>
  private readonly PropData _propData;

  /// <summary>Random for sub-seed.</summary>
  private readonly SeededRandom _random;

  /// <summary>
  /// Creates a generator whose world seed comes from <see cref="PropMain.TextSeed"/>, or from
  /// the clock when no text seed is given. The internal supporting seed is always derived from
  /// that world seed.
  /// </summary>
  /// <remarks>
  /// With a text seed, the generated configuration is deterministic for the same property
  /// dataset and catalog. Without one, the clock is read exactly once, so the reported
  /// <see cref="CnfGeneral.Seed"/> still determines every config draw.
  /// </remarks>
  /// <param name="propMain">Property dataset. Validated on construction.</param>
  /// <param name="catalog">Theme catalog; checked for errors on construction.</param>
  /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">A property is invalid (see <see cref="PropMain.Validate"/>), or the catalog has errors.</exception>
  public ConfigGenerator(PropMain propMain, ThmCatalog catalog)
  {
    (_propMain, _catalog) = Checked(propMain, catalog);

    var worldSeed = ResolveWorldSeed();
    var seed = SeedDerivation.Derive(worldSeed, SaltPropSeed);
    _random = new(SeedDerivation.Derive(seed, SaltResolver));
    _propData = ResolvePropData(seed, worldSeed);
  }

  /// <summary>
  /// Creates a generator with an explicit internal seed (test seam).
  /// </summary>
  /// <remarks>
  /// The explicit seed replaces the internal seed derived from the world seed; the world seed
  /// (<see cref="CnfGeneral.Seed"/>) is still resolved from <see cref="PropMain.TextSeed"/> or
  /// the clock. Deterministic for the same inputs when a text seed is given.
  /// </remarks>
  /// <param name="propMain">Property dataset. Validated on construction.</param>
  /// <param name="catalog">Theme catalog; checked for errors on construction.</param>
  /// <param name="seed">Internal supporting seed.</param>
  /// <exception cref="ArgumentNullException"><paramref name="propMain"/> or <paramref name="catalog"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">A property is invalid (see <see cref="PropMain.Validate"/>), or the catalog has errors.</exception>
  public ConfigGenerator(PropMain propMain, ThmCatalog catalog, long seed)
  {
    (_propMain, _catalog) = Checked(propMain, catalog);

    _random = new(SeedDerivation.Derive(seed, SaltResolver));
    _propData = ResolvePropData(seed, ResolveWorldSeed());
  }

  /// <summary>Checks the inputs of both constructors and gives them back.</summary>
  private static (PropMain PropMain, ThmCatalog Catalog) Checked(PropMain propMain, ThmCatalog catalog)
  {
    if (propMain is null) throw new ArgumentNullException(nameof(propMain));
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));
    propMain.Validate();
    if (CatalogCheck.FindProblem(catalog) is { } problem) throw new ArgumentException(problem, nameof(catalog));
    return (propMain, catalog);
  }

  /// <summary>
  /// Resolve supporting data.
  /// </summary>
  /// <param name="seed">Internal supporting seed.</param>
  /// <param name="worldSeed">World seed reported as <see cref="CnfGeneral.Seed"/>.</param>
  /// <returns>Supporting data.</returns>
  private PropData ResolvePropData(long seed, long worldSeed)
  {
    return new PropData
    {
      Seed = seed,
      WorldSeed = worldSeed,
      Size = ResolveSize(),
    };
  }

  /// <summary>
  /// Resolve the world seed from the text seed, or from the current time if no text seed is given.
  /// </summary>
  /// <remarks>
  /// Null, empty and whitespace-only text seeds all count as "no text seed given". This is the
  /// only clock read of config generation; the clock fallback is intentional config-generation
  /// behavior (see <see cref="PropMain.TextSeed"/>), and generation itself stays deterministic
  /// for the resolved config.
  /// </remarks>
  /// <returns>World seed.</returns>
  private long ResolveWorldSeed()
  {
    var textSeed = _propMain.TextSeed;
    return string.IsNullOrWhiteSpace(textSeed)
      ? DateTime.UtcNow.Ticks
      : SeedDerivation.FromText(textSeed);
  }

  /// <summary>
  /// Resolve size of the graph: uniform draw from <see cref="ResolveSizeRange"/>.
  /// </summary>
  /// <returns>Size of the graph.</returns>
  private int ResolveSize()
  {
    var (min, max) = ResolveSizeRange(_propMain.Difficulty);
    return _random.NextIntInclusive(min, max);
  }

  /// <summary>
  /// Computes the graph size range for a difficulty. Pure and deterministic.
  /// </summary>
  /// <remarks>
  /// Lower bound steps up slowly (<see cref="SizeMinDifficultyStep"/>), upper bound follows a
  /// shifted square root (<see cref="SizeMaxSqrtFactor"/>). Both bounds are clamped to
  /// <c>[MinGraphSize, CnfGraph.MaxSize]</c> and the upper bound never drops below the lower one.
  /// </remarks>
  /// <param name="difficulty">Difficulty, expected in <c>[0, PropMain.MaxDifficulty]</c>.</param>
  /// <returns>Inclusive minimum and maximum graph size.</returns>
  internal static (int Min, int Max) ResolveSizeRange(int difficulty)
  {
    int clampedDifficulty = Math.Max(0, difficulty);
    int min = Math.Min(CnfGraph.MaxSize, MinGraphSize + clampedDifficulty / SizeMinDifficultyStep);
    double curve = SizeMaxSqrtFactor * (Math.Sqrt(clampedDifficulty + 1.0) - 1.0);
    int max = (int)Math.Min(CnfGraph.MaxSize, MinGraphSize + Math.Floor(curve));
    return (min, Math.Max(min, max));
  }

  // ///////////////////////////////////////////////////////////////////////////

  /// <summary>
  /// Create the generation configuration based on the given property dataset and catalog.
  /// </summary>
  /// <returns>Generated configuration.</returns>
  /// <exception cref="ArgumentException">The catalog has no theme with a weight above 0.</exception>
  public CnfLevelGeneration Execute()
  {
    // First, since the style depends on its group count. Every resolver has its own random stream, so the order changes nothing.
    var graph = ResolveGraph();
    return CnfLevelGeneration.Default with
    {
      General = ResolveGeneral(),
      Style = ResolveStyle(graph.ProcOpts.NodeStyle.GroupCount),
      Graph = graph,
      Map = ResolveMap(),
      // Debug is null
    };
  }

  /// <summary>
  /// Resolve general configuration.
  /// </summary>
  /// <returns>Generated general configuration.</returns>
  private CnfGeneral ResolveGeneral()
  {
    GeneralResolver generalResolver = new(_propMain, _propData);
    return generalResolver.Execute();
  }

  /// <summary>
  /// Resolve style configuration.
  /// </summary>
  /// <param name="groupCount">Number of style groups the graph asks for.</param>
  /// <returns>Generated style configuration.</returns>
  private CnfStyle ResolveStyle(int groupCount)
  {
    StyleResolver styleResolver = new(_propMain, _propData, _catalog, groupCount);
    return styleResolver.Execute();
  }

  /// <summary>
  /// Resolve graph configuration.
  /// </summary>
  /// <returns>Generated graph configuration.</returns>
  private CnfGraph ResolveGraph()
  {
    GraphResolver graphResolver = new(_propMain, _propData);
    return graphResolver.Execute();
  }

  /// <summary>
  /// Resolve map configuration.
  /// </summary>
  /// <returns>Generated map configuration.</returns>
  private CnfMap ResolveMap()
  {
    MapResolver mapResolver = new(_propMain, _propData);
    return mapResolver.Execute();
  }
}
