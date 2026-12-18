namespace FT260;

/// <summary>UART flow-control modes supported by the FT260.</summary>
public enum Ft260UartFlowControl : byte
{
    /// <summary>UART disabled; normally not used for a UART connection.</summary>
    Disabled = 0,
    /// <summary>Hardware RTS/CTS flow control.</summary>
    RtsCts = 1,
    /// <summary>Hardware DTR/DSR flow control.</summary>
    DtrDsr = 2,
    /// <summary>Software XON/XOFF flow control.</summary>
    XonXoff = 3,
    /// <summary>No flow control.</summary>
    NoFlowControl = 4
}

/// <summary>UART data-bit count supported by the FT260.</summary>
public enum Ft260UartDataBits : byte
{
    Seven = 7,
    Eight = 8
}

/// <summary>UART parity mode supported by the FT260.</summary>
public enum Ft260UartParity : byte
{
    None = 0,
    Odd = 1,
    Even = 2,
    Mark = 3,
    Space = 4
}

/// <summary>UART stop-bit count supported by the FT260.</summary>
public enum Ft260UartStopBits : byte
{
    One = 0,
    Two = 2
}

/// <summary>Serial format and flow-control settings for an FT260 UART.</summary>
/// <param name="BaudRate">Baud rate in symbols per second; must be greater than zero.</param>
/// <param name="FlowControl">UART flow-control mode.</param>
/// <param name="DataBits">Number of data bits per frame.</param>
/// <param name="Parity">Parity mode.</param>
/// <param name="StopBits">Number of stop bits.</param>
public readonly record struct Ft260UartConfiguration(
    uint BaudRate = 115200,
    Ft260UartFlowControl FlowControl = Ft260UartFlowControl.NoFlowControl,
    Ft260UartDataBits DataBits = Ft260UartDataBits.Eight,
    Ft260UartParity Parity = Ft260UartParity.None,
    Ft260UartStopBits StopBits = Ft260UartStopBits.One)
{
    /// <summary>Creates the default asynchronous serial format: 115200 baud, 8N1, without flow control.</summary>
    public Ft260UartConfiguration()
        : this(
            115200,
            Ft260UartFlowControl.NoFlowControl,
            Ft260UartDataBits.Eight,
            Ft260UartParity.None,
            Ft260UartStopBits.One)
    {
    }

    /// <summary>The default asynchronous serial format: 115200 baud, 8 data bits, no parity, 1 stop bit.</summary>
    public static Ft260UartConfiguration Default { get; } = new(
        115200,
        Ft260UartFlowControl.NoFlowControl,
        Ft260UartDataBits.Eight,
        Ft260UartParity.None,
        Ft260UartStopBits.One);
}
