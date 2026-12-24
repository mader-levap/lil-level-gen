using System.Reflection;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Tests <see cref="DeepAssert"/>: differences are found and reported with their path, equal trees
/// pass, and shared mutable references are detected.
/// </summary>
public sealed class DeepAssertTests
{
  #region Sample types

  /// <summary>Sample mutable object.</summary>
  public sealed record Item
  {
    /// <summary>Name.</summary>
    public string Name { get; set; } = "";
    /// <summary>Weight.</summary>
    public float Weight { get; set; }
  }

  /// <summary>Sample immutable object.</summary>
  public sealed record Tag
  {
    /// <summary>Text.</summary>
    public string Text { get; init; } = "";
  }

  /// <summary>Sample root with every walked shape.</summary>
  public sealed record Root
  {
    /// <summary>Scalar.</summary>
    public int Count { get; set; }
    /// <summary>Optional value.</summary>
    public Guid? Owner { get; set; }
    /// <summary>List of objects.</summary>
    public List<Item> Items { get; set; } = [];
    /// <summary>Dictionary of lists.</summary>
    public Dictionary<Guid, List<int>> Map { get; set; } = [];
    /// <summary>Immutable reference.</summary>
    public Tag Tag { get; init; } = new();
  }

  /// <summary>Key used in sample dictionaries.</summary>
  private static readonly Guid Key = new("00000000-0000-0000-0000-000000000001");

  /// <summary>Builds a populated sample tree; every call returns new instances with equal data.</summary>
  private static Root Sample()
  {
    return new Root
    {
      Count = 3,
      Owner = Key,
      Items = [new Item { Name = "a", Weight = 1.5f }, new Item { Name = "b" }],
      Map = new Dictionary<Guid, List<int>> { [Key] = [1, 2] },
      Tag = new Tag { Text = "t" },
    };
  }

  /// <summary>Asserts that <see cref="DeepAssert.Equal"/> fails and that the message names <paramref name="path"/>.</summary>
  private static void AssertDifferenceAt(Root expected, Root actual, string path)
  {
    var exception = Assert.Throws<XunitException>(() => DeepAssert.Equal(expected, actual));
    Assert.Contains($"at {path}:", exception.Message);
  }

  #endregion

  /// <summary>Tests of <see cref="DeepAssert.Equal"/>.</summary>
  public sealed class EqualTests
  {
    [Fact]
    public void Equal_WithEqualTrees_Passes()
    {
      // Act/Assert: Separate instances with the same data are equal.
      DeepAssert.Equal(Sample(), Sample());
    }

    [Fact]
    public void Equal_WithDifferentScalar_ReportsPath()
    {
      // Arrange: Trees differing in one nested scalar.
      var actual = Sample();
      actual.Items[1].Name = "c";

      // Act/Assert: The path names the list element and the property.
      AssertDifferenceAt(Sample(), actual, "$.Items[1].Name");
    }

    [Fact]
    public void Equal_WithDifferentListLength_ReportsCount()
    {
      // Arrange: One element more.
      var actual = Sample();
      actual.Items.Add(new Item());

      // Act/Assert: The count difference is reported.
      AssertDifferenceAt(Sample(), actual, "$.Items.Count");
    }

    [Fact]
    public void Equal_WithDifferentDictionaryValue_ReportsKeyPath()
    {
      // Arrange: A different element in a dictionary value.
      var actual = Sample();
      actual.Map[Key][1] = 9;

      // Act/Assert: The path names the key and the index.
      AssertDifferenceAt(Sample(), actual, $"$.Map[{Key}][1]");
    }

    [Fact]
    public void Equal_WithMissingDictionaryKey_ReportsKey()
    {
      // Arrange: A key removed.
      var actual = Sample();
      actual.Map.Clear();

      // Act/Assert: The missing key is reported.
      AssertDifferenceAt(Sample(), actual, $"$.Map[{Key}]");
    }

    [Fact]
    public void Equal_WithNullAgainstValue_ReportsPath()
    {
      // Arrange: A nullable value cleared.
      var actual = Sample();
      actual.Owner = null;

      // Act/Assert: Null against a value is a difference.
      AssertDifferenceAt(Sample(), actual, "$.Owner");
    }

    [Fact]
    public void Equal_WithNegativeZeroFloat_ReportsDifference()
    {
      // Arrange: 0 against -0, equal for == but not bit for bit.
      var expected = Sample();
      expected.Items[1].Weight = 0f;
      var actual = Sample();
      actual.Items[1].Weight = -0f;

      // Act/Assert: Floats compare exactly.
      AssertDifferenceAt(expected, actual, "$.Items[1].Weight");
    }

    [Fact]
    public void Equal_WithSharedExpectedObject_ComparesEveryPlace()
    {
      // Arrange: One object at two places of the expected tree; the actual tree differs at the second place.
      var item = new Item { Name = "a" };
      var expected = new Root { Items = [item, item] };
      var actual = new Root { Items = [new Item { Name = "a" }, new Item { Name = "b" }] };

      // Act/Assert: The second place is compared too.
      AssertDifferenceAt(expected, actual, "$.Items[1].Name");
    }
  }

