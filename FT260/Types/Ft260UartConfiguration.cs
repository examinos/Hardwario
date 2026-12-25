namespace FT260.Types;

public sealed record Ft260UartConfiguration(
    uint BaudRate = 115200,
    Ft260UartFlowControl FlowControl = Ft260UartFlowControl.NoFlowControl,
    Ft260UartDataBits DataBits = Ft260UartDataBits.Eight,
    Ft260UartParity Parity = Ft260UartParity.None,
    Ft260UartStopBits StopBits = Ft260UartStopBits.One)
{
    public static Ft260UartConfiguration Default { get; } = new();
}
