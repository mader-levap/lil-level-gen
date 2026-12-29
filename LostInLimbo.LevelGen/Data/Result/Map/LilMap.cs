using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Concrete representation of the level: spaces with their grids, the area tree, boundary, finish and entity type
/// tables, openings, features, passages, portals, entities, object links and realization pieces. Plain mutable data; all
/// writes should go through the map editor, which keeps bounds and links consistent.
/// </summary>
/// <remarks>
/// <para>
/// Zero means "none". Lookup tables (<see cref="Strings"/>, <see cref="BoundaryTypes"/>, <see cref="Finishes"/>,
/// <see cref="EntityTypes"/>) are indexed by position, an entry's id equals its index, and entry 0 is the fixed "none"
/// entry (a new map already holds it). Object lists (<see cref="Spaces"/>, <see cref="Areas"/>,
/// <see cref="Openings"/>, <see cref="Features"/>, <see cref="Passages"/>, <see cref="Portals"/>,
/// <see cref="Entities"/>, <see cref="ObjectLinks"/>) are referenced by id = index + 1; nothing is ever deleted from
/// them (removed objects are tombstones, see <see cref="IMapObject.Removed"/>; iterate with
/// <see cref="MapObjects.Live"/>). <see cref="Pieces"/> are output only and have no id.
/// </para>
/// <para>
/// Map objects never hold strings directly: keys, tags, themes and builder names are indices into
/// <see cref="Strings"/>. Lists are ordered by id; nothing depends on dictionary or hash-set order.
/// </para>
/// </remarks>
public sealed record LilMap
{
  /// <summary>
  /// Most entries <see cref="BoundaryTypes"/>, <see cref="Finishes"/> and <see cref="EntityTypes"/> may each hold,
  /// entry 0 included (cells, faces and entities index them with <see langword="ushort"/>).
  /// </summary>
  public const int MaxTableCount = ushort.MaxValue + 1;

  /// <summary>Interned strings; index 0 is "". Append only through the map editor's interner.</summary>
  public List<string> Strings { get; set; } = new() { "" };

  /// <summary>Spaces (coordinate frames with their grids); id = index + 1.</summary>
  public List<LilSpace> Spaces { get; set; } = new();

  /// <summary>Whole area tree as a flat list, parent/child by id; id = index + 1.</summary>
  public List<LilMapArea> Areas { get; set; } = new();

  /// <summary>Boundary types, indexed by <see cref="LilFace.BoundaryType"/>; entry 0 is "no boundary".</summary>
  public List<LilBoundaryType> BoundaryTypes { get; set; } = new() { new LilBoundaryType() };

  /// <summary>Finishes, indexed by face finishes and <see cref="LilCell.Material"/>; entry 0 is "theme default".</summary>
  public List<LilFinish> Finishes { get; set; } = new() { new LilFinish() };

  /// <summary>Entity types, indexed by <see cref="LilEntity.Type"/>; entry 0 is "none" (used by no entity).</summary>
  public List<LilEntityType> EntityTypes { get; set; } = new() { new LilEntityType() };

  /// <summary>Openings; id = index + 1.</summary>
  public List<LilOpening> Openings { get; set; } = new();

  /// <summary>Features (stairs, ramps, ladders, ropes); id = index + 1.</summary>
  public List<LilFeature> Features { get; set; } = new();

  /// <summary>Planned passages between areas; id = index + 1.</summary>
  public List<LilPassage> Passages { get; set; } = new();

  /// <summary>Portals; id = index + 1.</summary>
  public List<LilPortal> Portals { get; set; } = new();

  /// <summary>Entities; id = index + 1.</summary>
  public List<LilEntity> Entities { get; set; } = new();

  /// <summary>Links between openings, features and entities; id = index + 1. Removing an object removes its links.</summary>
  public List<LilObjectLink> ObjectLinks { get; set; } = new();

  /// <summary>Realization pieces (output layer); no ids.</summary>
  public List<LilPiece> Pieces { get; set; } = new();

  /// <summary>
  /// Degeneration of every area that sets none and inherits none, at least 0. Copied from the configuration when the map is
  /// started and never changed, so a map keeps its value whatever happens to its configuration.
  /// </summary>
  public float Degeneration { get; set; }

  /// <summary>
  /// How worn every area looks that sets no wear and inherits none, 0 (new) to 1. Copied from the configuration like
  /// <see cref="Degeneration"/>, and never changed.
  /// </summary>
  public float Wear { get; set; }

  /// <summary>
  /// Revision of the last realization, −1 when never realized. Pieces are stale in the chunks stamped after it
  /// (<see cref="LilSpace.ChunksChangedSince"/>); the next realization redoes only those. At most <see cref="Revision"/>.
  /// </summary>
  public long RealizedRevision { get; set; } = -1;

  /// <summary>
  /// Current revision, starting at 0. The map generator raises it once at the start of every map step that does
  /// work (the editor app through <see cref="Api.Editor.LevelMapEditor.BeginRevision"/>); editor writes stamp the
  /// chunks they change with it (see <see cref="LilSpace.ChunksChangedSince"/>).
  /// </summary>
  public long Revision { get; set; }
}