  /// <summary>Tests of <see cref="DeepAssert.NoSharedReferences"/>.</summary>
  public sealed class NoSharedReferencesTests
  {
    [Fact]
    public void NoSharedReferences_WithDeepCopy_Passes()
    {
      // Act/Assert: Independently built trees share nothing.
      DeepAssert.NoSharedReferences(Sample(), Sample());
    }

    [Fact]
    public void NoSharedReferences_WithSharedList_ReportsPath()
    {
      // Arrange: A copy reusing the source's dictionary value list.
      var source = Sample();
      var copy = Sample();
      copy.Map[Key] = source.Map[Key];

      // Act/Assert: The shared list is reported with its path.
      var exception = Assert.Throws<XunitException>(() => DeepAssert.NoSharedReferences(source, copy));
      Assert.Contains($"at $.Map[{Key}]:", exception.Message);
    }

    [Fact]
    public void NoSharedReferences_WithSharedMutableObject_ReportsPath()
    {
      // Arrange: A copy reusing one of the source's mutable items.
      var source = Sample();
      var copy = Sample();
      copy.Items[0] = source.Items[0];

      // Act/Assert: The shared item is reported.
      var exception = Assert.Throws<XunitException>(() => DeepAssert.NoSharedReferences(source, copy));
      Assert.Contains("at $.Items[0]:", exception.Message);
    }

    [Fact]
    public void NoSharedReferences_WithSharedImmutableObject_Passes()
    {
      // Arrange: A copy reusing the source's init-only tag.
      var source = Sample();
      var copy = Sample() with { Tag = source.Tag };

      // Act/Assert: Immutable objects may be shared.
      DeepAssert.NoSharedReferences(source, copy);
    }

    [Fact]
    public void NoSharedReferences_WithSharedReadOnlyCollections_Passes()
    {
      // Arrange: Collections nobody can change, unlike a plain array.
      var items = Array.AsReadOnly(new[] { "a" });
      var map = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(new Dictionary<string, int> { ["a"] = 1 });
      string[] array = ["a"];

      // Act/Assert: They may be shared, the array may not.
      DeepAssert.NoSharedReferences(items, items);
      DeepAssert.NoSharedReferences(map, map);
      Assert.Throws<XunitException>(() => DeepAssert.NoSharedReferences(array, array));
    }

    [Fact]
    public void NoSharedReferences_WithRepeatedSourceObject_ChecksEveryCopy()
    {
      // Arrange: A source object used twice; its first copy is deep, its second one reuses the source's collections.
      var root = Sample();
      Root[] source = [root, root];
      Root[] copy = [Sample(), root with { }];

      // Act/Assert: The second copy is checked too.
      var exception = Assert.Throws<XunitException>(() => DeepAssert.NoSharedReferences(source, copy));
      Assert.Contains("at $[1].Items:", exception.Message);
    }
  }

  /// <summary>Tests of the <see cref="LilSpace"/> grid special case.</summary>
  public sealed class SpaceGridTests
  {
    [Fact]
    public void Equal_MissingChunkVersusAllDefaultChunk_Passes()
    {
      // Arrange: One space without chunks, one whose only chunk holds defaults again.
      var empty = new LilSpace { Id = 1 };
      var cleared = new LilSpace { Id = 1 };
      cleared.WriteCell(new LilPoint(3, 3, 0), LilCell.Solid());
      cleared.WriteCell(new LilPoint(3, 3, 0), LilCell.Empty);
      cleared.WriteOwner(new LilPoint(3, 3, 0), 4);
      cleared.WriteOwner(new LilPoint(3, 3, 0), 0);

      // Act/Assert: Equal both ways.
      DeepAssert.Equal(empty, cleared);
      DeepAssert.Equal(cleared, empty);
    }

    [Fact]
    public void Equal_DifferentCell_ReportsChunkAndCell()
    {
      // Arrange: Two spaces differing in one cell of chunk (0,0,1).
      var expected = new LilSpace();
      var actual = new LilSpace();
      expected.WriteCell(new LilPoint(1, 1, 4), LilCell.Solid());

      // Act/Assert: The path names the grid, chunk, cell index and field.
      var exception = Assert.Throws<XunitException>(() => DeepAssert.Equal(expected, actual));
      Assert.Contains("$.Geometry chunk (0,0,1) cell 17.Fill", exception.Message);
    }

