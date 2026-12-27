using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Tests <see cref="CatalogRequestRecorder"/>.</summary>
public sealed class CatalogRequestRecorderTests
{
  [Fact]
  public void AssertOnly_AcceptsIntendedGaps_AndNamesTheOthers()
  {
    // Arrange: A tiled wall finish was asked for twice, and a bidet, and neither found.
    var recorder = new CatalogRequestRecorder();
    foreach (var _ in new[] { 1, 2 }) recorder.Record(new ThmQuery { Require = ["t.tile", "f.wall"] }, true);
    recorder.Record(new ThmQuery { Kind = EnThmAssetKind.Entity, Require = ["t.bidet"], Exclude = ["w.worn"] }, false);

    // Act/Assert: Each gap once, by what it needed; one that isn't expected fails, with its query.
    Assert.Equal(["Entity t.bidet", "Material f.wall t.tile"], recorder.Gaps);
    recorder.AssertOnly("Material f.wall t.tile", "Entity t.bidet", "Entity t.piano");
    var error = Assert.ThrowsAny<XunitException>(() => recorder.AssertOnly("Material f.wall t.tile"));
    Assert.Contains("Entity t.bidet", error.Message);
    Assert.Contains("w.worn", error.Message);
    Assert.DoesNotContain("t.tile", error.Message);
  }

  [Fact]
  public void AssertOnly_WithoutGaps_Passes()
  {
    // Act/Assert: Nothing recorded.
    new CatalogRequestRecorder().AssertOnly();
  }
}
