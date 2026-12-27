using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Test;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// Registered map builders by name, and the choice of the root builder.
/// </summary>
/// <remarks>
/// A builder with settings gets them here, through its constructor, as an immutable tuning record; real levels use the record's
/// <c>Default</c>. Tests make builders with records of their own.
/// </remarks>
internal static class MapBuilderRegistry
{
  /// <summary>Builder used for the root when the configuration names none: the placeholder.</summary>
  public static AMapBuilder DefaultRoot { get; } = new MapBuilderPlaceholder();

  /// <summary>All registered builders, in registration order (the debug builder <c>test</c> is only used when named).</summary>
  public static IReadOnlyList<AMapBuilder> All { get; } =
  [
    DefaultRoot, new MapBuilderTest(), new BathroomBuilder(RoomTuning.Default), new ToiletBuilder(RoomTuning.Default),
  ];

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

  /// <summary>Find a builder by name (ordinal comparison).</summary>
  /// <param name="name">Builder name.</param>
  /// <returns>The builder, or null when not registered.</returns>
  public static AMapBuilder? Find(string name) => TryGet(name, out var builder) ? builder : null;

  /// <summary>Whether a builder of this name is registered.</summary>
  /// <param name="name">Builder name.</param>
  /// <returns>True if registered.</returns>
  public static bool IsRegistered(string? name) => TryGet(name, out _);

  /// <summary>
  /// The root builder of a map: the one its start names, otherwise <see cref="DefaultRoot"/>.
  /// </summary>
  /// <param name="start">Valid start settings.</param>
  /// <returns>The root builder.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="start"/> is null.</exception>
  /// <exception cref="ArgumentException">The named builder is not registered.</exception>
  public static AMapBuilder RootBuilder(CnfMapStart start)
  {
    if (start is null) throw new ArgumentNullException(nameof(start));
    if (start.Builder is null) return DefaultRoot;
    return TryGet(start.Builder, out var builder) && builder is not null
      ? builder
      : throw new ArgumentException($"Start builder '{start.Builder}' is not registered.", nameof(start));
  }
}
