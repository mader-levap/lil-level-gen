using System;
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

  /// <summary>
  /// Square meters of floor for one spotlight in a room that is lit by several small ones instead; every started one counts. Above 0.
  /// </summary>
  public float SquareMetersPerSpot { get; init; } = 1.5f;

  /// <summary>Space kept free below a hanging lamp, meters above the floor's plane.</summary>
  public float LampClearHeight { get; init; } = 2.1f;

  /// <summary>Height of the middle of a wall lamp above the floor's plane, meters; less in a low room.</summary>
  public float WallLampHeight { get; init; } = 1.7f;

  #region Chances of a room's things

  /// <summary>
  /// How many times its usual floor a room needs to be as spacious as can be; above 1. Up to its usual floor it isn't spacious at all, and in
  /// between evenly more.
  /// </summary>
  public float SpaciousFloors { get; init; } = 2.5f;

  /// <summary>Chance of each piece a room can do without, such as a wall shelf.</summary>
  public ChanceRange ExtraChance { get; init; } = new(0.6f, 0.95f);

  /// <summary>Chance of a second such piece where the first one is.</summary>
  public ChanceRange SecondPieceChance { get; init; } = new(0f, 0.6f);

  /// <summary>Chance that a separate toilet has a cabinet or a shelf; the other of the two is its second piece.</summary>
  public ChanceRange ToiletExtraChance { get; init; } = new(0.3f, 0.95f);

  /// <summary>
  /// Chance of a large mirror on a free wall where the theme neither likes nor dislikes it. It is multiplied by how much the theme does,
  /// up to <see cref="MostLargeMirrorChance"/>.
  /// </summary>
  public ChanceRange LargeMirrorChance { get; init; } = new(0.25f, 0.6f);

  /// <summary>Highest chance, from 0 to 1, of a large mirror, however well it suits.</summary>
  public float MostLargeMirrorChance { get; init; } = 0.8f;

  /// <summary>
  /// Chance that a bathroom has a bidet beside its toilet, where the look has one and there is room. None in one of the usual size, where it would
  /// take the room of everything else.
  /// </summary>
  public ChanceRange BidetChance { get; init; } = new(0f, 0.6f);

  /// <summary>Chance that a bathroom has a radiator, where the look has one for bathrooms.</summary>
  public ChanceRange BathRadiatorChance { get; init; } = new(0.35f, 0.6f);

  /// <summary>Chance that a bathroom with a radiator has a towel rail too; one without a radiator always wants a rail.</summary>
  public ChanceRange TowelRailBesideRadiatorChance { get; init; } = new(0.25f, 0.4f);

  /// <summary>Chance of a mat around the toilet, of one at the bath or shower, and of one around the bidet, each drawn for itself.</summary>
  public ChanceRange MatChance { get; init; } = new(0.35f, 0.7f);

  /// <summary>Chance, from 0 to 1, that the holder for toilet paper at a toilet holds a roll with paper on it.</summary>
  public float PaperOnHolderChance { get; init; } = 0.83f;

  /// <summary>
  /// Chance, from 0 to 1, that the holder at a toilet holds the cardboard tube of a used up roll instead. Nothing hangs on the holders that neither
  /// chance covers, so both together should be at most 1.
  /// </summary>
  public float PaperTubeChance { get; init; } = 0.02f;

  /// <summary>
  /// Chance, from 0 to 1, that a roll of toilet paper stands on a toilet with room for it, such as the box of a hidden cistern. Under a cabinet or shelf
  /// there is none, so fewer toilets have one.
  /// </summary>
  public float PaperRollChance { get; init; } = 0.5f;

  /// <summary>Chance, from 0 to 1, that a sink has soap: a bar or a bottle, as the theme likes them.</summary>
  public float SoapChance { get; init; } = 0.85f;

  /// <summary>Chance, from 0 to 1, that a shower has shower gel, or soap in homes without gel: on the rim of a tray, if a wall leaves room for it, or on a shelf of a cabin.</summary>
  public float ShowerSoapChance { get; init; } = 0.6f;

  /// <summary>Chance, from 0 to 1, that a shower has shampoo in the same places, where the home has such a thing.</summary>
  public float ShampooChance { get; init; } = 0.6f;

  /// <summary>Chance, from 0 to 1, that the sink of a bathroom has a cup.</summary>
  public float CupChance { get; init; } = 0.6f;

  /// <summary>Chance, from 0 to 1, that the sink of a bathroom has a can of shaving foam, where the home has such a thing.</summary>
  public float ShavingFoamChance { get; init; } = 0.35f;

  /// <summary>Chance, from 0 to 1, that a cabinet below a sink has detergent in it.</summary>
  public float DetergentChance { get; init; } = 0.5f;

  /// <summary>Chance, from 0 to 1, that a bathroom that could have a window has one.</summary>
  public float BathroomWindowChance { get; init; } = 0.15f;

  /// <summary>Chance, from 0 to 1, that a room generated alone is the one of its home with the washing machine, if it can be.</summary>
  public float WashingChance { get; init; } = 0.3f;

  #endregion

  /// <summary>Free height from which ceiling lamps are too far up to light the floor, so lamps hang on the walls too, meters.</summary>
  public float TallHeight { get; init; } = 4f;

  /// <summary>Distance between two of the lamps on the walls of a tall room, meters; closer ones are left out.</summary>
  public float WallLampDistance { get; init; } = 3f;

  /// <summary>Settings of unnaturally large rooms.</summary>
  public LargeRoomTuning Large { get; init; } = new();

  /// <summary>Largest box, in cells along X and Y, tried when the smallest size of a normal room is worked out.</summary>
  public LilPoint LargestSmallest { get; init; } = new(4, 4, 3);

  /// <summary>How spacious a room is for its kind; the larger it is, the more things it gets.</summary>
  /// <param name="floorCells">Cells of its floor.</param>
  /// <param name="usual">Usual size of such a room in cells; null for one without a usual size, which is never spacious.</param>
  /// <returns>From 0, up to its usual floor, to 1, from <see cref="SpaciousFloors"/> times that on.</returns>
  public float SpaciousnessOf(int floorCells, LilPoint? usual)
  {
    if (usual is not { } size) return 0f;
    var floors = floorCells / (float)(size.X * size.Y);
    return Math.Clamp((floors - 1) / (SpaciousFloors - 1), 0f, 1f);
  }
}
