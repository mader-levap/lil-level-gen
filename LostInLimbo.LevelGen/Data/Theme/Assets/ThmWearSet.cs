namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// A way in which surfaces wear out (<see cref="ThmAssets.WearSets"/>), for consumers that draw how old a place is. Three changes come one after
/// another the more a surface is worn: it ages as a whole, something settles on it, and parts of it are lost. Where that happens first, and what it
/// looks like, is in images that belong to the consumer; they have the name of the set. Generation never reads any of it.
/// </summary>
/// <remarks>
/// A share is how much of the surface is affected when it is completely worn. A start is how worn, from 0 for new to 1, a surface has to be before
/// anything of that kind shows.
/// </remarks>
public sealed record ThmWearSet
{
  /// <summary>What the images show, for whoever makes them. Null or empty when nobody wrote it.</summary>
  public string? Description { get; init; }

  /// <summary>Pixels along each side of the images, which are square; greater than 0.</summary>
  public int TextureSize { get; init; }

  /// <summary>Length along each side of a surface that the images cover before they repeat, meters; greater than 0.</summary>
  public float Repeat { get; init; }

  /// <summary>What is lost; required.</summary>
  public ThmWearLoss? Loss { get; init; }

  /// <summary>What settles on the surface; null for nothing.</summary>
  public ThmWearDeposit? Deposit { get; init; }

  /// <summary>How the surface itself ages; null when it doesn't.</summary>
  public ThmWearAge? Age { get; init; }

  /// <summary>
  /// Whether corruption follows the texture coordinates of models, as the wear itself does: for what is cast, turned, bent or sewn, and so often round.
  /// Otherwise it is laid on from outside, across parts whose texture coordinates have different directions, such as boards. A consumer may let single
  /// materials have it otherwise.
  /// </summary>
  public bool CorruptionFollowsImage { get; init; }
}
