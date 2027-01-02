using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Tests.Api.Map;

/// <summary>Tests <see cref="MaterialWearSets"/>: how a material wears out.</summary>
public sealed class MaterialWearSetsTests
{
  [Fact]
  public void SetOf_IsWhatTheMaterialNames()
  {
    // Arrange: A material with a wear set and one without.
    var worn = new ThmMaterial { Params = new Dictionary<string, string> { [MaterialWearSets.WearParameter] = "cloth" } };

    // Act/Assert: The key as it is written there, or none.
    Assert.Equal("cloth", MaterialWearSets.SetOf(worn));
    Assert.Null(MaterialWearSets.SetOf(new ThmMaterial()));
    Assert.Throws<ArgumentNullException>(() => MaterialWearSets.SetOf(null!));
  }
}
