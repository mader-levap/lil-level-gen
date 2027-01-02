using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// One thing that can be placed: a model with what builders and realization need to know about it.
/// </summary>
/// <remarks>
/// Lengths are in meters. The local frame has Z up; +Y is an entity's front, an opening's front side and the visible side of
/// a half panel. Which fields apply depends on <see cref="Kind"/>; each says so when it isn't for all kinds. A field that is
/// required but not set is null, never a made-up value.
/// </remarks>
public sealed record ThmAsset
{
  #region All kinds

  /// <summary>What the asset is used for; never <see cref="EnThmAssetKind.None"/>.</summary>
  public EnThmAssetKind Kind { get; init; }

  /// <summary>
  /// What the asset looks like, for whoever makes its model; may name references (links or paths). Null or empty when nobody
  /// wrote it. Sizes are said by the other fields, which count. Generation never reads it.
  /// </summary>
  public string? Description { get; init; }

  /// <summary>
  /// How the asset looks from above, for drawn plans; null for a plain box. Generation never reads it, and the validator doesn't
  /// check it.
  /// </summary>
  /// <remarks>
  /// <para>Shapes separated by <c>;</c>, later ones over earlier ones, each in one of these forms:</para>
  /// <para><c>rect minX minY maxX maxY</c>, perhaps with rounded corners: <c>r0.04</c> for all, or <c>r0.03/0.18</c> for the back
  /// (toward -Y) and the front ones (toward +Y).</para>
  /// <para><c>ellipse minX minY maxX maxY</c></para>
  /// <para>Numbers are meters in the local frame, as in <see cref="Box"/>, and stay within the box.</para>
  /// </remarks>
  public string? TopDown { get; init; }

  /// <summary>Tags with a namespace, e.g. <c>t.furniture</c>, <c>c.cheap</c>; not null. Never structural ones (<c>s.</c>).</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>
  /// The model's box at scale 1, relative to the pivot. Required for <see cref="EnThmAssetKind.Entity"/>,
  /// <see cref="EnThmAssetKind.EntityPart"/> and <see cref="EnThmAssetKind.Feature"/>; for other kinds only previews use it.
  /// </summary>
  public LilLocalBox? Box { get; init; }

  /// <summary>
  /// Local axes the realizer may scale: Y for a two-sided panel and a component standing
  /// <see cref="EnOpeningPlace.Through"/> the wall, X and Z for a fill panel, all for a filler, X and/or Z for a dressing, and
  /// for a feature the axes it adapts to. Not used by <see cref="EnThmAssetKind.Opening"/>, whose size is fixed.
  /// </summary>
  public EnThmAxes Stretch { get; init; }

  /// <summary>Material slots of the model; not null.</summary>
  public IReadOnlyList<ThmMaterialSlot> MaterialSlots { get; init; } = [];

  /// <summary>
  /// Alternative looks besides the base look; not null. They change materials only, never a box, surface or rest face.
  /// </summary>
  public IReadOnlyList<ThmVariant> Variants { get; init; } = [];

  /// <summary>Which pieces share a drawn look.</summary>
  public EnVariantScope VariantScope { get; init; }

  /// <summary>Light the consumer adds; null for none.</summary>
  public ThmLight? Light { get; init; }

  /// <summary>
  /// Logical model id, e.g. <c>props/home/tv_crt</c>, which each consumer maps to its own file; not a path. Null for an asset
  /// the consumer handles by key.
  /// </summary>
  public string? Model { get; init; }

  /// <summary>
  /// Technical facts about the model that differ from those of the catalog (<see cref="ThmAssets.Meta"/>); null for none. Generation
  /// never reads it.
  /// </summary>
  public ThmAssetMeta? Meta { get; init; }

  #endregion

  #region Entities

  /// <summary>Slots the entity claims. <see cref="EnThmAssetKind.Entity"/> only.</summary>
  public EnOccupancy Occupancy { get; init; }

  /// <summary>
  /// The inner box: how far the drawn box may clip into walls and slabs. Within the box; null means <see cref="Box"/>, so nothing
  /// clips. <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public LilLocalBox? InnerBox { get; init; }

  /// <summary>
  /// The space other things leave free, e.g. room to open a lid; not null. Empty means <see cref="Box"/>. Otherwise only
  /// these boxes count: they may leave parts of the box out, and reach at most 1 m past it on each side. Only for placing things while a map is generated and checked: it is
  /// not the collision of the asset itself, and walls, openings and kept space go by the real box.
  /// <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public IReadOnlyList<LilMapCollision> MapCollisions { get; init; } = [];

  /// <summary>
  /// Places where carried entities may stand; not null. <see cref="EnThmAssetKind.Entity"/> with
  /// <see cref="EnOccupancy.Body"/> only.
  /// </summary>
  public IReadOnlyList<ThmSurface> Surfaces { get; init; } = [];

  /// <summary>
  /// Places at which the entity holds another one, e.g. the bar of a paper holder; not null. Needs no <see cref="EnOccupancy.Body"/>, so also something flat on a
  /// wall can have them. <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public IReadOnlyList<ThmHold> Holds { get; init; } = [];

  /// <summary>
  /// Faces the entity may rest on when carried. Null means not set: <see cref="EnRestFaces.Bottom"/> with the tag
  /// <c>t.tabletop</c>, otherwise none. <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public EnRestFaces? RestFaces { get; init; }

  /// <summary>Natural mount, a hint for builders. <see cref="EnThmAssetKind.Entity"/> only.</summary>
  public EnThmMount Mount { get; init; }

