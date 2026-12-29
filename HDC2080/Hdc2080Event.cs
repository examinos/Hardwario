namespace FT260.Sensors;

/// <summary>Events reported by the HDC2080 sensor.</summary>
public enum Hdc2080Event
{
    /// <summary>A humidity or temperature measurement failed.</summary>
    Error = 0,

    /// <summary>A humidity and temperature measurement completed successfully.</summary>
    Update = 1,
}
