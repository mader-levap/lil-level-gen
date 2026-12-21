using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// Registered map builders by name, and the choice of the root builder.
/// </summary>
internal static class MapBuilderRegistry
{
  /// <summary>Builder used for the root when none is forced: the placeholder.</summary>
  public static AMapBuilder DefaultRoot { get; } = new MapBuilderPlaceholder();

  /// <summary>All registered builders, in registration order (the debug builder <c>test</c> is only used when forced).</summary>
  public static IReadOnlyList<AMapBuilder> All { get; } = [DefaultRoot, new MapBuilderTest()];

  /// <summary>Names of all registered builders, in registration order.</summary>
  public static IReadOnlyList<string> Names { get; } = All.Select(builder => builder.Name).ToArray();

  /// <summary>
  /// Find a builder by name (ordinal comparison).
  /// </summary>
  /// <param name="name">Builder name; null or empty finds nothing.</param>
  /// <param name="builder">The builder, or null when not found.</param>
  /// <returns>True if found.</returns>
  public static bool TryGet(string? name, out AMapBuilder? builder)
  {
    builder = string.IsNullOrEmpty(name) ? null : All.FirstOrDefault(candidate => candidate.Name == name);
    return builder is not null;
  }

  /// <summary>Whether a builder of this name is registered.</summary>
  /// <param name="name">Builder name.</param>
  /// <returns>True if registered.</returns>
  public static bool IsRegistered(string? name) => TryGet(name, out _);

  /// <summary>
  /// The root builder for these debug options: the forced builder, otherwise <see cref="DefaultRoot"/>.
  /// </summary>
  /// <param name="debug">Valid map debug options.</param>
  /// <returns>The root builder.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="debug"/> is null.</exception>
  /// <exception cref="ArgumentException">The forced builder is not registered.</exception>
  public static AMapBuilder RootBuilder(CnfMapDebug debug)
  {
    if (debug is null) throw new ArgumentNullException(nameof(debug));
    if (debug.ForcedBuilder is null) return DefaultRoot;
    return TryGet(debug.ForcedBuilder, out var builder) && builder is not null
      ? builder
      : throw new ArgumentException($"Forced builder '{debug.ForcedBuilder}' is not registered.", nameof(debug));
  }
}
