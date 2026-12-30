namespace FT260.Sensors;

/// <summary>Internal states of the MPL3115A2 measurement sequence.</summary>
public enum Mpl3115a2State
{
    /// <summary>The measurement sequence encountered an error.</summary>
    Error = -1,

    /// <summary>The sensor must be initialized.</summary>
    Initialize = 0,

    /// <summary>An altitude conversion must be started.</summary>
    MeasureAltitude = 1,

    /// <summary>The altitude conversion result must be read.</summary>
    ReadAltitude = 2,

    /// <summary>A pressure conversion must be started.</summary>
    MeasurePressure = 3,

    /// <summary>The pressure conversion result must be read.</summary>
    ReadPressure = 4,

    /// <summary>A valid measurement is ready to be reported.</summary>
    Update = 5,
}
