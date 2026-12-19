namespace FT260;

/// <summary>Decoded UART modem input state from feature report 0xE2.</summary>
/// <remarks>Byte 1 bit 0 is DCD and bit 1 is RI; other bits are not assigned by AN_394.</remarks>
public sealed record Ft260UartModemStatus(bool Dcd, bool RingIndicator, byte RawValue);
