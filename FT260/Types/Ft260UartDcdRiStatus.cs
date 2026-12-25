namespace FT260.Types;

/// <summary>UART DCD and RI status flags (AN_394 section 4.6.4).</summary>
[Flags]
public enum Ft260UartDcdRiStatus : byte
{
    None = 0,
    Dcd = 1 << 0,
    Ri = 1 << 1
}

