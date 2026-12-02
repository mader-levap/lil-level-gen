using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Tests.Serialization;

/// <summary>Tests <see cref="EnumBytes{T}"/> and its typed entry points <see cref="EnumBytes"/>.</summary>
public sealed class EnumBytesTests
{
  [Fact]
  public void IsDefined_TypedValue_MatchesDefinedMembers()
  {
    // Act/Assert: Every member is defined; a value outside the members is not.
    foreach (var kind in Enum.GetValues<EnBoundaryKind>())
      Assert.True(EnumBytes.IsDefined(kind), $"{kind} should be defined.");
    Assert.False(EnumBytes.IsDefined((EnBoundaryKind)99), "Value 99 should not be defined.");
  }

  [Fact]
  public void IsDefined_TypedAndRawByte_Agree()
  {
    // Act/Assert: For every byte, the typed check matches the raw-byte table.
    for (var value = 0; value <= byte.MaxValue; value++)
      Assert.Equal(EnumBytes<EnMount>.IsDefined((byte)value), EnumBytes.IsDefined((EnMount)value));
  }

  [Theory]
  [InlineData(EnBoundaryFlags.None, true)]
  [InlineData(EnBoundaryFlags.BlocksMovement, true)]
  [InlineData(EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, true)]
  [InlineData((EnBoundaryFlags)8, false)]
  [InlineData((EnBoundaryFlags)(1 | 128), false)]
  public void HasOnlyDefinedBits_TypedFlags(EnBoundaryFlags flags, bool expected)
  {
    // Act/Assert: Any combination of defined flags passes; an undefined bit fails.
    Assert.Equal(expected, EnumBytes.HasOnlyDefinedBits(flags));
  }
}
