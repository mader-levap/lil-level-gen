using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Support.DebugCatalog;

/// <summary>Materials of the debug catalog: plain colors, for the finishes of surfaces and for the models of things.</summary>
internal static class DebugMaterials
{
  /// <summary>Name of the one parameter, a color as <c>#RRGGBB</c>.</summary>
  public const string ColorParam = "color";

  /// <summary>Name of the material slot of a model with one color.</summary>
  private const string BodySlot = "body";

  /// <summary>Door frames and leaves.</summary>
  public const string DoorFrame = "debug.mat.door";

  /// <summary>Thresholds.</summary>
  public const string Threshold = "debug.mat.threshold";

  /// <summary>Window frames.</summary>
  public const string WindowFrame = "debug.mat.window";

  /// <summary>Window panes.</summary>
  public const string Glass = "debug.mat.glass";

  /// <summary>Curtains.</summary>
  public const string Curtain = "debug.mat.curtain";

  /// <summary>The lock.</summary>
  public const string Lock = "debug.mat.lock";

  /// <summary>Stairs.</summary>
  public const string Stairs = "debug.mat.stairs";

  /// <summary>Ladder.</summary>
  public const string Ladder = "debug.mat.ladder";

  /// <summary>Player spawn.</summary>
  public const string Spawn = "debug.mat.spawn";

  /// <summary>Lamps.</summary>
  public const string Lamp = "debug.mat.lamp";

  /// <summary>Chair.</summary>
  public const string Chair = "debug.mat.chair";

  /// <summary>Table.</summary>
  public const string Table = "debug.mat.table";

  /// <summary>Wardrobe.</summary>
  public const string Wardrobe = "debug.mat.wardrobe";

  /// <summary>Bookcase.</summary>
  public const string Bookcase = "debug.mat.bookcase";

  /// <summary>Book.</summary>
  public const string Book = "debug.mat.book";

  /// <summary>Vase.</summary>
  public const string Vase = "debug.mat.vase";

  /// <summary>Carpet.</summary>
  public const string Carpet = "debug.mat.carpet";

  /// <summary>Wall clock.</summary>
  public const string WallClock = "debug.mat.wallclock";

  /// <summary>Painting.</summary>
  public const string Painting = "debug.mat.painting";

  /// <summary>Small picture.</summary>
  public const string Picture = "debug.mat.picture";

  /// <summary>Every material by key.</summary>
  /// <returns>The materials.</returns>
  public static IReadOnlyDictionary<string, ThmMaterial> All() => new Dictionary<string, ThmMaterial>
  {
    [DebugKeys.Wallpaper] = Of("#CDBE96"),
    [DebugKeys.Ceiling] = Of("#EBEBE6"),
    [DebugKeys.WoodFloor] = Of("#966941"),
    [DebugKeys.Roof] = Of("#8C3C2D"),
    [DebugKeys.Facade] = Of("#AAA091"),
    [DebugKeys.Fundament] = Of("#3F8F7F"),
    [DebugKeys.RailingFinish] = Of("#6E7887"),
    [DebugKeys.MassFinish] = Of("#808080"),
    [DoorFrame] = Of("#5A3C23"),
    [Threshold] = Of("#7D5A3A"),
    [WindowFrame] = Of("#C8C8C8"),
    [Glass] = Of("#A0C8EB"),
    [Curtain] = Of("#B45A5A"),
    [Lock] = Of("#FFC800"),
    [Stairs] = Of("#969696"),
    [Ladder] = Of("#6E7887"),
    [Spawn] = Of("#3CDC3C"),
    [Lamp] = Of("#FFD278"),
    [Chair] = Of("#F08C28"),
    [Table] = Of("#966437"),
    [Wardrobe] = Of("#50321C"),
    [Bookcase] = Of("#DCC8A0"),
    [Book] = Of("#00968C"),
    [Vase] = Of("#B4A0E6"),
    [Carpet] = Of("#8C141E"),
    [WallClock] = Of("#F0F0F0"),
    [Painting] = Of("#325AC8"),
    [Picture] = Of("#7828A0"),
  };

  /// <summary>The slots of a model that has one material.</summary>
  /// <param name="material">Key of the material.</param>
  /// <returns>One fixed slot.</returns>
  public static IReadOnlyList<ThmMaterialSlot> Fixed(string material) => [FixedSlot(BodySlot, material)];

  /// <summary>A slot that always has the same material.</summary>
  /// <param name="slot">Name of the slot.</param>
  /// <param name="material">Key of the material.</param>
  /// <returns>The slot.</returns>
  public static ThmMaterialSlot FixedSlot(string slot, string material) => new() { Slot = slot, From = EnThmMaterialSource.Fixed, Material = material };

  /// <summary>Slots that take the piece's materials.</summary>
  /// <param name="names">Names of the slots, in the order of the piece's materials.</param>
  /// <returns>One slot per name.</returns>
  public static IReadOnlyList<ThmMaterialSlot> FromPiece(params string[] names)
  {
    var slots = new ThmMaterialSlot[names.Length];
    for (var index = 0; index < names.Length; index++) slots[index] = new ThmMaterialSlot { Slot = names[index], From = EnThmMaterialSource.Piece, Index = index };
    return slots;
  }

  /// <summary>A plain color.</summary>
  private static ThmMaterial Of(string color) => new()
  {
    Tags = [DebugKeys.OriginTag], Params = new Dictionary<string, string> { [ColorParam] = color },
  };
}
