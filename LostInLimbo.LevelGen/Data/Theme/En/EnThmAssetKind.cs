using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>What a <see cref="ThmAsset"/> is used for; decides which of its fields apply.</summary>
public enum EnThmAssetKind : byte
{
  /// <summary>Not set; never valid.</summary>
  None = 0,
  /// <summary>A thing placed in the map: furniture, a prop, a marker. Its key is the key of an entity type.</summary>
  Entity = 1,
  /// <summary>A two-sided panel: covers a face's whole thickness, with one material per side.</summary>
  Panel = 2,
  /// <summary>A panel for one side of a face, standing on that side's surface; also fill panels and solid surfaces.</summary>
  HalfPanel = 3,
  /// <summary>A door, window or other opening: its own model, usually the frame, plus <see cref="ThmAsset.Components"/>.</summary>
  Opening = 4,
  /// <summary>A further piece of an opening: a back face, a lining, a sill, a leaf. Never chosen on its own.</summary>
  OpeningPart = 5,
  /// <summary>Fills the notch where walls and slabs meet.</summary>
  Filler = 6,
  /// <summary>A trim piece where the look changes along a surface, or a door's threshold.</summary>
  Seam = 7,
  /// <summary>Stairs, a ramp, a ladder or a rope.</summary>
  Feature = 8,
  /// <summary>Look-only things that belong to an opening: curtains, blinds, shutters, number plates.</summary>
  Dressing = 9,
  /// <summary>A part of an entity that moves, such as a door or drawer (<see cref="ThmAsset.MovingParts"/>). Never chosen on its own.</summary>
  EntityPart = 10,
}
