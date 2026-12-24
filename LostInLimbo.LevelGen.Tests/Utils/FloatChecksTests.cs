using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils;

namespace LostInLimbo.LevelGen.Tests.Utils;

/// <summary>Tests <see cref="FloatChecks"/>: every component counts, and NaN and both infinities fail.</summary>
public sealed class FloatChecksTests
{
  /// <summary>Non-finite values, crossed with each component index by the theories.</summary>
  public static TheoryData<float, int> NonFinite(int componentCount)
  {
    var data = new TheoryData<float, int>();
    foreach (var value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
      for (var component = 0; component < componentCount; component++)
        data.Add(value, component);
    return data;
  }

  /// <summary>Four finite components with one replaced.</summary>
  private static float[] With(int component, float value)
  {
    var components = new[] { 1f, -2f, 0f, 3.5f };
    components[component] = value;
    return components;
  }

  [Fact]
  public void IsFinite_FiniteValues_AreTrue()
  {
    // Act/Assert: Ordinary values of each kind pass.
    Assert.True(FloatChecks.IsFinite(new Vector3(1f, -2f, 0f)), "Finite vector was rejected.");
    Assert.True(FloatChecks.IsFinite(new Quaternion(0f, 0f, 0f, 1f)), "Finite quaternion was rejected.");
    Assert.True(FloatChecks.IsFinite(new LilInset(0.1f, 0.2f, 0.3f, 0.4f)), "Finite inset was rejected.");
  }

  [Theory]
  [MemberData(nameof(NonFinite), 3)]
  public void IsFinite_VectorWithNonFiniteComponent_IsFalse(float value, int component)
  {
    // Arrange: A vector with one bad component.
    var components = With(component, value);

    // Act/Assert: It fails.
    Assert.False(FloatChecks.IsFinite(new Vector3(components[0], components[1], components[2])),
      $"Vector ({string.Join(", ", components)}) should not be finite.");
  }

  [Theory]
  [MemberData(nameof(NonFinite), 4)]
  public void IsFinite_QuaternionWithNonFiniteComponent_IsFalse(float value, int component)
  {
    // Arrange: A quaternion with one bad component.
    var components = With(component, value);

    // Act/Assert: It fails.
    Assert.False(FloatChecks.IsFinite(new Quaternion(components[0], components[1], components[2], components[3])),
      $"Quaternion ({string.Join(", ", components)}) should not be finite.");
  }

  [Theory]
  [MemberData(nameof(NonFinite), 4)]
  public void IsFinite_InsetWithNonFiniteMargin_IsFalse(float value, int component)
  {
    // Arrange: An inset with one bad margin.
    var components = With(component, value);

    // Act/Assert: It fails.
    Assert.False(FloatChecks.IsFinite(new LilInset(components[0], components[1], components[2], components[3])),
      $"Inset ({string.Join(", ", components)}) should not be finite.");
  }
}
