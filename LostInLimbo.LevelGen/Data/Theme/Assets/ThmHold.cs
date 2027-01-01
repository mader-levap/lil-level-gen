using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A place at which an entity asset holds one other entity (<see cref="LilEntity.Hold"/>): the bar of a paper holder, a hook, a towel rail. Unlike on a
/// <see cref="ThmSurface"/>, the held one is exactly there, turned like its holder.
/// </summary>
public sealed record ThmHold
{
  /// <summary>Where the pivot of the held entity is, meters, in the frame of the asset; within its box.</summary>
  public Vector3 Position { get; init; }

  /// <summary>Tag of the entity assets that may be held here, e.g. <c>t.paperroll.hung</c>.</summary>
  public string Takes { get; init; } = "";
}
