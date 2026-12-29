namespace FT260.Sensors;

/// <summary>Internal states of the TMP112 measurement sequence.</summary>
public enum Tmp112State
{
    /// <summary>The measurement sequence encountered an error.</summary>
    Error = -1,

    /// <summary>The sensor must be initialized.</summary>
    Initialize = 0,

    /// <summary>A one-shot conversion must be started.</summary>
    Measure = 1,

    /// <summary>The conversion result must be read.</summary>
    Read = 2,

    /// <summary>A valid measurement is ready to be reported.</summary>
    Update = 3,
}
