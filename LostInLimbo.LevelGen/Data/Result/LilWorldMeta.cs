using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Data.Result;

/// <summary>
/// What a world was generated from, as opposed to what was generated (<see cref="LilWorld.Graph"/>,
/// <see cref="LilWorld.Map"/>).
/// </summary>
/// <remarks>
/// Mutable, like <see cref="LilWorld"/>; the properties, the configuration and the catalog themselves are immutable.
/// Everything is <see langword="null"/> for a world built by hand.
/// </remarks>
public sealed record LilWorldMeta
{
  /// <summary>
  /// Properties the configuration was generated from; <see langword="null"/> when unknown (built by hand, or a run
  /// started without them). Information for consumers only: generation never reads them.
  /// </summary>
  public PropMain? Props { get; set; }

  /// <summary>
  /// Configuration the world is generated with; <see langword="null"/> for a world built by hand. A partial world
  /// needs it to be continued (see <see cref="Api.LevelGenSession.Restore"/>).
  /// </summary>
  public CnfLevelGeneration? Config { get; set; }

  /// <summary>
  /// The whole theme catalog the world is generated with, themes it doesn't use included; <see langword="null"/> only for a
  /// world built by hand. The world keeps its own, so it can be continued and drawn after the catalog's files have changed.
  /// A partial world needs it to be continued. One loaded from a file may have errors
  /// (<see cref="Api.Theme.ThemeCatalogValidation"/>).
  /// </summary>
  public ThmCatalog? Catalog { get; set; }
}
