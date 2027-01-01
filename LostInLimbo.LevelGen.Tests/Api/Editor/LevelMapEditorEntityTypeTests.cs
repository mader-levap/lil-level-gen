using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>Tests of the entity type table of <see cref="LevelMapEditor"/>: adding, deduplicating, validating and looking up.</summary>
public sealed class LevelMapEditorEntityTypeTests
{
  /// <summary>A standing lamp: 0.4 × 0.4 × 1.7 m body, pivot at the bottom center.</summary>
  private static readonly LilEntityTypeSpec Lamp = new()
  {
    Key = "ent.lamp.standing",
    Box = new(new Vector3(-0.2f, -0.2f, 0f), new Vector3(0.2f, 0.2f, 1.7f)),
    Occupancy = EnOccupancy.Body,
  };

  /// <summary>Adding and deduplicating entries.</summary>
  public sealed class AddTests
  {
    [Fact]
    public void AddEntityType_StoresFieldsAndReturnsNextIndex()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act: Add the lamp.
      var index = editor.AddEntityType(Lamp);

      // Assert: Index 1; key interned, box, occupancy and the default rest faces read back; no inner box given, so it
      // is the box itself; no map collision box.
      Assert.Equal(1, index);
      var expected = new LilEntityType
      {
        Id = 1, Key = editor.Intern(Lamp.Key), Box = Lamp.Box, InnerBox = Lamp.Box,
        Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
      };
      Assert.Equal(expected, editor.Map.EntityTypes[index]);
    }

    [Fact]
    public void AddEntityType_WithInnerBox_StoresIt()
    {
      // Arrange: Editor on a new map; the lamp allowed to clip 0.05 m on each side in plan.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var inner = new LilLocalBox(new Vector3(-0.15f, -0.15f, 0f), new Vector3(0.15f, 0.15f, 1.7f));

      // Act: Add it.
      var index = editor.AddEntityType(Lamp with { InnerBox = inner });

      // Assert: The inner box is stored as given.
      var entry = editor.Map.EntityTypes[index];
      Assert.Equal(inner, entry.InnerBox);
    }

    [Fact]
    public void AddEntityType_SameMapCollisionBox_ButClear_IsAnotherType()
    {
      // Arrange: A lamp with space above it.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var room = new LilMapCollision(Lamp.Box.Min, Lamp.Box.Max + new Vector3(0f, 0f, 0.4f));
      editor.AddEntityType(Lamp with { MapCollisions = [room] });

      // Act/Assert: Solid and clear space differ.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddEntityType(Lamp with { MapCollisions = [room with { Clear = true }] }));
    }

    [Fact]
    public void AddEntityType_WithAMapCollisionBox_StoresACopyOfTheList()
    {
      // Act: Add the lamp with room above it.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var room = new LilMapCollision(Lamp.Box.Min, Lamp.Box.Max + new Vector3(0f, 0f, 0.4f));
      var given = new List<LilMapCollision> { room };
      var index = editor.AddEntityType(Lamp with { MapCollisions = given });
      given.Clear();

      // Assert: Stored as given, whatever happens to the list later; an equal list deduplicates.
      Assert.Equal([room], editor.Map.EntityTypes[index].MapCollisions);
      Assert.Equal(index, editor.AddEntityType(Lamp with { MapCollisions = [room with { }] }));
    }

    [Fact]
    public void AddEntityType_SameEntryTwice_ReturnsSameIndex()
    {
      // Arrange: Editor with the lamp added.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var first = editor.AddEntityType(Lamp);

      // Act: Add an identical spec again.
      var second = editor.AddEntityType(Lamp with { });

      // Assert: Deduplicated.
      Assert.Equal(first, second);
      Assert.Equal(2, editor.Map.EntityTypes.Count);
    }

    /// <summary>Specs under the lamp's key that differ from it in one field: box, occupancy, rest faces, inner box, surfaces or holds.</summary>
    public static TheoryData<LilEntityTypeSpec> ConflictingSpecs => new()
    {
      Lamp with { Box = Lamp.Box with { Max = new Vector3(0.2f, 0.2f, 1.8f) } },
      Lamp with { Box = Lamp.Box with { Max = new Vector3(0.2f, 0.2f, 1.8f) }, InnerBox = Lamp.Box },
      Lamp with { Box = Lamp.Box with { Min = new Vector3(-0.3f, -0.2f, 0f) }, InnerBox = Lamp.Box },
      Lamp with { Box = Lamp.Box with { Min = new Vector3(-0.3f, -0.2f, 0f) } },
      Lamp with { Occupancy = EnOccupancy.Surface | EnOccupancy.Body },
      Lamp with { RestFaces = EnRestFaces.Bottom | EnRestFaces.Top },
      Lamp with { InnerBox = Lamp.Box with { Min = new Vector3(-0.1f, -0.2f, 0f) } },
      Lamp with { MapCollisions = [new(new Vector3(-0.3f, -0.2f, 0f), Lamp.Box.Max)] },
      Lamp with { MapCollisions = [new(Lamp.Box.Min, new Vector3(0.2f, 0.2f, 1.9f))] },
      Lamp with { MapCollisions = [new(Lamp.Box.Min, Lamp.Box.Max)] },
      Lamp with { Surfaces = [new LilEntitySurface(new Vector3(-0.2f, -0.2f, 1.7f), new Vector3(0.2f, 0.2f, 1.7f))] },
      Lamp with { Holds = [new Vector3(0f, 0f, 1f)] },
    };

