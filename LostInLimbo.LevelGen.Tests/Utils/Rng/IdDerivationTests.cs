using System.Buffers.Binary;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Tests.Utils.Rng;

/// <summary>
/// Tests <see cref="IdDerivation"/>: determinism, salt sensitivity and identifier validity.
/// </summary>
public sealed class IdDerivationTests
{
  [Fact]
  public void Derive_WithSameInputs_ReturnsSameGuid()
  {
    // Act: Derive twice from identical seed and salt.
    var first = IdDerivation.Derive(42, 0x6E6F6465);
    var second = IdDerivation.Derive(42, 0x6E6F6465);

    // Assert: The same inputs always produce the same identifier.
    Assert.Equal(first, second);
  }

  [Fact]
  public void Derive_WithDifferentSalt_ReturnsDifferentGuid()
  {
    // Act: Derive with the same seed but different role salts.
    var first = IdDerivation.Derive(42, 1);
    var second = IdDerivation.Derive(42, 2);

    // Assert: Salts select independent identifiers.
    Assert.NotEqual(first, second);
  }

  [Fact]
  public void Derive_WithDifferentSeed_ReturnsDifferentGuid()
  {
    // Act: Derive with the same salt but different seeds.
    var first = IdDerivation.Derive(1, 42);
    var second = IdDerivation.Derive(2, 42);

    // Assert: Seeds select independent identifiers.
    Assert.NotEqual(first, second);
  }

  [Theory]
  [InlineData(0, 0)]
  [InlineData(0, 1)]
  [InlineData(1, 0)]
  [InlineData(-1, -1)]
  public void Derive_NeverReturnsGuidEmpty(long seed, long salt)
  {
    // Act: Derive an identifier for edge-case inputs, including all-zero.
    var derived = IdDerivation.Derive(seed, salt);

    // Assert: The identifier is always usable.
    Assert.NotEqual(Guid.Empty, derived);
  }

  [Fact]
  public void Derive_FillsBytesFromBothMixes_InLittleEndianOrder()
  {
    // Arrange: The two mixes the identifier is made of.
    var first = SeedDerivation.Derive(42, 0x6E6F6465);
    var second = SeedDerivation.Mix(first);

    // Act: Derive the identifier.
    var bytes = IdDerivation.Derive(42, 0x6E6F6465).ToByteArray();

    // Assert: All 128 bits are used, lowest byte first on every platform.
    Assert.Equal(first, BinaryPrimitives.ReadInt64LittleEndian(bytes));
    Assert.Equal(second, BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(8)));
  }

  /// <summary>The nested overload with a sub-channel.</summary>
  public sealed class SubChannelTests
  {
    [Theory]
    [InlineData(0L, 0L, 0L)]
    [InlineData(42L, 0x6E6F6465L, 7L)]
    [InlineData(-1L, 0x65646765L, -5L)]
    [InlineData(long.MaxValue, long.MinValue, 1L << 40)]
    public void Derive_WithSubChannel_EqualsTwoStepDerivation(long seed, long salt, long subChannel)
    {
      // Act: The overload and the equivalent two-step form.
      var nested = IdDerivation.Derive(seed, salt, subChannel);
      var twoStep = IdDerivation.Derive(SeedDerivation.Derive(seed, salt, subChannel), salt);

      // Assert: Bit-identical identifiers.
      Assert.Equal(twoStep, nested);
    }

    [Fact]
    public void Derive_WithSubChannel_DiffersPerSubChannelAndSalt()
    {
      // Arrange: Neighboring sub-channels under two salts.
      const long Seed = 1234;
      var ids = new HashSet<Guid>();

      // Act: Derive 100 items for each salt.
      for (var subChannel = 0; subChannel < 100; subChannel++)
      {
        ids.Add(IdDerivation.Derive(Seed, 1, subChannel));
        ids.Add(IdDerivation.Derive(Seed, 2, subChannel));
      }

      // Assert: All 200 identifiers are distinct and none is empty.
      Assert.Equal(200, ids.Count);
      Assert.DoesNotContain(Guid.Empty, ids);
    }
  }
}
