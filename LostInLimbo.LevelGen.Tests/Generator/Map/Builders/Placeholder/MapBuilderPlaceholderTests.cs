using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the placeholder map builder through the map generator: root step, <c>outside</c> expansion, the two steps of
/// <c>inside</c> and completion.
/// </summary>
public sealed class MapBuilderPlaceholderTests
{
  /// <summary>Default world seed of these tests.</summary>
  private const long WorldSeed = 5;

  /// <summary>Expected outside box: x -4..5, y -6..3, z -1..4 (inclusive).</summary>
  private static readonly LilBox ExpectedOutsideBox = new(new LilPoint(-4, -6, -1), new LilPoint(10, 10, 6));

  /// <summary>A map generator over <paramref name="world"/> with the placeholder as root and registry lookup.</summary>
  private static MapGenerator NewGenerator(LilWorld world, long seed = WorldSeed) =>
    new(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);

  /// <summary>A fresh world after a given number of map steps.</summary>
  private static LilWorld WorldAfter(int steps, long seed = WorldSeed)
  {
    var world = MapRunHelpers.NewWorld();
    var generator = NewGenerator(world, seed);
    for (var step = 0; step < steps; step++) generator.ExecuteStep();
    return world;
  }

  /// <summary>Tag texts of an area.</summary>
  private static string[] TagsOf(LilMap map, LilMapArea area) => area.Tags.Select(tag => map.Strings[tag]).ToArray();

  /// <summary>Axes on which a box crosses no chunk plane (no plane k * chunk with box cells on both sides).</summary>
  private static List<string> AxesWithoutChunkCrossing(LilBox box)
  {
    var max = MaxCell(box);
    (string Axis, int Min, int Max, int Chunk)[] axes =
    [
      ("X", box.Min.X, max.X, ChunkAddressing.ChunkSizeX),
      ("Y", box.Min.Y, max.Y, ChunkAddressing.ChunkSizeY),
      ("Z", box.Min.Z, max.Z, ChunkAddressing.ChunkSizeZ),
    ];
    // First plane above min: floor(min / chunk) * chunk + chunk; it is crossed when it is <= max.
    return axes.Where(axis => (int)Math.Floor((double)axis.Min / axis.Chunk) * axis.Chunk + axis.Chunk > axis.Max)
      .Select(axis => axis.Axis).ToList();
  }

  /// <summary>Last cell of a box (inclusive).</summary>
  private static LilPoint MaxCell(LilBox box) =>
    new(box.Min.X + box.Size.X - 1, box.Min.Y + box.Size.Y - 1, box.Min.Z + box.Size.Z - 1);

  #region Root

  /// <summary>The root step: the <c>outside</c> area and the box it owns.</summary>
  public sealed class RootTests
  {
    [Fact]
    public void ExecuteStep_OnEmptyMap_CreatesOutsideRoot()
    {
      // Arrange: Fresh world.
      var world = MapRunHelpers.NewWorld();

      // Act: Run the root step.
      var result = NewGenerator(world).ExecuteStep();

      // Assert: One space and one planned root area named after the placeholder, tagged outside.
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Outcome: {result.Outcome}.");
      var map = world.Map;
      Assert.True(map.Spaces.Count == 1 && !map.Spaces[0].Removed, $"Spaces: {map.Spaces.Count}.");
      Assert.True(map.Areas.Count == 1, $"Areas: {map.Areas.Count}.");
      var area = map.Areas[0];
      Assert.True(area is { Id: 1, ParentId: 0, Depth: 0, SpaceId: 1, State: EnAreaState.Planned, Role: EnAreaRole.Normal },
        $"Area: id {area.Id}, parent {area.ParentId}, depth {area.Depth}, space {area.SpaceId}, {area.State}, {area.Role}.");
      Assert.True(map.Strings[area.Builder] == "placeholder", $"Builder: '{map.Strings[area.Builder]}'.");
      Assert.True(TagsOf(map, area).SequenceEqual(["s.outside"]), $"Tags: {string.Join(", ", TagsOf(map, area))}.");
      Assert.True(map.Strings[area.Theme] == "debug", $"Theme: '{map.Strings[area.Theme]}'.");
      Assert.True(area.Bounds == ExpectedOutsideBox, $"Bounds: {area.Bounds}.");
    }

