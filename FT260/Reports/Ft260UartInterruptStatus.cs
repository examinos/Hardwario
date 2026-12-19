namespace FT260;

/// <summary>Decoded fields from UART interrupt input report 0xB1.</summary>
/// <remarks>Byte 1 bit 0 reports the external interrupt. Byte 2 bits 0-3 respectively report DCD interrupt, DCD state, RI interrupt, and RI state. Other bits are not assigned by AN_394.</remarks>
public sealed record Ft260UartInterruptStatus(
    bool ExternalInterrupt,
    bool DcdInterrupt,
    bool Dcd,
    bool RingIndicatorInterrupt,
    bool RingIndicator,
    byte ExternalInterruptFlags,
    byte ModemInterruptFlags,
    byte[] RawReport);