    [Fact]
    public void AddEntityType_SameSurfacesInNewList_ReturnsSameIndex()
    {
      // Arrange: A lamp with a top surface, added once.
      var top = new LilEntitySurface(new Vector3(-0.2f, -0.2f, 1.7f), new Vector3(0.2f, 0.2f, 1.7f));
      var editor = new LevelMapEditor(new LilMap(), 0);
      var first = editor.AddEntityType(Lamp with { Surfaces = [top], RestFaces = EnRestFaces.None });

      // Act: Add it again with an equal surface in another list.
      var second = editor.AddEntityType(Lamp with { Surfaces = new List<LilEntitySurface> { top }, RestFaces = EnRestFaces.None });

      // Assert: Surfaces compare by value; the stored entry holds them.
      Assert.True(first == second, "Equal surfaces deduplicate.");
      Assert.True(editor.Map.EntityTypes[first].Surfaces.SequenceEqual([top]), "The surface is stored.");
    }

    [Fact]
    public void AddEntityType_SameHoldsInNewList_ReturnsSameIndex()
    {
      // Arrange: A lamp on the wall, without a body, that holds something at a corner of its box.
      var flat = Lamp with { Occupancy = EnOccupancy.Surface, Holds = [Lamp.Box.Max] };
      var editor = new LevelMapEditor(new LilMap(), 0);
      var first = editor.AddEntityType(flat);

      // Act: Add it again with an equal hold in another list.
      var second = editor.AddEntityType(flat with { Holds = new List<Vector3> { Lamp.Box.Max } });

      // Assert: Holds compare by value; the stored entry has them.
      Assert.True(first == second, "Equal holds deduplicate.");
      Assert.Equal([Lamp.Box.Max], editor.Map.EntityTypes[first].Holds);
    }

    [Theory]
    [MemberData(nameof(ConflictingSpecs))]
    public void AddEntityType_SameKeyDifferentFields_ThrowsAndChangesNothing(LilEntityTypeSpec spec)
    {
      // Arrange: Editor with the lamp added.
      var editor = new LevelMapEditor(new LilMap(), 0);
      editor.AddEntityType(Lamp);

      // Act/Assert: Different fields under the same key are a conflict.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.AddEntityType(spec));
    }

