using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Support.DebugCatalog;

/// <summary>Doors, windows and their dressings in the debug catalog.</summary>
internal static class DebugOpenings
{
  /// <summary>Width of the door's frame at its sides and top, meters; it has none at the bottom.</summary>
  public const float DoorFrameWidth = 0.1f;

  /// <summary>
  /// Clear height of the door, meters: with its frame it fills two cells above a floor
  /// <see cref="DebugStructure.SlabThickness"/> thick and its threshold. No slab may reach in from above.
  /// </summary>
  public const float DoorClearHeight = 1.785f;

  /// <summary>Clear width of the door, meters: with its frame it fills one cell.</summary>
  public const float DoorClearWidth = 1f - 2 * DoorFrameWidth;

  /// <summary>Width of a window's frame on every side, meters.</summary>
  public const float WindowFrameWidth = 0.05f;

  /// <summary>Clear size of a window, meters: with its frame it fills one cell. Joined ones are wider, see <see cref="JoinedWindow"/>.</summary>
  public const float WindowClearSize = 1f - 2 * WindowFrameWidth;

  /// <summary>
  /// Clear width of the narrow window, meters: with its frame it fills a cell that half a wall
  /// <see cref="DebugStructure.ThickWallThickness"/> thick reaches into.
  /// </summary>
  public const float NarrowWindowClearWidth = WindowClearSize - DebugStructure.ThickWallThickness / 2;

  /// <summary>How far frames stand out of their wall on each side, meters.</summary>
  public const float FrameProtrusion = 0.02f;

  /// <summary>Depth of each face of the door, meters: it only lies on the wall.</summary>
  private const float DoorFaceDepth = FrameProtrusion;

  /// <summary>Depth of the door's leaf, meters.</summary>
  private const float DoorLeafDepth = 0.04f;

  /// <summary>How far the front of the door's leaf lies behind the front of its frame, meters.</summary>
  private const float DoorLeafSetback = 0.015f;

  /// <summary>How far the door's leaf opens, degrees: at a right angle, because a wall may stand right beside the door.</summary>
  private const float DoorOpenAngle = 90f;

  /// <summary>Depth of a window's frame, meters: thinner than the thinnest wall, so the reveal shows.</summary>
  private const float WindowDepth = 0.07f;

  /// <summary>How far a curtain or a lock stands out of the wall's surface, meters: further than the frames.</summary>
  public const float DressingDepth = 0.04f;

  /// <summary>Width and height of the lock, meters.</summary>
  private const float LockSize = 0.1f;

  /// <summary>How deep the space on each side of a door is kept clear, meters.</summary>
  private const float DoorClearance = 0.9f;

  /// <summary>Every opening, opening part and dressing.</summary>
  /// <returns>The assets by key.</returns>
  public static IEnumerable<KeyValuePair<string, ThmAsset>> Assets()
  {
    yield return new(DebugKeys.Door, Door());
    yield return new(DebugKeys.DoorBack, Part(DoorFaceDepth, EnThmAxes.None));
    yield return new(DebugKeys.DoorLining, Part(null, EnThmAxes.Y));
    yield return new(DebugKeys.DoorLeaf, DoorLeaf());

    var window = Window(WindowClearSize);
    yield return new(DebugKeys.Window, window with
    {
      Parts = new ThmOpeningParts { Left = DebugKeys.WindowLeft, Middle = DebugKeys.WindowMiddle, Right = DebugKeys.WindowRight },
    });
    yield return new(DebugKeys.WindowLeft, JoinedWindow(isJoinedLeft: false, isJoinedRight: true));
    yield return new(DebugKeys.WindowMiddle, JoinedWindow(isJoinedLeft: true, isJoinedRight: true));
    yield return new(DebugKeys.WindowRight, JoinedWindow(isJoinedLeft: true, isJoinedRight: false));
    yield return new(DebugKeys.NarrowWindow, Window(NarrowWindowClearWidth));

    yield return new(DebugKeys.Curtain, new ThmAsset
    {
      Kind = EnThmAssetKind.Dressing, Tags = [DebugKeys.OriginTag], Stretch = EnThmAxes.X | EnThmAxes.Z,
      Box = new(Vector3.Zero, new Vector3(1f, DressingDepth, 1f)),
      Fits = new ThmFits { Dresses = [EnOpeningKind.Window] }, MaterialSlots = DebugMaterials.Fixed(DebugMaterials.Curtain),
    });
    yield return new(DebugKeys.Lock, new ThmAsset
    {
      Kind = EnThmAssetKind.Dressing, Tags = [DebugKeys.OriginTag], Anchor = new Vector2(0.5f, 0.5f),
      Box = new(new Vector3(-LockSize / 2, 0f, -LockSize / 2), new Vector3(LockSize / 2, DressingDepth, LockSize / 2)),
      Fits = new ThmFits { Dresses = [EnOpeningKind.Doorway, EnOpeningKind.Hatch] }, MaterialSlots = DebugMaterials.Fixed(DebugMaterials.Lock),
    });
  }

