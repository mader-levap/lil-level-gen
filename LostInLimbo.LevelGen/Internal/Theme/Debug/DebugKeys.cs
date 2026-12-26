using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Internal.Theme.Debug;

/// <summary>
/// Keys of the entries that the placeholder builder and the realizer ask a catalog for by name, and other keys of the debug catalog
/// that tests and tools use. The debug catalog itself is in the project <c>LostInLimbo.LevelGen.Support</c>.
/// </summary>
internal static class DebugKeys
{
  /// <summary>The theme.</summary>
  public const string Theme = "debug";

  /// <summary>The zone around the placeholder room: the outdoors.</summary>
  public const string OutdoorsZone = "outdoors";

  /// <summary>Tag of every asset and material of the catalog.</summary>
  public const string OriginTag = "o.debug";

  /// <summary>Key a realizer emits where nothing fits; no catalog has an asset for it.</summary>
  public const string Missing = "debug.missing";

  #region Structure

  /// <summary>The wall: boundary type and two-sided panel.</summary>
  public const string Wall = "debug.geo.wall";

  /// <summary>The thick wall: boundary type and two-sided panel.</summary>
  public const string ThickWall = "debug.geo.wall.thick";

  /// <summary>The slab: boundary type and two-sided panel.</summary>
  public const string Slab = "debug.geo.slab";

  /// <summary>The railing: boundary type and two-sided panel.</summary>
  public const string Railing = "debug.geo.railing";

  /// <summary>Half panel.</summary>
  public const string HalfPanel = "debug.geo.half";

  /// <summary>Flat half panel around openings and on the edges of walls.</summary>
  public const string FillPanel = "debug.geo.fill";

  /// <summary>Panel on solid cells.</summary>
  public const string MassPanel = "debug.geo.mass";

  /// <summary>Filler of the notches where walls and slabs meet.</summary>
  public const string Filler = "debug.geo.filler";

  /// <summary>Seam between two floors.</summary>
  public const string FloorSeam = "debug.geo.seam.floor";

  /// <summary>Seam between two stretches of wall.</summary>
  public const string WallSeam = "debug.geo.seam.wall";

  /// <summary>Seam between two ceilings.</summary>
  public const string CeilingSeam = "debug.geo.seam.ceiling";

  /// <summary>Threshold under a doorway.</summary>
  public const string ThresholdSeam = "debug.geo.seam.threshold";

  #endregion

  #region Finishes

  /// <summary>Room side of walls.</summary>
  public const string Wallpaper = "debug.fin.wallpaper";

  /// <summary>Underside of a slab above a room.</summary>
  public const string Ceiling = "debug.fin.ceiling";

  /// <summary>Upper side of a floor.</summary>
  public const string WoodFloor = "debug.fin.floor.wood";

  /// <summary>Upper side of the top slab.</summary>
  public const string Roof = "debug.fin.roof";

  /// <summary>Outer side of walls.</summary>
  public const string Facade = "debug.fin.facade";

  /// <summary>Underside of the lowest slab: the foundation.</summary>
  public const string Fundament = "debug.fin.fundament";

  /// <summary>Railings.</summary>
  public const string RailingFinish = "debug.fin.railing";

  /// <summary>Solid cells.</summary>
  public const string MassFinish = "debug.fin.mass";

  #endregion

  #region Openings and dressings

  /// <summary>The door, its own model being its front face.</summary>
  public const string Door = "debug.geo.door";

  /// <summary>Back face of the door.</summary>
  public const string DoorBack = "debug.geo.door.back";

  /// <summary>Lining of the door, through the wall.</summary>
  public const string DoorLining = "debug.geo.door.lining";

  /// <summary>Leaf of the door.</summary>
  public const string DoorLeaf = "debug.geo.door.leaf";

  /// <summary>The window.</summary>
  public const string Window = "debug.geo.window";

  /// <summary>Minimum-U end of a row of joined windows.</summary>
  public const string WindowLeft = "debug.geo.window.left";

  /// <summary>Inner part of a row of joined windows.</summary>
  public const string WindowMiddle = "debug.geo.window.middle";

  /// <summary>Maximum-U end of a row of joined windows.</summary>
  public const string WindowRight = "debug.geo.window.right";

  /// <summary>The narrower window for a column beside a corner; never joined.</summary>
  public const string NarrowWindow = "debug.geo.window.narrow";

  /// <summary>Curtain: a dressing that stretches to the window.</summary>
  public const string Curtain = "debug.dress.curtain";

  /// <summary>Padlock: a dressing of a fixed size, in the middle of a doorway or hatch.</summary>
  public const string Lock = "debug.dress.lock";

  #endregion

  #region Features

  /// <summary>Start of the key of stairs, followed by their shape in lower case.</summary>
  public const string StairsPrefix = "debug.feat.stairs.";

  /// <summary>The ladder.</summary>
  public const string Ladder = "debug.feat.ladder";

  /// <summary>Key of stairs of a shape.</summary>
  /// <param name="shape">The shape.</param>
  /// <returns>The key.</returns>
  public static string Stairs(EnFeatureShape shape) => StairsPrefix + shape.ToString().ToLowerInvariant();

  #endregion

  #region Entities

  /// <summary>Start of the key of every entity.</summary>
  public const string EntityPrefix = "debug.ent.";

  /// <summary>Player spawn.</summary>
  public const string Spawn = EntityPrefix + "spawn.start";

  /// <summary>Standing lamp.</summary>
  public const string LampStanding = EntityPrefix + "lamp.standing";

  /// <summary>Ceiling lamp.</summary>
  public const string LampCeiling = EntityPrefix + "lamp.ceiling";

  /// <summary>Wall lamp.</summary>
  public const string LampWall = EntityPrefix + "lamp.wall";

  /// <summary>Chair.</summary>
  public const string Chair = EntityPrefix + "chair";

  /// <summary>Table.</summary>
  public const string Table = EntityPrefix + "table";

  /// <summary>Wardrobe.</summary>
  public const string Wardrobe = EntityPrefix + "wardrobe";

  /// <summary>Bookcase.</summary>
  public const string Bookcase = EntityPrefix + "bookcase";

  /// <summary>Book.</summary>
  public const string Book = EntityPrefix + "book";

  /// <summary>Vase.</summary>
  public const string Vase = EntityPrefix + "vase";

  /// <summary>Carpet.</summary>
  public const string Carpet = EntityPrefix + "carpet";

  /// <summary>Wall clock.</summary>
  public const string WallClock = EntityPrefix + "wallclock";

  /// <summary>Painting.</summary>
  public const string Painting = EntityPrefix + "painting";

  /// <summary>Small picture.</summary>
  public const string Picture = EntityPrefix + "picture";

  #endregion
}
