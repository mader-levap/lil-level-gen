using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Catalogs.Home;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>One room built alone, in home's look unless said otherwise. Unlike <see cref="StandaloneRun"/>, it may fail.</summary>
/// <param name="World">The world as the run left it; not realized.</param>
/// <param name="Failure">Why the run failed; null when it is finished.</param>
/// <param name="Requests">The catalog queries that found nothing.</param>
internal sealed record RoomRun(LilWorld World, string? Failure, CatalogRequestRecorder Requests)
{
  /// <summary>Most steps a room may take, the root's included.</summary>
  private const int MaxSteps = 10;

  /// <summary>The map.</summary>
  public LilMap Map => World.Map;

  /// <summary>The live entities.</summary>
  public IReadOnlyList<LilEntity> Entities => Map.Entities.Where(entity => !entity.Removed).ToList();

  /// <summary>The floor cells inside its doors.</summary>
  public IReadOnlyList<LilPoint> DoorCells => Map.Openings.Where(opening => !opening.Removed && opening.Kind == EnOpeningKind.Doorway)
    .SelectMany(opening => new[] { EnFaceSide.A, EnFaceSide.B }.Select(side => opening.Rect.GetFace(opening.Rect.MinU, opening.Rect.MinV).GetCell(side)))
    .Where(cell => Map.Spaces[0].GetOwner(cell) != 0).ToList();

  /// <summary>Build a room.</summary>
  /// <param name="builder">Its builder.</param>
  /// <param name="size">Its size in cells; null for the usual one.</param>
  /// <param name="seed">Seed of the world.</param>
  /// <param name="era">Era of its look; null for any.</param>
  /// <param name="tags">Further tags of the area.</param>
  /// <param name="graph">The graph.</param>
  /// <param name="usesGraph">Whether the room takes the graph's POIs.</param>
  /// <param name="catalog">The catalog; null for home's.</param>
  /// <param name="steps">Steps to run, the root's included; fewer leave the room unfinished.</param>
  /// <param name="wealth">Wealth of its look, only together with an era; null for any.</param>
  /// <returns>The run.</returns>
  public static RoomRun Of(AMapBuilder builder, LilPoint? size = null, long seed = 1, string? era = null, IReadOnlyList<string>? tags = null,
    LilGraph? graph = null, bool? usesGraph = null, ThmCatalog? catalog = null, int steps = MaxSteps, string? wealth = null)
  {
    var defaults = CnfLevelGeneration.Default;
    var config = defaults with
    {
      General = defaults.General with { Seed = seed },
      Map = defaults.Map with { Start = new CnfMapStart { Builder = builder.Name, Size = size, Tags = tags ?? [], UseGraph = usesGraph } },
      Style = era is null ? defaults.Style : HomeLooks.StyleOf(era, wealth),
    };
    var world = new LilWorld { Meta = new LilWorldMeta { Catalog = catalog ?? HomeCatalog.Shared }, Graph = graph ?? new LilGraph() };
    var requests = new CatalogRequestRecorder();
    var generator = new MapGenerator(config, world, builder, name => name == builder.Name ? builder : null, requests.Record);
    for (var step = 0; step < steps && !generator.IsComplete(); step++)
    {
      var result = generator.ExecuteStep();
      if (result.Outcome == EnGenerationOutcome.BuildFailed) return new RoomRun(world, result.Result.Summary(), requests);
      Assert.True(result.Outcome == EnGenerationOutcome.Success, $"Step {step}: {result.Outcome}. {result.Result.Summary()}");
    }
    Assert.True(steps < MaxSteps || generator.IsComplete(), $"The room isn't complete after {MaxSteps} steps.");
    return new RoomRun(world, null, requests);
  }

  /// <summary>Realize the map and assert that it has no issue and no stand-in for a missing asset.</summary>
  /// <param name="what">The room, for messages.</param>
  /// <returns>This run.</returns>
  public RoomRun AssertSound(string what)
  {
    Assert.True(Failure is null, $"{what}: {Failure}");
    var catalog = World.Meta.Catalog!;
    MapRealizer.Realize(new LevelGen.Api.Editor.LevelMapEditor(Map, 1), catalog, CnfLevelGeneration.Default.Style);
    var result = new MapValidator(Map, CnfValidMapOpt.Default with { MaxIssuesPerCode = 0 }, catalog).Validate();
    Assert.True(result.Issues.Count == 0, $"{what}: {string.Join("\n", result.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}");
    Assert.DoesNotContain(Map.Pieces, piece => RealizerMaps.KeyOf(Map, piece) == DebugKeys.Missing);
    return this;
  }

  /// <summary>The asset of an entity; null when its type names none.</summary>
  /// <param name="entity">The entity.</param>
  public ThmAsset? AssetOf(LilEntity entity) => World.Meta.Catalog!.Assets.Assets.GetValueOrDefault(KeyOf(entity));

  /// <summary>Type key of an entity.</summary>
  /// <param name="entity">The entity.</param>
  public string KeyOf(LilEntity entity) => Map.Strings[Map.EntityTypes[entity.Type].Key];

  /// <summary>The furniture whose asset has a tag.</summary>
  /// <param name="role">The tag.</param>
  public IReadOnlyList<LilEntity> With(string role) =>
    Entities.Where(entity => entity.Kind == EnEntityKind.Prop && AssetOf(entity)?.Tags.Contains(role) == true).ToList();

  /// <summary>What stands in the room, for messages.</summary>
  public string Describe() => string.Join("; ", Entities.Where(entity => entity.Kind != EnEntityKind.Reserve)
    .Select(entity => $"{KeyOf(entity)} {entity.Anchor} {entity.Position}"));
}