    [Fact]
    public void ExecuteStep_OnEmptyMap_OwnsExactlyTheOutsideBox()
    {
      // Arrange: Fresh world.
      var world = MapRunHelpers.NewWorld();
      var box = ExpectedOutsideBox;

      // Act: Run the root step.
      NewGenerator(world).ExecuteStep();

      // Assert: Every cell of the box is owned by area 1, and the cells one beyond each face are unowned.
      var space = world.Map.Spaces[0];
      var unowned = box.Cells().Where(cell => space.GetOwner(cell) != 1).ToList();
      Assert.True(unowned.Count == 0, $"{unowned.Count} box cells not owned by area 1, first {unowned.FirstOrDefault()}.");
      var max = MaxCell(box);
      LilPoint[] beyond =
      [
        box.Min with { X = box.Min.X - 1 }, max with { X = max.X + 1 },
        box.Min with { Y = box.Min.Y - 1 }, max with { Y = max.Y + 1 },
        box.Min with { Z = box.Min.Z - 1 }, max with { Z = max.Z + 1 },
      ];
      foreach (var cell in beyond)
        Assert.True(space.GetOwner(cell) == 0, $"Cell {cell} outside the box is owned by {space.GetOwner(cell)}.");
    }

    [Fact]
    public void OutsideBox_CrossesChunkPlaneOnEachAxis()
    {
      // Act: Find the axes on which the builder's box crosses no chunk plane.
      var missing = AxesWithoutChunkCrossing(MapBuilderPlaceholder.OutsideBox);

      // Assert: None.
      Assert.True(missing.Count == 0, $"Outside box {MapBuilderPlaceholder.OutsideBox} crosses no chunk plane on {string.Join(", ", missing)}.");
    }
  }

  #endregion

  #region Outside expansion

  /// <summary>The expansion of <c>outside</c> into the room <c>inside</c> and the finalized rest.</summary>
  public sealed class OutsideExpansionTests
  {
    /// <summary>World seeds swept by the size tests.</summary>
    private static readonly long[] Seeds = Enumerable.Range(0, 50).Select(seed => (long)seed).ToArray();

    [Fact]
    public void ExpandOutside_CreatesInsideAndRest()
    {
      // Act: Root step and outside expansion.
      var world = WorldAfter(steps: 2);

      // Assert: outside expanded into a planned room and a finalized rest.
      var map = world.Map;
      Assert.True(map.Areas.Count == 3, $"Areas: {map.Areas.Count}.");
      var (outside, inside, rest) = (map.Areas[0], map.Areas[1], map.Areas[2]);
      Assert.True(outside.State == EnAreaState.Expanded && outside.ChildIds.SequenceEqual([2, 3]),
        $"Outside: {outside.State}, children {string.Join(", ", outside.ChildIds)}.");
      Assert.True(TagsOf(map, inside).SequenceEqual(["s.inside"]) && inside is { Priority: 1, Depth: 1, State: EnAreaState.Planned },
        $"Inside: tags {string.Join(", ", TagsOf(map, inside))}, priority {inside.Priority}, depth {inside.Depth}, {inside.State}.");
      Assert.True(map.Strings[inside.Builder] == "placeholder", $"Inside builder: '{map.Strings[inside.Builder]}'.");
      Assert.True(TagsOf(map, rest).SequenceEqual(["s.outside.rest"]) && rest is { Priority: 0, Depth: 1, State: EnAreaState.Finalized },
        $"Rest: tags {string.Join(", ", TagsOf(map, rest))}, priority {rest.Priority}, depth {rest.Depth}, {rest.State}.");
      Assert.True(map.Strings[rest.Zone] == "outdoors" && rest is { Theme: 0, Subtheme: 0 } && inside is { Theme: 0, Subtheme: 0, Zone: 0 },
        $"Rest: zone '{map.Strings[rest.Zone]}'; only it sets a part of the theme path.");
    }