    [Fact]
    public void AddEntityType_PastTableMaximum_Throws()
    {
      // Arrange: An entity type table filled to the maximum through the editor.
      var editor = new LevelMapEditor(new LilMap(), 0);
      for (var index = 1; index < LilMap.MaxTableCount; index++) editor.AddEntityType(Lamp with { Key = $"e{index}" });
      Assert.Equal(LilMap.MaxTableCount, editor.Map.EntityTypes.Count);

      // Act/Assert: One more is rejected; an existing key still resolves.
      Assert.Throws<InvalidOperationException>(() => editor.AddEntityType(Lamp with { Key = "one.too.many" }));
      Assert.Equal(LilMap.MaxTableCount, editor.Map.EntityTypes.Count);
      Assert.Equal(LilMap.MaxTableCount - 1, editor.AddEntityType(Lamp with { Key = $"e{LilMap.MaxTableCount - 1}" }));
    }
  }

  /// <summary>Validation of the spec.</summary>
  public sealed class ValidationTests
  {
    /// <summary>Just past the coordinate limits.</summary>
    private const float Beyond = CoordinateLimits.MaxCoordinate + 1f;

    /// <summary>Specs refused for their key, occupancy, inner box, box, rest faces or surfaces (reasons beside most lines).</summary>
    public static TheoryData<LilEntityTypeSpec> InvalidSpecs => new()
    {
      Lamp with { Key = "" },
      Lamp with { Occupancy = (EnOccupancy)0x80 },
      Lamp with { Occupancy = EnOccupancy.Exact },
      Lamp with { Occupancy = EnOccupancy.Exact | EnOccupancy.Body | EnOccupancy.Surface },
      Lamp with { MapCollisions = [new(new Vector3(float.NaN, -0.2f, 0f), Lamp.Box.Max)] },                     // map collision not finite
      Lamp with { MapCollisions = [new(new Vector3(0.2f, -0.2f, 0f), Lamp.Box.Max)] },                          // map collision without width
      Lamp with { MapCollisions = [new(Lamp.Box.Min, new Vector3(0.2f, -0.3f, 1.7f))] },                        // map collision inverted on Y
      Lamp with { MapCollisions = [new(Lamp.Box.Min, new Vector3(0.2f, 0.2f, 0f))] },                           // map collision without height
      Lamp with { MapCollisions = [new(new Vector3(1.3f, -0.2f, 0f), new Vector3(1.4f, 0.2f, 1f))] },           // map collision wholly out of reach
      Lamp with { MapCollisions = [new(new Vector3(-0.2f, -1.3f, 0f), Lamp.Box.Max)] },                         // map collision more than 1 m past the box
      Lamp with { MapCollisions = [new(Lamp.Box.Min, new Vector3(0.2f, 0.2f, 2.8f))] },                         // map collision more than 1 m above the box
      Lamp with { InnerBox = Lamp.Box with { Min = new Vector3(float.NaN, -0.2f, 0f) } },                            // inner not finite
      Lamp with { InnerBox = new(new Vector3(0.1f, -0.2f, 0f), new Vector3(-0.1f, 0.2f, 1.7f)) }, // inner inverted on X
      Lamp with { InnerBox = Lamp.Box with { Min = new Vector3(-0.3f, -0.2f, 0f) } },                                 // inner outside the box on X
      Lamp with { InnerBox = Lamp.Box with { Max = new Vector3(0.2f, 0.2f, 1.8f) } },                                  // inner above the box
      Lamp with { Box = Lamp.Box with { Min = new Vector3(0.3f, -0.2f, 0f) } },                  // inverted on X
      Lamp with { Box = Lamp.Box with { Max = new Vector3(0.2f, 0.2f, -1f) } },                  // inverted on Z
      Lamp with { Box = Lamp.Box with { Min = new Vector3(float.NaN, -0.2f, 0f) } },
      Lamp with { Box = Lamp.Box with { Max = new Vector3(0.2f, float.PositiveInfinity, 1.7f) } },
      Lamp with { Box = Lamp.Box with { Max = new Vector3(Beyond, 0.2f, 1.7f) } },
      Lamp with { Box = Lamp.Box with { Max = new Vector3(100f, 100f, 100f) } },                 // too large
      Lamp with { Box = Lamp.Box with { Min = new Vector3(-0.2f, -0.2f, 1.7f) } },               // body with no height
      Lamp with { Occupancy = EnOccupancy.Surface | EnOccupancy.Body, Box = Lamp.Box with { Max = new Vector3(0.2f, 0.2f, 0f) } },
      Lamp with { Box = null! },                                             // no box (deliberately invalid input)
      Lamp with { MapCollisions = null! },                                   // null list (deliberately invalid input)
      Lamp with { MapCollisions = [null!] },                                 // null entry (deliberately invalid input)
      Lamp with { MapCollisions = [new(Lamp.Box.Min, Lamp.Box.Max), new(Lamp.Box.Min, new Vector3(0.2f, 0.2f, 2.8f), true)] }, // the second is bad
      Lamp with { Surfaces = null! },                                        // null list (deliberately invalid input)
      Lamp with { Holds = null! },                                           // null list (deliberately invalid input)
      Lamp with { Holds = [Vector3.Zero, new Vector3(0f, 0f, 1.8f)] },       // the second is above the box
      Lamp with { Holds = [new Vector3(0f, float.NaN, 0f)] },
      Lamp with { RestFaces = (EnRestFaces)0x40 },                           // undefined rest-face bit
      Lamp with { Surfaces = [Surface(new Vector3(float.NaN, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f))] },          // non-finite
      Lamp with { Surfaces = [Surface(new Vector3(0.1f, -0.2f, 1f), new Vector3(-0.1f, 0.2f, 1f))] },              // min > max on X
      Lamp with { Surfaces = [Surface(new Vector3(-0.2f, -0.2f, 1.2f), new Vector3(0.2f, 0.2f, 1f))] },            // min > max on Z
      Lamp with { Surfaces = [Surface(new Vector3(-0.2f, 0.1f, 1f), new Vector3(0.2f, 0.1f, 1f))] },               // empty area
      Lamp with { Surfaces = [Surface(new Vector3(-0.2f, -0.2f, 1.7f), new Vector3(0.2f, 0.2f, 1.9f))] },          // above the box
      Lamp with { Surfaces = [Surface(new Vector3(-0.3f, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f))] },              // outside on X
      Lamp with { Occupancy = EnOccupancy.None, Surfaces = [Surface(new Vector3(-0.2f, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f))] }, // no Body
      Lamp with { Surfaces = [new(new Vector3(-0.2f, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f), EnRestFaces.None)] },                  // no face
      Lamp with { Surfaces = [new(new Vector3(-0.2f, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f), EnRestFaces.Bottom | EnRestFaces.Top)] }, // two faces
      Lamp with { Surfaces = [new(new Vector3(-0.2f, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f), (EnRestFaces)0x80)] },                 // undefined bit
      Lamp with { Surfaces = [new(new Vector3(0.2f, -0.2f, 1f), new Vector3(0.2f, 0.2f, 1f), EnRestFaces.XMinus)] },                // empty area across X
    };

    /// <summary>A surface from its corners.</summary>
    private static LilEntitySurface Surface(Vector3 min, Vector3 max) => new(min, max);

    [Theory]
    [MemberData(nameof(InvalidSpecs))]
    public void AddEntityType_InvalidSpec_ThrowsArgumentExceptionAndChangesNothing(LilEntityTypeSpec spec)
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act/Assert: Rejected without interning the key or adding an entry.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.AddEntityType(spec));
    }

    [Theory]
    [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
    public void AddEntityType_BrokenKey_ThrowsArgumentExceptionAndChangesNothing(string name)
    {
      // Arrange: Editor on a new map; a key with broken Unicode.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var key = BrokenTexts.Get(name);

      // Act: Try to add it.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddEntityType(Lamp with { Key = key }));

      // Assert: The caller's parameter is named.
      Assert.True(exception.ParamName == "spec", $"{name}: parameter {exception.ParamName}.");
    }

    [Fact]
    public void AddEntityType_NullSpecOrKey_ThrowsArgumentNullException()
    {
      // Arrange: Editor on a new map.
      var editor = new LevelMapEditor(new LilMap(), 0);

      // Act/Assert: Missing spec and missing key are rejected.
      Assert.Throws<ArgumentNullException>(() => editor.AddEntityType(null!));
      Assert.Throws<ArgumentNullException>(() => editor.AddEntityType(Lamp with { Key = null! }));
    }

    [Fact]
    public void AddEntityType_FlatSurfaceAndPointMarker_AreAccepted()
    {
      // Arrange: Editor on a new map; a flat decal and a point marker.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var decal = new LilEntityTypeSpec
      {
        Key = "decal", Box = new(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)), Occupancy = EnOccupancy.Surface,
      };
      var marker = new LilEntityTypeSpec { Key = "marker", Occupancy = EnOccupancy.None };

      // Act: Add both.
      var decalIndex = editor.AddEntityType(decal);
      var markerIndex = editor.AddEntityType(marker);

      // Assert: Both stored.
      Assert.Equal(1, decalIndex);
      Assert.Equal(2, markerIndex);
      Assert.Equal(3, editor.Map.EntityTypes.Count);
    }
  }

  /// <summary>Lookup by key, and the key index after construction on an existing map.</summary>
  public sealed class LookupTests
  {
    [Fact]
    public void TryGetEntityType_FindsAddedAndMissesUnknown()
    {
      // Arrange: Editor with the lamp; a finish whose key is a known string but no entity type.
      var editor = new LevelMapEditor(new LilMap(), 0);
      var lamp = editor.AddEntityType(Lamp);
      editor.AddFinish("shared");

      // Act: Look up the lamp, an unknown key and the finish's key.
      var foundLamp = editor.TryGetEntityType(Lamp.Key, out var lampIndex);
      var foundUnknown = editor.TryGetEntityType("ent.unknown", out var unknownIndex);
      var foundShared = editor.TryGetEntityType("shared", out _);

      // Assert: Only the lamp is found.
      Assert.True(foundLamp, "Lamp key was not found.");
      Assert.Equal(lamp, lampIndex);
      Assert.False(foundUnknown, "Unknown key should not be found.");
      Assert.Equal(0, unknownIndex);
      Assert.False(foundShared, "A finish key should not be found among entity types.");
    }

    [Fact]
    public void NewEditor_OnExistingMap_DeduplicatesAgainstStoredEntries()
    {
      // Arrange: A map filled through a first editor.
      var map = new LilMap();
      var lamp = new LevelMapEditor(map, 0).AddEntityType(Lamp);

      // Act: Add the same entry through a second editor.
      var second = new LevelMapEditor(map, 0);
      var again = second.AddEntityType(Lamp with { });

      // Assert: The stored entry is found and a conflict is still detected.
      Assert.Equal(lamp, again);
      Assert.True(second.TryGetEntityType(Lamp.Key, out var found), "Lamp key was not found after construction.");
      Assert.Equal(lamp, found);
      EditorAssert.Rejected<InvalidOperationException>(map, () => second.AddEntityType(Lamp with { Occupancy = EnOccupancy.Surface }));
    }
  }
}
