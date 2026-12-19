namespace FT260;

/// <summary>Decoded fields from the 0xE0 UART status feature report.</summary>
public sealed record Ft260UartStatus(
    Ft260UartFlowControl Mode,
    uint BaudRate,
    Ft260UartDataBits DataBits,
    Ft260UartParity Parity,
    Ft260UartStopBits StopBits,
    bool BreakEnabled,
    byte[] RawReport);