    /// <summary>Role of a face for the building, by the theme paths of the areas on both sides.</summary>
    private static EnBoundaryRole RoleOf(LilMap map, ThmCatalog catalog, LilFaceRef face)
    {
      var space = map.Spaces[0];
      var resolver = new ThemeResolver(catalog);
      return ThemeBorders.RoleOf(map.BoundaryTypes[space.GetFace(face).BoundaryType].Kind, PathOn(EnFaceSide.A), PathOn(EnFaceSide.B));

      ResolvedPath? PathOn(EnFaceSide side)
      {
        var owner = space.GetOwner(face.GetCell(side));
        return owner == 0 ? null : resolver.Resolve(ThmPath.Of(map, LevelMapQueries.ResolveTheme(map, owner)));
      }
    }

    [Fact]
    public void CompletedRoom_FacesOutside_HaveExteriorRoles()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map and its room.
        var world = WorldAfter(steps: 4, seed);
        var (map, catalog) = (world.Map, world.Meta.Catalog!);
        var room = map.Areas[1].Bounds!.Value;
        var above = new LilPoint(room.Min.X, room.Min.Y, room.Max.Z);

        // Act: Boundary roles of a face of every wall, and of the top slab.
        var roles = new[] { EnMount.XMinus, EnMount.YMinus }.Select(mount => FaceAddressing.FaceOf(room.Min, mount).Face)
          .Concat([new LilFaceRef(new LilPoint(room.Max.X, room.Min.Y, room.Min.Z), EnDimension.X), new LilFaceRef(new LilPoint(room.Min.X, room.Max.Y, room.Min.Z), EnDimension.Y)])
          .Append(new LilFaceRef(above, EnDimension.Z)).Select(face => RoleOf(map, catalog, face)).ToList();

