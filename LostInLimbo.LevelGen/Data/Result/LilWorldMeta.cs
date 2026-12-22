using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelGen.Data.Result;

/// <summary>
/// What a world was generated from, as opposed to what was generated (<see cref="LilWorld.Graph"/>,
/// <see cref="LilWorld.Map"/>).
/// </summary>
/// <remarks>
/// Mutable, like <see cref="LilWorld"/>; the properties and the configuration themselves are immutable. Everything is
/// <see langword="null"/> for a world built by hand.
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
}
