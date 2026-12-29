namespace FT260.Sensors;

/// <summary>Events reported by the TMP112 sensor.</summary>
public enum Tmp112Event
{
    /// <summary>A temperature measurement failed.</summary>
    Error = 0,

    /// <summary>A temperature measurement completed successfully.</summary>
    Update = 1,
}