    [Fact]
    public void Equal_DifferentFaceOrOwner_IsReported()
    {
      // Arrange: Spaces differing in one face, and spaces differing in one owner.
      var faceSpace = new LilSpace();
      faceSpace.WriteFace(new LilFaceRef(new LilPoint(-1, 0, 0), EnDimension.Y), new LilFace(1, 0, 0, 0));
      var ownerSpace = new LilSpace();
      ownerSpace.WriteOwner(new LilPoint(0, 0, 0), 3);

      // Act/Assert: Both differences are found.
      Assert.Contains("face", Assert.Throws<XunitException>(() => DeepAssert.Equal(faceSpace, new LilSpace())).Message);
      Assert.Contains("$.Owners chunk (0,0,0) owner 0", Assert.Throws<XunitException>(() => DeepAssert.Equal(ownerSpace, new LilSpace())).Message);
    }

    [Fact]
    public void Equal_SameContentAllocatedInDifferentOrder_Passes()
    {
      // Arrange: Two spaces written in opposite orders.
      var first = new LilSpace();
      var second = new LilSpace();
      first.WriteCell(new LilPoint(-20, 0, 0), LilCell.Solid());
      first.WriteCell(new LilPoint(20, 0, 8), LilCell.Solid(2));
      second.WriteCell(new LilPoint(20, 0, 8), LilCell.Solid(2));
      second.WriteCell(new LilPoint(-20, 0, 0), LilCell.Solid());

      // Act/Assert: Same content compares equal.
      DeepAssert.Equal(first, second);
    }

    [Fact]
    public void Equal_DifferentPublicProperty_IsStillReported()
    {
      // Act/Assert: The special case still compares public properties, here Id.
      var exception = Assert.Throws<XunitException>(() => DeepAssert.Equal(new LilSpace { Id = 1 }, new LilSpace { Id = 2 }));
      Assert.Contains("$.Id", exception.Message);
    }

    [Fact]
    public void NoSharedReferences_SameSpaceInstance_IsReported()
    {
      // Arrange: A space and a "copy" that is the same instance.
      var space = new LilSpace();
      space.WriteCell(default, LilCell.Solid());

      // Act/Assert: The shared space is reported; a deep copy passes.
      Assert.Throws<XunitException>(() => DeepAssert.NoSharedReferences(space, space));
      DeepAssert.NoSharedReferences(space, space.DeepCopy());
    }

    [Theory]
    [InlineData("geometry grid", "$.Geometry:")]
    [InlineData("owner grid", "$.Owners:")]
    [InlineData("revisions", "$.ChunkRevisions:")]
    [InlineData("geometry chunk", "$.Geometry chunk (0,0,1):")]
    [InlineData("cells", "$.Geometry chunk (0,0,1):")]
    [InlineData("faces", "$.Geometry chunk (0,0,1):")]
    [InlineData("owner chunk", "$.Owners chunk (0,0,1):")]
    [InlineData("owners", "$.Owners chunk (0,0,1):")]
    public void NoSharedReferences_SharedPartOfASpace_ReportsPath(string part, string path)
    {
      // Arrange: A space with one chunk of each grid, and a deep copy that takes over one part of it.
      var cell = new LilPoint(1, 1, 4);
      var key = ChunkAddressing.ChunkKeyOf(cell);
      var source = new LilSpace();
      source.WriteCell(cell, LilCell.Solid());
      source.WriteOwner(cell, 3);
      var copy = source.DeepCopy();
      switch (part)
      {
        case "geometry grid": Share(source, copy, Backing(nameof(LilSpace.Geometry))); break;
        case "owner grid": Share(source, copy, Backing(nameof(LilSpace.Owners))); break;
        case "revisions": Share(source, copy, Backing(nameof(LilSpace.ChunkRevisions))); break;
        case "geometry chunk": Share(source.Geometry, copy.Geometry, "_chunks"); break;
        case "cells": Share(source.Geometry.GetOrCreate(key), copy.Geometry.GetOrCreate(key), Backing(nameof(LilGeometryChunk.Cells))); break;
        case "faces": Share(source.Geometry.GetOrCreate(key), copy.Geometry.GetOrCreate(key), Backing(nameof(LilGeometryChunk.Faces))); break;
        case "owner chunk": Share(source.Owners, copy.Owners, "_chunks"); break;
        case "owners": Share(source.Owners.GetOrCreate(key), copy.Owners.GetOrCreate(key), Backing(nameof(LilOwnerChunk.Owner))); break;
        default: throw new ArgumentOutOfRangeException(nameof(part), part, "Unknown part.");
      }

      // Act/Assert: The shared part is reported with its path.
      var exception = Assert.Throws<XunitException>(() => DeepAssert.NoSharedReferences(source, copy));
      Assert.Contains($"at {path}", exception.Message);
    }

    /// <summary>Makes a copy use the source's instance of a private field; the library has no way to build such a copy.</summary>
    private static void Share<T>(T source, T copy, string fieldName) where T : class
    {
      var field = typeof(T).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
      Assert.NotNull(field);
      field.SetValue(copy, field.GetValue(source));
    }

    /// <summary>Name of the field behind an auto-property.</summary>
    private static string Backing(string property) => $"<{property}>k__BackingField";
  }
}
