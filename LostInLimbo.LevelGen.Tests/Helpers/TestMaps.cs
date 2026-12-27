using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Every hand-made map the tests start from, in one place. Each map is a nested class with its layout
/// constants, <c>CreateEditor()</c> (a <see cref="LevelMapEditor"/> over a fresh copy, built with the map's
/// world seed) and <c>Create()</c> (the fresh map).
/// </summary>
/// <remarks>
/// <para>
/// <b>Every map here must be valid</b>: <see cref="LostInLimbo.LevelGen.Api.Map.LevelMapValidation.Validate"/> succeeds, with exactly
/// the warnings listed in <see cref="All"/>. <c>TestMapsTests</c> enforces it. When new validation rejects one
/// of these maps, fix the map (and the tests that rely on its layout); never weaken the check or drop the map.
/// List a warning only with the reason it is expected.
/// </para>
/// <para>
/// Maps broken on purpose do not belong here: a test that needs one builds it from a map here and breaks it.
/// </para>
/// </remarks>
internal static partial class TestMaps
{
  /// <summary>A map of the registry, with the warnings validation is expected to report for it.</summary>
  /// <param name="Name">Name of the map (its nested class).</param>
  /// <param name="Create">Creates a fresh instance.</param>
  /// <param name="ExpectedWarnings">Warning codes, in reporting order; empty for nearly every map.</param>
  public sealed record Entry(string Name, Func<LilMap> Create, EnIssueCode[] ExpectedWarnings)
  {
    /// <inheritdoc/>
    public override string ToString() => Name;
  }

  /// <summary>Every map, in declaration order.</summary>
  public static IReadOnlyList<Entry> All { get; } =
  [
    new(nameof(Annexed), Annexed.Create, []),
    new(nameof(Passages), Passages.Create, []),
    new(nameof(Storey), Storey.Create, []),
    new(nameof(OneRoom), OneRoom.Create, []),
    new(nameof(FullyPopulated), FullyPopulated.Create, []),
    new(nameof(TwoSpaceHouse), TwoSpaceHouse.Create, []),
    new(nameof(HallGarden), HallGarden.Create, []),
    new(nameof(HallCellar), HallCellar.Create, []),
    new(nameof(HouseTree), HouseTree.Create, []),
    // The write tests grow ownership from nothing, so the three leaves start without cells.
    new(nameof(PlannedTree), PlannedTree.Create, [EnIssueCode.MapLeafWithoutCells, EnIssueCode.MapLeafWithoutCells, EnIssueCode.MapLeafWithoutCells]),
    new(nameof(OneSpace), OneSpace.Create, []),
    new(nameof(OwnedRoot), OwnedRoot.Create, []),
    new(nameof(Stacking), Stacking.Create, []),
    new(nameof(Thickness), Thickness.Create, []),
    new(nameof(Paths), Paths.Create, []),
    new(nameof(Drawn), Drawn.Create, []),
    new(nameof(Stairs), Stairs.Create, []),
    new(nameof(Flat), Flat.Create, []),
  ];

  /// <summary>Box from min and max corner (both inclusive).</summary>
  public static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Local box of the default test entity type: 0.5 × 0.5 × 0.5 m, pivot at the bottom center.</summary>
  public static readonly (Vector3 Min, Vector3 Max) DefaultEntityBox = (new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 0.5f));

  /// <summary>
  /// Add (or find) an entity type with the default box and <see cref="EnOccupancy.Body"/> under the given key.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="key">Semantic key, e.g. "prop.crate".</param>
  /// <returns>Its index in the entity type table.</returns>
  public static ushort EntityType(LevelMapEditor editor, string key) =>
    editor.AddEntityType(new LilEntityTypeSpec { Key = key, BoxMin = DefaultEntityBox.Min, BoxMax = DefaultEntityBox.Max, Occupancy = EnOccupancy.Body });

  /// <summary>
  /// Add (or find) a point entity type (zero box, claims nothing) under the given key: for test entities
  /// whose collision does not matter, e.g. wall-mounted ones, whose default box would reach through the wall.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="key">Semantic key, e.g. "prop.torch".</param>
  /// <returns>Its index in the entity type table.</returns>
  public static ushort PointEntityType(LevelMapEditor editor, string key) =>
    editor.AddEntityType(new LilEntityTypeSpec { Key = key, Occupancy = EnOccupancy.None });

  /// <summary>Boundary type flags of an ordinary wall: blocks movement and sight, mountable.</summary>
  private const EnBoundaryFlags SolidMountable = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;

  /// <summary>Boundary type flags of a plain slab or glass: blocks movement and sight.</summary>
  private const EnBoundaryFlags Solid = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight;
}
