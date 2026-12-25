namespace FT260.Types;

/// <summary>Decoded fields from the 0xE0 UART Settings feature-input report.</summary>
public sealed record Ft260UartSettings(
    Ft260UartFlowControl FlowControl,
    uint BaudRate,
    Ft260UartDataBits DataBits,
    Ft260UartParity Parity,
    Ft260UartStopBits StopBits,
    bool Breaking);

