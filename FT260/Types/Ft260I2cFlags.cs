namespace FT260.Types;

/// <summary>I2C transfer conditions encoded at byte 2 of C2 and D0-DE reports.</summary>
/// <remarks>AN_394 v1.3 documents 0x00, 0x02, 0x03, 0x04, and 0x06. Value 0x07 is retained for compatibility but is not specified in that guide.</remarks>
public enum Ft260I2cFlags : byte
{
    /// <summary>No START/STOP condition.</summary>
    None = 0x00,
    /// <summary>Generate START.</summary>
    Start = 0x02,
    /// <summary>Generate repeated START; in High-Speed mode no master code is sent.</summary>
    RepeatedStart = 0x03,
    /// <summary>Generate STOP.</summary>
    Stop = 0x04,
    /// <summary>Generate START followed by STOP.</summary>
    StartAndStop = Start | Stop,
    /// <summary>Value not specified in AN_394 v1.3; its device behavior is not guaranteed.</summary>
    RepeatedStartAndStop = 0x07
}
