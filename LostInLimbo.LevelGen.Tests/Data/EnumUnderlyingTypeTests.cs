using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelGen.Tests.Data;

/// <summary>
/// Guards the rule that every library enum is declared <c>: byte</c>. Byte enums keep grid
/// structs small; the binary world format stores enums as one byte either way.
/// </summary>
public sealed class EnumUnderlyingTypeTests
{
  [Fact]
  public void AllLibraryEnums_UseByteUnderlyingType()
  {
    // Arrange: Every enum of the library assembly, nested and non-public ones included.
    var enums = typeof(LilWorld).Assembly.GetTypes().Where(type => type.IsEnum);

    // Act: Collect enums whose underlying type is not byte.
    var offenders = enums
      .Where(type => Enum.GetUnderlyingType(type) != typeof(byte))
      .Select(type => type.FullName)
      .OrderBy(name => name, StringComparer.Ordinal)
      .ToArray();

    // Assert: No enum breaks the rule.
    Assert.True(offenders.Length == 0, "Enums not declared ': byte': " + string.Join(", ", offenders));
  }
}
