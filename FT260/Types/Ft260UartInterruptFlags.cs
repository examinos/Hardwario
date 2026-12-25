namespace FT260.Types;

/// <summary>UART DCD and RI interrupt status flags (AN_394 section 4.8).</summary>
[Flags]
public enum Ft260UartInterruptFlags : byte
{
    None = 0,
    DcdOccurred = 1 << 0,
    DcdStatus = 1 << 1,
    RiOccurred = 1 << 2,
    RiStatus = 1 << 3
}