  /// <summary>Space to keep clear around the entity, e.g. in front of a wardrobe; not null. <see cref="EnThmAssetKind.Entity"/> only.</summary>
  public IReadOnlyList<ThmClearance> Clearance { get; init; } = [];

  /// <summary>
  /// Parts that the game may move, such as doors and drawers; not null. They are drawn with the entity, always placed closed, and generation
  /// never reads them. <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public IReadOnlyList<ThmMovingPart> MovingParts { get; init; } = [];

  /// <summary>
  /// The sides at which this version of <see cref="VersionOf"/> needs a wall, e.g. because it is open there or something hangs on the wall. It has to touch
  /// the wall all along. None for an asset that is no version. <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public EnThmSides NeedsWalls { get; init; }

  /// <summary>
  /// Key of the entity asset this one takes the place of where the walls of <see cref="NeedsWalls"/> are: its base, which needs no walls and fits
  /// anywhere. A version is never chosen on its own; it has the same box and tags as its base, and
  /// may leave more of it free (<see cref="MapCollisions"/>), but never less. Null for an asset that is no version.
  /// <see cref="EnThmAssetKind.Entity"/> only.
  /// </summary>
  public string? VersionOf { get; init; }

  #endregion

  #region Panels, openings, features and dressing

  /// <summary>
  /// What the asset fits. For <see cref="EnThmAssetKind.Panel"/>, <see cref="EnThmAssetKind.HalfPanel"/>,
  /// <see cref="EnThmAssetKind.Opening"/>, <see cref="EnThmAssetKind.Feature"/> and <see cref="EnThmAssetKind.Dressing"/>.
  /// </summary>
  public ThmFits? Fits { get; init; }

  /// <summary>
  /// How far the model stands out of the wall's surface, at least 0; 0 is flat. Nothing may reach below the surface. Keep it
  /// shallow: things on the wall are placed against its surface. <see cref="EnThmAssetKind.HalfPanel"/> only.
  /// </summary>
  public float Relief { get; init; }

  /// <summary>
  /// The clear, passable size. One fixed size: another size is another asset. Required for
  /// <see cref="EnThmAssetKind.Opening"/>, which alone has it.
  /// </summary>
  public ThmClear? Clear { get; init; }

  /// <summary>
  /// Width of the frame on each side, measured outward from the clear area; both together are the outline the model covers. A
  /// door usually has none at the bottom: its clear area starts on the threshold, which only fills the wall itself. In front of
  /// the wall, its model's sides should therefore reach further down than the outline, to the floor; that part isn't counted here.
  /// Required for <see cref="EnThmAssetKind.Opening"/>, which alone has it.
  /// </summary>
  public LilInset? Frame { get; init; }

  /// <summary>
  /// How far the frame may stand out of the wall on each side, at least 0 and below 0.5. Things beside the opening are kept
  /// clear of it by this much. <see cref="EnThmAssetKind.Opening"/> only.
  /// </summary>
  public float FrameProtrusion { get; init; }

  /// <summary>
  /// Fixed depth of the model, the part standing out of the wall included; greater than 0. Decides which walls the opening
  /// fits. Required for <see cref="EnThmAssetKind.Opening"/> and <see cref="EnThmAssetKind.OpeningPart"/>, except for a
  /// part used <see cref="EnOpeningPlace.Through"/> the wall.
  /// </summary>
  public float? Depth { get; init; }

  /// <summary>
  /// Where the asset's own model stands in the wall; never <see cref="EnOpeningPlace.Through"/>.
  /// <see cref="EnThmAssetKind.Opening"/> only.
  /// </summary>
  public EnOpeningPlace Place { get; init; }

  /// <summary>
  /// Further pieces of the opening, such as a back face, a lining or leaves; not null. Not to be confused with
  /// <see cref="Parts"/>. <see cref="EnThmAssetKind.Opening"/> only.
  /// </summary>
  public IReadOnlyList<ThmOpeningComponent> Components { get; init; } = [];

  /// <summary>
  /// The assets of a row of joined openings; null when it can't be joined. <see cref="EnThmAssetKind.Opening"/> and
  /// <see cref="EnThmAssetKind.Dressing"/> only.
  /// </summary>
  public ThmOpeningParts? Parts { get; init; }

  /// <summary>
  /// Key of the mirrored twin (hinges on the other side); null when the asset looks the same mirrored.
  /// <see cref="EnThmAssetKind.Opening"/> and <see cref="EnThmAssetKind.Dressing"/> only.
  /// </summary>
  public string? Mirror { get; init; }

  /// <summary>
  /// Key of the threshold that fills the gap between the floors and a frame without a lower edge: a <see cref="EnThmAssetKind.Seam"/>
  /// asset stretching along all axes. Null takes the theme's (<see cref="Themes.ThmSeamDefaults.Threshold"/>), if it has one;
  /// <see cref="Themes.ThmSeamDefaults.NoThreshold"/> says there is none, whatever the theme has. A joined row or a mirrored opening
  /// takes that of the asset it was given, not of its parts or twin. <see cref="EnThmAssetKind.Opening"/> only.
  /// </summary>
  public string? Threshold { get; init; }

  /// <summary>Space to keep clear on both sides of the opening; null for none. <see cref="EnThmAssetKind.Opening"/> only.</summary>
  public ThmOpeningClearance? OpeningClearance { get; init; }

  /// <summary>
  /// Where the pivot sits in the opening's clear area, as fractions (0 to 1) of its width and height; null means the center.
  /// Ignored along stretched axes. <see cref="EnThmAssetKind.Dressing"/> only.
  /// </summary>
  public Vector2? Anchor { get; init; }

  #endregion
}
