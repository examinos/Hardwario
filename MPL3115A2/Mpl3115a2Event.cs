namespace FT260.Sensors;

/// <summary>Events reported by the MPL3115A2 sensor.</summary>
public enum Mpl3115a2Event
{
    /// <summary>A measurement failed.</summary>
    Error = 0,

    /// <summary>A measurement completed successfully.</summary>
    Update = 1,
}