        // Assert: Walls are outer walls, and the slab is a roof.
        Assert.True(roles.Take(4).All(role => role == EnBoundaryRole.ExteriorWall) && roles[4] == EnBoundaryRole.RoofSlab,
          $"Seed {seed}: roles {string.Join(", ", roles)}.");
      }
    }

    [Fact]
    public void ExpandOutside_InsideIsCenteredSizedAndOnBottomLayer()
    {
      // Arrange: Sizes seen over the seed sweep.
      var sizesX = new HashSet<int>();
      var sizesY = new HashSet<int>();

      foreach (var seed in Seeds)
      {
        // Act: Root step and outside expansion.
        var world = WorldAfter(steps: 2, seed);

        // Assert: Size in range, centered (rounded down), on the bottom layer, at least 1 cell of margin.
        var bounds = world.Map.Areas[1].Bounds;
        Assert.True(bounds is not null, $"Seed {seed}: inside owns no cells.");
        var box = bounds.Value;
        var outside = ExpectedOutsideBox;
        Assert.True(box.Size.X is >= 4 and <= 8 && box.Size.Y is >= 4 and <= 8 && box.Size.Z == 3, $"Seed {seed}: size {box.Size}.");
        Assert.True(box.Min.X == outside.Min.X + (outside.Size.X - box.Size.X) / 2
          && box.Min.Y == outside.Min.Y + (outside.Size.Y - box.Size.Y) / 2, $"Seed {seed}: min {box.Min} not centered.");
        Assert.True(box.Min.Z == outside.Min.Z, $"Seed {seed}: min Z {box.Min.Z} not on the bottom layer.");
        var (max, outsideMax) = (MaxCell(box), MaxCell(outside));
        Assert.True(box.Min.X > outside.Min.X && box.Min.Y > outside.Min.Y && max.X < outsideMax.X && max.Y < outsideMax.Y,
          $"Seed {seed}: box {box} leaves no margin in {outside}.");
        sizesX.Add(box.Size.X);
        sizesY.Add(box.Size.Y);
      }

      // Assert: The size is really random.
      Assert.True(sizesX.Count >= 2 && sizesY.Count >= 2, $"Sizes seen: X {string.Join(", ", sizesX)}; Y {string.Join(", ", sizesY)}.");
    }

    [Fact]
    public void InsideBox_ForEverySize_CrossesChunkPlaneOnEachAxis()
    {
      // Arrange: Every room size the builder can roll.
      var sizes = Enumerable.Range(MapBuilderPlaceholder.InsideMinSize,
        MapBuilderPlaceholder.InsideMaxSize - MapBuilderPlaceholder.InsideMinSize + 1).ToArray();

      foreach (var sizeX in sizes)
        foreach (var sizeY in sizes)
        {
          // Act: Center the room in the outside box.
          var box = MapBuilderPlaceholder.InsideBox(MapBuilderPlaceholder.OutsideBox, sizeX, sizeY);
          var missing = AxesWithoutChunkCrossing(box);

          // Assert: It crosses a chunk plane on every axis.
          Assert.True(missing.Count == 0, $"Room {box} crosses no chunk plane on {string.Join(", ", missing)}.");
        }
    }

    [Fact]
    public void ExpandOutside_GeneratedRoomsCrossChunkPlaneOnEachAxis()
    {
      foreach (var seed in Seeds)
      {
        // Act: Root step and outside expansion.
        var box = WorldAfter(steps: 2, seed).Map.Areas[1].Bounds!.Value; // Checked non-null by the sizing test.

        // Assert: The generated room crosses a chunk plane on every axis.
        var missing = AxesWithoutChunkCrossing(box);
        Assert.True(missing.Count == 0, $"Seed {seed}: room {box} crosses no chunk plane on {string.Join(", ", missing)}.");
      }
    }

    [Fact]
    public void ExpandOutside_RestOwnsEverythingElse()
    {
      // Act: Root step and outside expansion.
      var world = WorldAfter(steps: 2);

      // Assert: Room cells belong to inside, all other box cells to the rest; nothing outside the box is owned.
      var space = world.Map.Spaces[0];
      var insideBox = world.Map.Areas[1].Bounds!.Value; // Checked non-null by the sizing test.
      foreach (var cell in ExpectedOutsideBox.Cells())
      {
        var expected = insideBox.Contains(cell) ? 2 : 3;
        Assert.True(space.GetOwner(cell) == expected, $"Cell {cell} owned by {space.GetOwner(cell)}, expected {expected}.");
      }
      Assert.True(world.Map.Areas[2].Bounds == ExpectedOutsideBox, $"Rest bounds: {world.Map.Areas[2].Bounds}.");
    }

    [Fact]
    public void ExpandOutside_OutsideKeepsItsBounds()
    {
      // Act: Root step and outside expansion.
      var world = WorldAfter(steps: 2);

      // Assert: outside's bounds (its own and its descendants' cells) are still the whole box.
      Assert.True(world.Map.Areas[0].Bounds == ExpectedOutsideBox, $"Outside bounds: {world.Map.Areas[0].Bounds}.");
    }

    [Fact]
    public void ExecuteStep_WithUnknownPlaceholderArea_Throws()
    {
      // Arrange: A planned area naming the placeholder but carrying neither placeholder tag.
      var world = MapRunHelpers.NewWorld();
      var editor = new LevelMapEditor(world.Map, WorldSeed);
      editor.AddSpace();
      editor.AddArea(new LilAreaSpec { SpaceId = 1, Builder = "placeholder", Tags = ["s.other"] });

      // Act/Assert: The builder refuses it.
      Assert.Throws<InvalidOperationException>(() => NewGenerator(world).ExecuteStep());
    }
  }

  #endregion

  #region Completion

  /// <summary>Progress, completion and determinism over the whole run.</summary>
  public sealed class CompletionTests
  {
    [Fact]
    public void ExecuteStep_FourTimes_FinalizesInsideAndCompletes()
    {
      // Arrange: Fresh world and generator.
      var world = MapRunHelpers.NewWorld();
      var generator = NewGenerator(world);
      var progress = new List<float> { generator.EstimateProgress() };
      var complete = new List<bool>();

      // Act: Root step, outside expansion, room geometry, room entities; note progress and completion after each.
      for (var step = 0; step < 4; step++)
      {
        var result = generator.ExecuteStep();
        Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Step {step + 1}: {result.Outcome}.");
        progress.Add(generator.EstimateProgress());
        complete.Add(generator.IsComplete());
      }

      // Assert: Progress rises at every step after the root: outside planned 0/1, then outside and rest done of 3, then
      // inside half built (stage 1 of 2), then complete.
      float[] expected = [0f, 0f, 2f / 3f, 5f / 6f, 1f];
      Assert.True(progress.Zip(expected, (actual, wanted) => Math.Abs(actual - wanted) < 1e-6f).All(near => near),
        $"Progress: {string.Join(", ", progress)}; expected {string.Join(", ", expected)}.");

      // Assert: Complete only after the fourth step, with inside finalized and no pieces (steps never realize);
      // progress never drops and ends at 1.
      Assert.True(complete.SequenceEqual([false, false, false, true]), $"Completion: {string.Join(", ", complete)}.");
      Assert.True(world.Map.Areas[1].State == EnAreaState.Finalized, $"Inside state: {world.Map.Areas[1].State}.");
      Assert.True(world.Map.Pieces.Count == 0 && world.Map.RealizedRevision == -1,
        $"{world.Map.Pieces.Count} pieces, realized at {world.Map.RealizedRevision}.");
      Assert.True(world.Stats.Steps == 4, $"Steps: {world.Stats.Steps}.");
      Assert.True(progress[^1] == 1f, $"Final progress: {progress[^1]}.");
      Assert.True(progress.Zip(progress.Skip(1), (before, after) => after >= before).All(rises => rises),
        $"Progress decreased: {string.Join(", ", progress)}.");
    }

    [Fact]
    public void ExecuteStep_WithSameSeed_ProducesIdenticalMaps()
    {
      // Arrange: Two fresh worlds.
      var first = MapRunHelpers.NewWorld();
      var second = MapRunHelpers.NewWorld();

      // Act: Run both to completion.
      foreach (var world in new[] { first, second })
      {
        var generator = NewGenerator(world);
        MapRunHelpers.RunToCompletion(generator);
      }

      // Assert: Identical maps.
      DeepAssert.Equal(first.Map, second.Map);
    }
  }

  #endregion

  #region Room steps

  /// <summary>The two steps of <c>inside</c>: geometry, then entities.</summary>
  public sealed class RoomStepTests
  {
    /// <summary>Seeds of the step tests.</summary>
    private static readonly long[] Seeds = Enumerable.Range(0, 20).Select(seed => (long)seed).ToArray();

    /// <summary>Whether <paramref name="key"/> is a path reservation.</summary>
    private static bool IsPathKey(string key) => key.StartsWith(DebugKeys.EntityPrefix + PathKeeper.KeyPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Whether <paramref name="key"/> is a reservation the geometry step places: a door's or the climb's clearance, or a path.
    /// </summary>
    private static bool IsStepThreeKey(string key) =>
      IsDoorKey(key) || key == PlaceholderFurnishing.StairsClearance.Key || key == PlaceholderFurnishing.LadderClearance.Key || IsPathKey(key);

    /// <summary>Whether <paramref name="key"/> is a reservation beside a door.</summary>
    private static bool IsDoorKey(string key) => key.StartsWith("reserve.clearance.cells.", StringComparison.Ordinal);

    [Fact]
    public void AreaSteps_TwoForTheRoom_OneForTheRest()
    {
      // Arrange: The map with outside and inside made.
      var world = WorldAfter(2);
      var context = new MapBuildContext(world.Map, CnfLevelGeneration.Default, new LilStats(), 1, DebugThemeCatalog.Shared);
      var builder = new MapBuilderPlaceholder();

      // Act: Ask for the steps of both.
      var (outside, inside) = (builder.AreaSteps(context, world.Map.Areas[0]), builder.AreaSteps(context, world.Map.Areas[1]));

      // Assert: Geometry and entities for the room, a single step otherwise.
      Assert.True((outside, inside) == (1, 2), $"Outside {outside}, inside {inside}.");
    }

    [Fact]
    public void ThirdStep_BuildsGeometryAndReservation_InsideBuildingAtStageOne()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Three steps.
        var map = WorldAfter(3, seed).Map;

        // Assert: inside is building at the geometry stage, with openings; its only entities are two door clearances per door,
        // one climb clearance per climb and the path reservations joining them (at least one when there are two targets).
        var inside = map.Areas[1];
        Assert.True(inside.State == EnAreaState.Building && inside.Stage == MapBuilderPlaceholder.GeometryBuiltStage,
          $"Seed {seed}: inside {inside.State} at stage {inside.Stage}.");
        Assert.True(map.Openings.Count >= 2, $"Seed {seed}: {map.Openings.Count} openings.");
        var doors = map.Openings.Count(opening => opening.Kind == EnOpeningKind.Doorway);
        var paths = map.Entities.Count(entity => IsPathKey(map.Strings[map.EntityTypes[entity.Type].Key]));
        Assert.True((paths >= 1) == (doors + map.Features.Count >= 2) && map.Entities.Count == 2 * doors + map.Features.Count + paths
          && map.Entities.All(entity => entity.Kind == EnEntityKind.Reserve
          && IsStepThreeKey(map.Strings[map.EntityTypes[entity.Type].Key])),
          $"Seed {seed}: entities {string.Join(", ", map.Entities.Select(entity => map.Strings[map.EntityTypes[entity.Type].Key]))}, "
          + $"{doors} doors, {map.Features.Count} climbs, {paths} paths.");
        Assert.True(map.Pieces.Count == 0, $"Seed {seed}: a step made pieces.");
      }
    }

    [Fact]
    public void FourthStep_PlacesEntities_FinalizesInsideAtStageZero()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Four steps.
        var map = WorldAfter(4, seed).Map;

        // Assert: inside is finalized at stage 0, with the spawn and two door clearances per door placed; no pieces.
        var inside = map.Areas[1];
        Assert.True(inside.State == EnAreaState.Finalized && inside.Stage == 0, $"Seed {seed}: inside {inside.State} at stage {inside.Stage}.");
        Assert.True(map.Entities.Count(entity => entity.Kind == EnEntityKind.Spawn) == 1, $"Seed {seed}: spawn count.");
        Assert.True(map.Entities.Count(entity => entity.Kind == EnEntityKind.Reserve
          && IsDoorKey(map.Strings[map.EntityTypes[entity.Type].Key]))
          == 2 * map.Openings.Count(opening => opening.Kind == EnOpeningKind.Doorway), $"Seed {seed}: door clearance count.");
        Assert.True(map.Pieces.Count == 0, $"Seed {seed}: a step made pieces.");
      }
    }

    [Fact]
    public void GeometryStep_StampsEveryChunkOfRoom()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Three steps (the third builds the room at revision 3).
        var map = WorldAfter(3, seed).Map;
        var space = map.Spaces[0];

        // Assert: Revision 3; every chunk holding room cells or room faces is stamped 3.
        Assert.True(map.Revision == 3, $"Seed {seed}: revision {map.Revision}.");
        var room = map.Areas[1].Bounds!.Value;
        var withFaces = new LilBox(room.Min, new LilPoint(room.Size.X + 1, room.Size.Y + 1, room.Size.Z + 1));
        var changed = space.ChunksChangedSince(2);
        foreach (var cell in withFaces.Cells())
          Assert.True(changed.Contains(LilSpace.ChunkKeyOf(cell)), $"Seed {seed}: chunk of {cell} not stamped.");
      }
    }

    [Fact]
    public void EntityStep_StampsOnlyChunksOfNewEntities()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Four steps (the fourth places entities at revision 4).
        var map = WorldAfter(4, seed).Map;
        var space = map.Spaces[0];

        // Assert: Exactly the chunks of the entities placed in step 4 (all but the step-3 clearances and paths), all among step 3's chunks.
        var expected = new SortedSet<LilPoint>(ChunkAddressingComparer);
        foreach (var entity in map.Entities.Where(entity => !IsStepThreeKey(map.Strings[map.EntityTypes[entity.Type].Key])))
          foreach (var cell in EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]).Cells())
            expected.Add(LilSpace.ChunkKeyOf(cell));
        var changed = space.ChunksChangedSince(3);
        Assert.True(changed.SequenceEqual(expected), $"Seed {seed}: changed {string.Join(", ", changed)}, expected {string.Join(", ", expected)}.");
        var stepThree = WorldAfter(3, seed).Map.Spaces[0].ChunksChangedSince(2);
        Assert.True(changed.All(stepThree.Contains), $"Seed {seed}: the entity step stamped a chunk the geometry step did not.");
      }
    }

    [Fact]
    public void Realization_AfterLastStep_StampsPieceChunksAndRecordsRevision()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: Four steps (revision 4), then realization.
        var world = WorldAfter(4, seed);
        var realized = NewGenerator(world, seed).Realize();
        var map = world.Map;
        var space = map.Spaces[0];

        // Assert: Realized at 4, current revision 5; the chunk of every piece's position carries 4; nothing stale.
        Assert.True(realized && map.RealizedRevision == 4 && map.Revision == 5, $"Seed {seed}: realized {map.RealizedRevision}, revision {map.Revision}.");
        foreach (var piece in map.Pieces)
        {
          var key = LilSpace.ChunkKeyOf(new LilPoint((int)MathF.Floor(piece.Position.X), (int)MathF.Floor(piece.Position.Y),
            (int)MathF.Floor(piece.Position.Z)));
          Assert.True(space.TryGetChunkRevision(key, out var revision) && revision == 4, $"Seed {seed}: chunk {key} at {revision}.");
        }
        Assert.True(MapCompare.StaleChunks(map).Count == 0, $"Seed {seed}: stale {string.Join(", ", MapCompare.StaleChunks(map))}.");
      }
    }

    [Fact]
    public void RealizationAfterEachRoomStep_KeepsPiecesOfChunksWithoutEntities()
    {
      var keptCount = 0;
      foreach (var seed in Seeds)
      {
        // Arrange: Realize after the geometry step; note the pieces outside the chunks the entity step will stamp.
        var world = WorldAfter(3, seed);
        var generator = NewGenerator(world, seed);
        generator.Realize();
        generator.ExecuteStep();
        var entityChunks = world.Map.Spaces[0].ChunksChangedSince(world.Map.RealizedRevision).ToHashSet();
        bool Untouched(LilPiece piece) => piece.Source.Kind == EnPieceSource.Faces
          && !entityChunks.Contains(LilSpace.ChunkKeyOf(piece.Source.Rect!.Value.GetCells(EnFaceSide.B).Min));
        var kept = world.Map.Pieces.Where(Untouched).ToList();
        keptCount += kept.Count;

        // Act: Realize after the entity step.
        generator.Realize();

        // Assert: Those pieces are the same instances in the same order; the map matches a full realization.
        Assert.True(world.Map.Pieces.Where(Untouched).SequenceEqual(kept, ReferenceEqualityComparer.Instance),
          $"Seed {seed}: pieces of chunks without entities were redone.");
        var full = WorldAfter(4, seed);
        NewGenerator(full, seed).Realize();
        MapCompare.EqualIgnoringOrderAndRevisions(full.Map, world.Map);
      }
      Assert.True(keptCount > 0, "No seed has pieces away from entities.");
    }

    /// <summary>Chunk keys in (Z, Y, X) order, as <see cref="LilSpace.ChunksChangedSince"/> lists them.</summary>
    private static readonly IComparer<LilPoint> ChunkAddressingComparer =
      Comparer<LilPoint>.Create((a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));

    [Fact]
    public void MapValidator_AfterGeometryStep_ReportsNoIssues()
    {
      foreach (var seed in Seeds)
      {
        // Arrange/Act: A partially built room, validated.
        var result = new MapValidator(WorldAfter(3, seed).Map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

        // Assert: Neither errors nor warnings.
        Assert.True(result.Success && result.Issues.Count == 0,
          $"Seed {seed}: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");
      }
    }

    [Fact]
    public void PausedAfterGeometry_CopiedOrSerialized_ContinuesIdentically()
    {
      // Arrange: An uninterrupted run, and worlds paused after the geometry step, then copied or round-tripped.
      var whole = WorldAfter(4);
      var paused = WorldAfter(3);
      var copied = WorldCopy.Copy(paused)!;
      using var stream = new MemoryStream();
      LevelGenWorldSerializer.Write(paused, stream);
      stream.Position = 0;
      var loaded = LevelGenWorldSerializer.Read(stream);

      // Act: Continue both with fresh generators.
      foreach (var world in new[] { copied, loaded })
      {
        var generator = NewGenerator(world);
        generator.ExecuteStep();
      }

      // Assert: The same map as the uninterrupted run.
      DeepAssert.Equal(whole.Map, copied.Map);
      DeepAssert.Equal(whole.Map, loaded.Map);
    }

    [Fact]
    public void ExecuteStep_InsideAtUnknownStage_Throws()
    {
      // Arrange: A world after the geometry step, with inside pushed to stage 2.
      var world = WorldAfter(3);
      new LevelMapEditor(world.Map, WorldSeed).AdvanceArea(2);

      // Act/Assert: The builder refuses to continue it.
      Assert.Throws<InvalidOperationException>(() => NewGenerator(world).ExecuteStep());
    }
  }

  #endregion
}
