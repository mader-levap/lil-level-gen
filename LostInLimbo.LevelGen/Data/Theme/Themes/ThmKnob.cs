using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Themes;

/// <summary>A style setting of a theme with a fixed set of values, e.g. the era: modern or soviet.</summary>
public sealed record ThmKnob
{
  /// <summary>The value used when a configuration doesn't name the knob; one of <see cref="Values"/>.</summary>
  public string Default { get; init; } = "";

  /// <summary>Values by key; not null.</summary>
  public IReadOnlyDictionary<string, ThmKnobValue> Values { get; init; } = new Dictionary<string, ThmKnobValue>();
}
