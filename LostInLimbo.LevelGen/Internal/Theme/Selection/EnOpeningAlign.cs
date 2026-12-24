namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>Where an opening asset stands along one axis of its slot, between the slot's margins.</summary>
internal enum EnOpeningAlign : byte
{
  /// <summary>Centered.</summary>
  Middle = 0,

  /// <summary>Against the minimum margin: the bottom of a wall opening.</summary>
  Min = 1,

  /// <summary>Against the maximum margin.</summary>
  Max = 2,
}
