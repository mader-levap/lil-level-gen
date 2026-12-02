using System;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers;

/// <summary>
/// Base of the prop resolvers: each turns the property dataset and supporting data into one
/// configuration section, drawing from its own random stream.
/// </summary>
/// <remarks>
/// The stream is derived from <see cref="Data.PropData.Seed"/> and a salt unique to the resolver,
/// so resolvers never share draws and adding draws to one never shifts another. Deterministic
/// for the same inputs.
/// </remarks>
/// <typeparam name="TConfig">Configuration section the resolver produces.</typeparam>
internal abstract class AResolver<TConfig>
{
  /// <summary>Property dataset.</summary>
  protected PropMain PropMain { get; }

  /// <summary>Supporting data.</summary>
  protected PropData PropData { get; }

  /// <summary>Random for the resolver's sub-seed.</summary>
  protected SeededRandom Random { get; }

  /// <summary>
  /// Stores the inputs and derives the resolver's random stream.
  /// </summary>
  /// <param name="propMain">Property dataset.</param>
  /// <param name="propData">Internal data supporting config generation.</param>
  /// <param name="salt">Salt unique to the resolver; keeps it off other resolvers' streams.</param>
  /// <exception cref="ArgumentNullException"><paramref name="propMain"/> or <paramref name="propData"/> is null.</exception>
  protected AResolver(PropMain propMain, PropData propData, long salt)
  {
    PropMain = propMain ?? throw new ArgumentNullException(nameof(propMain));
    PropData = propData ?? throw new ArgumentNullException(nameof(propData));
    Random = new SeededRandom(SeedDerivation.Derive(propData.Seed, salt));
  }

  /// <summary>Resolves the configuration section.</summary>
  /// <returns>The resolved section.</returns>
  public abstract TConfig Execute();
}
