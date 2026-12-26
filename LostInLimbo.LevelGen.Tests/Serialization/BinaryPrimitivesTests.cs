using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Internal.Serialization;
using static LostInLimbo.LevelGen.Internal.Serialization.WorldBinaryFormat;

namespace LostInLimbo.LevelGen.Tests.Serialization;

/// <summary>
/// Tests the shared list helpers of <see cref="BinaryWritePrimitives"/> and <see cref="BinaryReadPrimitives"/>:
/// round trips, and rejection of bad counts, null items and undefined condition types.
/// </summary>
public sealed class BinaryPrimitivesTests
{
  /// <summary>Bytes written by an action.</summary>
  private static byte[] Written(Action<BinaryWriter> write)
  {
    using var stream = new MemoryStream();
    using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) write(writer);
    return stream.ToArray();
  }

  /// <summary>Reads bytes through a reader bounded to all of them, as a section reader is.</summary>
  private static T ReadBack<T>(byte[] data, Func<BinaryReader, T> read)
  {
    using var stream = new MemoryStream(data);
    using var reader = new BinaryReader(new BoundedReadStream(stream, data.Length));
    return read(reader);
  }

  /// <summary>Reads an int list with the generic helper.</summary>
  private static List<int> ReadInts(BinaryReader reader) =>
    BinaryReadPrimitives.ReadList(reader, "value", IntSize, itemReader => itemReader.ReadInt32());

  /// <summary>Round trips of lists.</summary>
  public sealed class RoundTripTests
  {
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 7, -3, 0, int.MaxValue })]
    public void List_RoundTrips_InOrder(int[] values)
    {
      // Arrange: Count, then values.
      var data = Written(writer => BinaryWritePrimitives.WriteList(writer, values, (itemWriter, value) => itemWriter.Write(value)));

      // Act: Read them back.
      var read = ReadBack(data, ReadInts);

      // Assert: Same values, same order, nothing left over.
      Assert.Equal(values, read);
      Assert.Equal(IntSize + values.Length * IntSize, data.Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(16_384)]
    [InlineData(int.MaxValue)]
    public void Read7BitEncodedLength_ReadsWhatBinaryWriterWrites(int value)
    {
      // Arrange: The value as the framework encodes it.
      var data = Written(writer => writer.Write7BitEncodedInt(value));

      // Act/Assert: Read back unchanged, up to the largest int.
      Assert.Equal(value, ReadBack(data, reader => BinaryReadPrimitives.Read7BitEncodedLength(reader, "text")));
    }

    [Theory]
    [InlineData(StringChunkSize)]
    [InlineData(StringChunkSize + 1)]
    [InlineData(2 * StringChunkSize)]
    [InlineData(2 * StringChunkSize + 7)]
    public void BoundedString_AroundChunkSize_RoundTrips(int length)
    {
      // Arrange: A text without a repeating chunk, one byte per character.
      var text = string.Concat(Enumerable.Range(0, length).Select(index => (char)('a' + (index + index / StringChunkSize) % 26)));
      var data = Written(writer => writer.Write(text));

      // Act/Assert: Texts read in one piece or several come back whole.
      Assert.Equal(text, ReadBack(data, reader => BinaryReadPrimitives.ReadBoundedString(reader, "text")));
    }

    [Fact]
    public void ConditionList_RoundTrips()
    {
      // Arrange: Two conditions with different POIs, the higher id first; every byte of an id differs, so none can be swapped unnoticed.
      List<LilCondition> conditions =
      [
        new() { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("f1e2d3c4-b5a6-9788-796a-5b4c3d2e1f10") },
        new() { Type = EnConditionType.ReqSolution, RequiresPoi = new Guid("01234567-89ab-cdef-1032-547698badcfe") },
      ];
      var data = Written(writer => BinaryWritePrimitives.WriteConditionList(writer, conditions, "Test.Conditions"));

      // Act: Read them back.
      var read = ReadBack(data, reader => BinaryReadPrimitives.ReadConditionList(reader, "test condition"));

      // Assert: Types and POIs kept in order; the format is count + (type byte + guid) each.
      Assert.Equal(conditions.Select(item => (item.Type, item.RequiresPoi)), read.Select(item => (item.Type, item.RequiresPoi)));
      Assert.Equal(IntSize + conditions.Count * MinConditionSize, data.Length);
    }
  }

  /// <summary>Rejection of invalid lists.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void ReadList_CountBeyondSection_ThrowsInvalidDataException()
    {
      // Arrange: A count of 3 ints, but only 2 follow.
      var data = Written(writer => { writer.Write(3); writer.Write(1); writer.Write(2); });

      // Act/Assert: The count is rejected before reading items.
      var error = Assert.Throws<InvalidDataException>(() => ReadBack(data, ReadInts));
      Assert.Contains("value count 3", error.Message);
    }

    [Fact]
    public void ReadList_NegativeCount_ThrowsInvalidDataException()
    {
      // Arrange: A negative count.
      var data = Written(writer => writer.Write(-1));

      // Act/Assert: It is rejected.
      var error = Assert.Throws<InvalidDataException>(() => ReadBack(data, ReadInts));
      Assert.Contains("negative", error.Message);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x08 }, "too large")]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x7F }, "too large")]
    [InlineData(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x00 }, "malformed")]
    public void Read7BitEncodedLength_PastIntOrFiveBytes_ThrowsInvalidDataException(byte[] data, string reason)
    {
      // Act: Read a length over int.MaxValue, or one that doesn't end within 5 bytes.
      var error = Assert.Throws<InvalidDataException>(() => ReadBack(data, reader => BinaryReadPrimitives.Read7BitEncodedLength(reader, "text")));

      // Assert: The message names the value and the problem.
      Assert.Contains("text length", error.Message);
      Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void ReadCount_FromUnboundedReader_ThrowsInvalidOperationException()
    {
      // Arrange: A reader over a plain stream, so the bytes left in the section are unknown.
      using var reader = new BinaryReader(new MemoryStream(Written(writer => writer.Write(1))));

      // Act/Assert: A bug in the caller, not bad data.
      Assert.Throws<InvalidOperationException>(() => BinaryReadPrimitives.ReadCount(reader, "value", IntSize));
    }

    [Fact]
    public void WriteConditionList_NullItem_ThrowsArgumentException()
    {
      // Arrange: A list holding a null condition.
      List<LilCondition> conditions = [null!];

      // Act/Assert: The writer names the list's path.
      var error = Assert.Throws<ArgumentException>(() => Written(writer => BinaryWritePrimitives.WriteConditionList(writer, conditions, "Test.Conditions")));
      Assert.Contains("Test.Conditions item", error.Message);
    }

    [Fact]
    public void ReadConditionList_UndefinedType_ThrowsInvalidDataException()
    {
      // Arrange: One condition whose type byte is undefined.
      var data = Written(writer =>
      {
        writer.Write(1);
        writer.Write((byte)99);
        writer.Write(Guid.Empty.ToByteArray());
      });

      // Act/Assert: The type is rejected, named by the list.
      var error = Assert.Throws<InvalidDataException>(() => ReadBack(data, reader => BinaryReadPrimitives.ReadConditionList(reader, "test condition")));
      Assert.Contains("test condition type", error.Message);
    }
  }
}
