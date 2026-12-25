namespace FT260.Types;

/// <summary>Decoded fields from UART interrupt input report 0xB1.</summary>
public sealed record Ft260UartInterruptStatus(
    bool ExternalInterrupt,
    bool DcdInterrupt,
    bool Dcd,
    bool RingIndicatorInterrupt,
    bool RingIndicator,
    byte ExternalInterruptFlags,
    byte ModemInterruptFlags);
