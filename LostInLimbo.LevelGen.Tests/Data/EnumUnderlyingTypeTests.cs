using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Data;

/// <summary>
/// Guards the enum width rule: enums stored in map data are declared <c>: byte</c> (keeps grid
/// structs small; the binary world format stores enums as one byte). Other enums may be wider, but
/// only deliberately: each one is listed in <see cref="WiderEnums"/>, so byte stays the default.
/// </summary>
public sealed class EnumUnderlyingTypeTests
{
  /// <summary>Enums allowed a wider underlying type, none of them stored in map data.</summary>
  private static readonly Type[] WiderEnums =
  [
    // Result enum; ushort so map issue codes fit their ranges (200-399, 400-499 reserved).
    typeof(EnIssueCode),
  ];

  [Fact]
  public void AllLibraryEnums_UseByteUnderlyingTypeUnlessListed()
  {
    // Arrange: Every enum of the library assembly, nested and non-public ones included.
    var enums = typeof(LilWorld).Assembly.GetTypes().Where(type => type.IsEnum);

    // Act: Collect unlisted enums whose underlying type is not byte.
    var offenders = enums
      .Where(type => Enum.GetUnderlyingType(type) != typeof(byte) && !WiderEnums.Contains(type))
      .Select(type => type.FullName)
      .OrderBy(name => name, StringComparer.Ordinal)
      .ToArray();

    // Assert: No enum breaks the rule.
    Assert.True(offenders.Length == 0, "Enums not declared ': byte' and not listed as wider: " + string.Join(", ", offenders));
  }

  [Fact]
  public void EnIssueCode_IsUShort()
  {
    // Act/Assert: Wide enough for the map code ranges (up to 499).
    Assert.Equal(typeof(ushort), Enum.GetUnderlyingType(typeof(EnIssueCode)));
  }
}
