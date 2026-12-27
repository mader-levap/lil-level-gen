using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="LargeRoomPlan"/>.</summary>
public sealed class LargeRoomPlanTests
{
  /// <summary>Seeds of tests that count shares.</summary>
  private const int Seeds = 4000;

  /// <summary>The tuning of real levels.</summary>
  private static readonly LargeRoomTuning Tuning = new();

  [Theory]
  [InlineData(2, 3, 12, 29)]
  [InlineData(4, 4, 32, 79)]
  [InlineData(1, 2, 4, 25)]
  public void Of_KnowsLargeAndHugeRooms(int usualX, int usualY, int ordinary, int notHuge)
  {
    // Act: Plans at both limits.
    LargeRoomPlan? Plan(int cells) => LargeRoomPlan.Of(cells, new LilPoint(usualX, usualY, 3), 1, Tuning);

    // Assert: No plan, then several sets anywhere, then a huge room.
    Assert.Null(Plan(ordinary));
    foreach (var cells in new[] { ordinary + 1, notHuge })
      Assert.True(Plan(cells) is { Style: EnLargeRoomStyle.Loose, IsHuge: false, IsFilled: true }, $"{cells} cells: {Plan(cells)}.");
    Assert.True(Plan(notHuge + 1) is { IsHuge: true }, $"{notHuge + 1} cells: {Plan(notHuge + 1)}.");
  }

  [Theory]
  [InlineData(13, 2)]
  [InlineData(17, 2)]
  [InlineData(18, 3)]
  [InlineData(24, 4)]
  [InlineData(29, 4)]
  [InlineData(100, 4)]
  public void LooseSets_AreOnePerUsualFloor_UpToTheMost(int cells, int sets) =>
    Assert.Equal(sets, LargeRoomPlan.Of(cells, new LilPoint(2, 3, 3), 1, Tuning)!.LooseSets(cells, Tuning)); // Act/Assert

  [Fact]
  public void Of_ARoomThatIsNotHuge_HasDividersAsOftenAsAFilledOne()
  {
    // Act: Many plans.
    var share = Enumerable.Range(0, Seeds).Count(seed => LargeRoomPlan.Of(20, new LilPoint(2, 3, 3), seed, Tuning)!.HasDividers) / (double)Seeds;

    // Assert: Near the chance.
    Assert.Equal(0.6, share, 0.03);
  }

  [Fact]
  public void Of_ARoomWithoutAUsualSize_IsNeverLarge() => Assert.Null(LargeRoomPlan.Of(100_000, null, 1, Tuning)); // Act/Assert

  [Fact]
  public void Of_DrawsEveryOutcomeAsOftenAsAsked()
  {
    // Act: Many plans.
    var plans = Enumerable.Range(0, Seeds).Select(seed => LargeRoomPlan.Of(100, new LilPoint(2, 3, 3), seed, Tuning)!).ToList();
    double Share(Func<LargeRoomPlan, bool> isIt, Func<LargeRoomPlan, bool>? among = null)
    {
      var all = plans.Where(among ?? (_ => true)).ToList();
      return all.Count(isIt) / (double)all.Count;
    }

    // Assert: Near the weights and chances.
    Assert.Equal(0.6, Share(plan => plan.IsFilled), 0.03);
    Assert.Equal(0.2, Share(plan => plan.Style == EnLargeRoomStyle.Spread), 0.03);
    Assert.Equal(0.2, Share(plan => plan.Style == EnLargeRoomStyle.Bunched), 0.03);
    foreach (var style in new[] { EnLargeRoomStyle.Copies, EnLargeRoomStyle.Varied, EnLargeRoomStyle.Rows })
      Assert.Equal(0.2, Share(plan => plan.Style == style), 0.03);
    Assert.Equal(0.6, Share(plan => plan.HasDividers, plan => plan.IsFilled), 0.04);
    Assert.Equal(0.25, Share(plan => plan.HasDividers, plan => !plan.IsFilled), 0.04);
    Assert.Equal(0.5, Share(plan => plan.IsTurned), 0.04);
  }

  [Fact]
  public void Of_AWeightOfZero_IsNeverDrawn()
  {
    // Act/Assert: Only one outcome left.
    var only = Tuning with { SpreadWeight = 0, BunchedWeight = 0, CopiesWeight = 0, VariedWeight = 0 };
    for (var seed = 0; seed < 200; seed++) Assert.Equal(EnLargeRoomStyle.Rows, LargeRoomPlan.Of(100, new LilPoint(2, 3, 3), seed, only)!.Style);
  }

  [Fact]
  public void Of_WithTheSameSeed_IsTheSame_AndItsPartsDiffer()
  {
    // Act: Twice the same plan.
    var (first, second) = (LargeRoomPlan.Of(100, new LilPoint(2, 3, 3), 7, Tuning)!, LargeRoomPlan.Of(100, new LilPoint(2, 3, 3), 7, Tuning)!);

    // Assert: Equal plans with equal sequences, another for each part.
    Assert.Equal(first, second);
    Assert.Equal(first.RandomFor(1).NextULong(), second.RandomFor(1).NextULong());
    Assert.NotEqual(first.RandomFor(1).NextULong(), first.RandomFor(2).NextULong());
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: No tuning.
    Assert.Throws<ArgumentNullException>(() => LargeRoomPlan.Of(100, null, 1, null!));
    Assert.Throws<ArgumentNullException>(() => LargeRoomPlan.Of(100, new LilPoint(2, 3, 3), 1, Tuning)!.LooseSets(100, null!));
  }
}
