using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>
/// Tests the default progress over a whole tree of areas: a tower of storeys, split into flats of different sizes, some of them
/// sealed, and those into rooms that take two steps each.
/// </summary>
public sealed class StepProgressTests
{
  #region Builders

  /// <summary>Layers of a storey.</summary>
  private const int StoreyHeight = 3;

  /// <summary>Every how many flats one is sealed.</summary>
  private const int SealedEvery = 4;

  /// <summary>Splits an area into slices along one axis and hands them on; estimates what they will take from their floor.</summary>
  /// <param name="name">Name of the builder.</param>
  /// <param name="child">Builder of the slices.</param>
  /// <param name="axis">Axis across the slices.</param>
  /// <param name="widths">Widths of the slices, over and over; the last slice may be narrower.</param>
  /// <param name="tuning">Settings, passed in as for real builders.</param>
  /// <param name="isSealing">Whether it seals some of the slices.</param>
  private sealed class SlicingBuilder(string name, string child, EnDimension axis, int[] widths, MapBuilderTuning tuning, bool isSealing = false) : AMapBuilder
  {
    /// <summary>Size of the tower.</summary>
    private static readonly LilPoint Size = new(37, 12, 8 * StoreyHeight);

    /// <inheritdoc/>
    public override string Name => name;

    /// <inheritdoc/>
    public override IReadOnlyList<string> ChildBuilders => [child];

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context)
    {
      var space = context.Editor.AddSpace();
      context.Editor.FillOwners(space, new LilBox(default, Size), context.Editor.AddArea(new LilAreaSpec { SpaceId = space, Builder = Name }));
    }

    /// <inheritdoc/>
    public override int StepsBelow(MapBuildContext context, LilMapArea area)
    {
      // Floor over all storeys; what lies below the flats' own builder is sealed in part.
      var floor = area.Bounds!.Value.Size is var size ? size.X * size.Y * size.Z / StoreyHeight : 0;
      return tuning.StepsFor(child == "room" ? floor : floor * (SealedEvery - 1) / SealedEvery);
    }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area)
    {
      var box = area.Bounds!.Value;
      var (start, end) = (Along(box.Min), Along(box.Max));
      var claims = new List<LilOwnerClaim>();
      for (var index = 0; start < end; index++)
      {
        var width = Math.Min(widths[index % widths.Length], end - start);
        var isSealed = isSealing && index % SealedEvery == 1;
        var id = context.Editor.AddArea(new LilAreaSpec
        {
          SpaceId = area.SpaceId, ParentId = area.Id, Builder = isSealed ? null : child, Role = isSealed ? EnAreaRole.Reserved : EnAreaRole.Normal,
        });
        if (isSealed) context.Editor.FinalizeArea(id);
        claims.Add(new LilOwnerClaim(id, new LilBox(box.Min.Move(axis, start - Along(box.Min)), Sized(box.Size, width))));
        start += width;
      }
      context.Editor.FillChildren(area.Id, claims);
    }

    /// <summary>Coordinate along the axis.</summary>
    private int Along(LilPoint point) => axis switch { EnDimension.X => point.X, EnDimension.Y => point.Y, _ => point.Z };

    /// <summary>A size with another extent along the axis.</summary>
    private LilPoint Sized(LilPoint size, int width) => axis switch
    {
      EnDimension.X => size with { X = width }, EnDimension.Y => size with { Y = width }, _ => size with { Z = width },
    };
  }

  /// <summary>Finishes a room in two steps.</summary>
  private sealed class RoomBuilder : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => "room";

    /// <inheritdoc/>
    public override int AreaSteps(MapBuildContext context, LilMapArea area) => 2;

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context) => throw new InvalidOperationException("A room is no root.");

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area)
    {
      if (area.Stage == 0) context.Editor.AdvanceArea(area.Id);
      else context.Editor.FinalizeArea(area.Id);
    }
  }

  /// <summary>The builders, the root first.</summary>
  private static readonly AMapBuilder[] Builders =
  [
    new SlicingBuilder("tower", "storey", EnDimension.Z, [StoreyHeight], MapBuilderTuning.Default),
    new SlicingBuilder("storey", "flat", EnDimension.X, [4, 7, 5, 9], MapBuilderTuning.Default, isSealing: true),
    new SlicingBuilder("flat", "room", EnDimension.Y, [2, 3, 1], MapBuilderTuning.Default),
    new RoomBuilder(),
  ];

  /// <summary>A generator over a world.</summary>
  private static MapGenerator NewGenerator(LilWorld world) =>
    new(CnfLevelGeneration.Default, world, Builders[0], name => Builders.FirstOrDefault(builder => builder.Name == name));

  #endregion

  [Fact]
  public void Progress_FollowsTheSteps()
  {
    // Act: Build the whole tower.
    var progress = StandaloneRun.Of(Builders[0], Builders[1..], maxSteps: 2000).Progress;

    // Assert: From 0 to 1, over many steps.
    var steps = progress.Count - 1;
    Assert.True(steps > 200, $"Only {steps} steps.");
    Assert.Equal((0f, 1f), (progress[0], progress[^1]));
    Assert.All(progress.SkipLast(1), value => Assert.True(value < 1f, "It is done before the last step."));

    // Assert: Near the share of steps done, and hardly ever falling.
    for (var step = 1; step < progress.Count; step++)
    {
      var share = (float)step / steps;
      Assert.True(MathF.Abs(progress[step] - share) < 0.06f, $"After {step} of {steps} steps: {progress[step]}, not {share}.");
      Assert.True(progress[step] > progress[step - 1] - 0.005f, $"Step {step}: from {progress[step - 1]} back to {progress[step]}.");
    }

    // Assert: What is published, the highest value so far, doesn't stand still for long at a time.
    var (highest, still, longest) = (0f, 0, 0);
    foreach (var value in progress.Skip(1))
    {
      still = value > highest ? 0 : still + 1;
      highest = MathF.Max(highest, value);
      longest = Math.Max(longest, still);
    }
    Assert.True(longest <= steps * 0.05f, $"It stands still for {longest} of {steps} steps.");
  }

  [Theory]
  [InlineData(1)]
  [InlineData(30)]
  [InlineData(151)]
  public void Progress_GoesOnTheSame_AfterSavingAndLoading(int stepsBefore)
  {
    // Arrange: A world built halfway, and a copy that was saved and loaded.
    var world = MapRunHelpers.NewWorld();
    var generator = NewGenerator(world);
    for (var step = 0; step < stepsBefore; step++) generator.ExecuteStep();
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    stream.Position = 0;
    var loaded = LevelGenWorldSerializer.Read(stream);
    var loadedGenerator = NewGenerator(loaded);

    // Act/Assert: The same progress now, and after each step to the end.
    Assert.Equal(generator.EstimateProgress(), loadedGenerator.EstimateProgress());
    for (var step = stepsBefore + 1; !generator.IsComplete(); step++)
    {
      generator.ExecuteStep();
      loadedGenerator.ExecuteStep();
      Assert.True(
        generator.EstimateProgress() == loadedGenerator.EstimateProgress(),
        $"Step {step}: {loadedGenerator.EstimateProgress()}, not {generator.EstimateProgress()}.");
    }
    Assert.True(loadedGenerator.IsComplete(), "The loaded world isn't complete.");
  }

  [Fact]
  public void StandaloneRun_LeavesOnlyKnownBuilders()
  {
    // Act/Assert: Without the builder of the rooms, the run fails at the step that needs it.
    var error = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => StandaloneRun.Of(Builders[0], Builders[1..3], maxSteps: 2000));
    Assert.Contains("no builder is called 'room'", error.Message);
  }
}
