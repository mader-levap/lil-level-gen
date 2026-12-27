using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// Settings that the builders of all rooms share. Immutable. A builder gets its tuning through its constructor when it is
/// registered, so tests can build with other values.
/// </summary>
internal sealed record RoomTuning
{
  /// <summary>The values used for real levels.</summary>
  public static RoomTuning Default { get; } = new();

  /// <summary>Settings of the room's start without a parent.</summary>
  public MapBuilderTuning Shared { get; init; } = MapBuilderTuning.Default;

  /// <summary>
  /// Most places tried for one combination of fixtures before the next, smaller one gets its turn; at least 1. It only ends the
  /// search in odd rooms: an ordinary one is finished after a few.
  /// </summary>
  public int LayoutTries { get; init; } = 3000;

  /// <summary>Most cells of floor of a room in which POIs stand close to the entrance, so they leave room for the fixtures.</summary>
  public int SmallRoomCells { get; init; } = 9;

  /// <summary>How high above the floor a surface may be for the player to reach what stands on it, meters.</summary>
  public float ReachHeight { get; init; } = 1.5f;

  /// <summary>Square meters of floor for one ceiling lamp; every started one counts. Above 0.</summary>
  public float SquareMetersPerLamp { get; init; } = 16f;

  /// <summary>Space kept free below a hanging lamp, meters above the floor's plane.</summary>
  public float LampClearHeight { get; init; } = 2.1f;

  /// <summary>Height of the middle of a wall lamp above the floor's plane, meters; less in a low room.</summary>
  public float WallLampHeight { get; init; } = 1.7f;

  /// <summary>Chance, from 0 to 1, of each piece a room can do without, such as a wall shelf.</summary>
  public float ExtraChance { get; init; } = 0.6f;

  /// <summary>Chance, from 0 to 1, that a separate toilet of its usual size has a cabinet or a shelf, and a larger one both.</summary>
  public float SmallToiletExtraChance { get; init; } = 0.3f;

  /// <summary>
  /// Chance of a large mirror on a free wall where the theme neither likes nor dislikes it. It is multiplied by how much the theme does,
  /// up to <see cref="MostLargeMirrorChance"/>.
  /// </summary>
  public float LargeMirrorChance { get; init; } = 0.25f;

  /// <summary>Highest chance, from 0 to 1, of a large mirror, however well it suits.</summary>
  public float MostLargeMirrorChance { get; init; } = 0.8f;

  /// <summary>Chance, from 0 to 1, that a bathroom has a radiator, where the look has one for bathrooms.</summary>
  public float BathRadiatorChance { get; init; } = 0.35f;

  /// <summary>Chance, from 0 to 1, that a bathroom with a radiator has a towel rail too; one without a radiator always wants a rail.</summary>
  public float TowelRailBesideRadiatorChance { get; init; } = 0.25f;

  /// <summary>Chance, from 0 to 1, of a mat around the toilet, and of one at the bath or shower, each drawn for itself.</summary>
  public float MatChance { get; init; } = 0.35f;

  /// <summary>Chance, from 0 to 1, that a bathroom that could have a window has one.</summary>
  public float BathroomWindowChance { get; init; } = 0.15f;

  /// <summary>Chance, from 0 to 1, that a room generated alone is the one of its home with the washing machine, if it can be.</summary>
  public float WashingChance { get; init; } = 0.3f;

  /// <summary>Free height from which ceiling lamps are too far up to light the floor, so lamps hang on the walls too, meters.</summary>
  public float TallHeight { get; init; } = 4f;

  /// <summary>Distance between two of the lamps on the walls of a tall room, meters; closer ones are left out.</summary>
  public float WallLampDistance { get; init; } = 3f;

  /// <summary>Settings of unnaturally large rooms.</summary>
  public LargeRoomTuning Large { get; init; } = new();

  /// <summary>Largest box, in cells along X and Y, tried when the smallest size of a normal room is worked out.</summary>
  public LilPoint LargestSmallest { get; init; } = new(4, 4, 3);
}