  /// <summary>The door: a face on each side of the wall, a lining between them and a leaf.</summary>
  private static ThmAsset Door() => new()
  {
    Kind = EnThmAssetKind.Opening, Tags = [DebugKeys.OriginTag], Fits = InWalls(EnOpeningKind.Doorway),
    Clear = new ThmClear(DoorClearWidth, DoorClearHeight), Frame = new LilInset(DoorFrameWidth, 0f, DoorFrameWidth, DoorFrameWidth),
    FrameProtrusion = FrameProtrusion, Depth = DoorFaceDepth, Place = EnOpeningPlace.Front,
    OpeningClearance = new ThmOpeningClearance { Front = DoorClearance, Back = DoorClearance },
    Components =
    [
      new ThmOpeningComponent { Asset = DebugKeys.DoorBack, Place = EnOpeningPlace.Back },
      new ThmOpeningComponent
      {
        Asset = DebugKeys.DoorLining, Place = EnOpeningPlace.Through, Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV,
      },
      new ThmOpeningComponent
      {
        Asset = DebugKeys.DoorLeaf, Place = EnOpeningPlace.Front, Anchor = Vector2.Zero, Moves = true,
        Hinge = new ThmHinge { Offset = new Vector3(0f, FrameProtrusion, 0f), OpenAngle = DoorOpenAngle },
      },
    ],
    MaterialSlots = DebugMaterials.Fixed(DebugMaterials.DoorFrame),
  };

  /// <summary>
  /// The door's leaf: it fills the clear area, a little behind the front of the frame. Its pivot is the lower corner at the hinges,
  /// on the front of the frame, so that it turns without cutting into it.
  /// </summary>
  private static ThmAsset DoorLeaf()
  {
    return Part(DoorLeafDepth, EnThmAxes.None) with
    {
      Box = new(new Vector3(0f, -DoorLeafSetback - DoorLeafDepth, 0f), new Vector3(DoorClearWidth, -DoorLeafSetback, DoorClearHeight)),
    };
  }

  /// <summary>A further piece of the door.</summary>
  private static ThmAsset Part(float? depth, EnThmAxes stretch) => new()
  {
    Kind = EnThmAssetKind.OpeningPart, Tags = [DebugKeys.OriginTag], Depth = depth, Stretch = stretch,
    MaterialSlots = DebugMaterials.Fixed(DebugMaterials.DoorFrame),
  };

  /// <summary>A window of a clear width.</summary>
  private static ThmAsset Window(float clearWidth) => new()
  {
    Kind = EnThmAssetKind.Opening, Tags = [DebugKeys.OriginTag], Fits = InWalls(EnOpeningKind.Window),
    Clear = new ThmClear(clearWidth, WindowClearSize), Frame = new LilInset(WindowFrameWidth, WindowFrameWidth, WindowFrameWidth, WindowFrameWidth),
    FrameProtrusion = FrameProtrusion, Depth = WindowDepth, Place = EnOpeningPlace.Middle,
    MaterialSlots = [DebugMaterials.FixedSlot("frame", DebugMaterials.WindowFrame), DebugMaterials.FixedSlot("glass", DebugMaterials.Glass)],
  };

  /// <summary>
  /// A part of a row of joined windows. It has no frame on a joined side, and its glass reaches the joint, so that the row looks like
  /// one wide window.
  /// </summary>
  private static ThmAsset JoinedWindow(bool isJoinedLeft, bool isJoinedRight)
  {
    var (left, right) = (isJoinedLeft ? 0f : WindowFrameWidth, isJoinedRight ? 0f : WindowFrameWidth);
    return Window(1f - left - right) with { Frame = new LilInset(left, WindowFrameWidth, right, WindowFrameWidth) };
  }

  /// <summary>Fits one kind of opening in walls.</summary>
  private static ThmFits InWalls(EnOpeningKind kind) => new()
  {
    Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [kind] = [EnBoundaryKind.Wall] },
  };
}
