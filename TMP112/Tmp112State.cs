namespace FT260.Sensors;

/// <summary>Internal states of the TMP112 measurement sequence.</summary>
public enum Tmp112State
{
    /// <summary>The measurement sequence encountered an error.</summary>
    Error,

    /// <summary>The sensor must be initialized.</summary>
    Initialize,

    /// <summary>A one-shot conversion must be started.</summary>
    Measure,

    /// <summary>The conversion result must be read.</summary>
    Read,

    /// <summary>A valid measurement is ready to be reported.</summary>
    Update
}
