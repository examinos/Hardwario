namespace FT260;

/// <summary>UART transport for an FT260 device.</summary>
public interface IFt260Uart : IDisposable
{
    /// <summary>Read/write timeout in milliseconds.</summary>
    int TimeoutMs { get; set; }

    /// <summary>The UART settings to apply on open, or most recently applied successfully.</summary>
    Ft260UartConfiguration Configuration { get; }

    /// <summary>Opens the UART HID interface and applies the configured UART format.</summary>
    void Open();

    /// <summary>Closes the UART HID interface.</summary>
    void Close();

    /// <summary>Applies UART baud, frame format, and flow-control settings.</summary>
    void Configure(Ft260UartConfiguration configuration);

    /// <summary>Sets UART mode independently using system request 0x03.</summary>
    void SetMode(Ft260UartFlowControl mode);

    /// <summary>Reads a feature report by report ID.</summary>
    byte[] GetFeatureReport(Ft260ReportId reportId);

    /// <summary>Sends a raw feature output report.</summary>
    void SetFeatureReport(ReadOnlySpan<byte> report);

    /// <summary>Sends a documented A1 System Setting request.</summary>
    void SetSystemRequest(Ft260SystemRequest request, ReadOnlySpan<byte> parameters);

    /// <summary>Reads the decoded system status from feature report A1.</summary>
    Ft260SystemStatus GetSystemStatus();

    /// <summary>Reads the decoded UART configuration from feature report E0.</summary>
    Ft260UartStatus GetUartStatus();

    /// <summary>Reads the DCD and ring-indicator state from feature report E2.</summary>
    Ft260UartModemStatus GetModemStatus();

    /// <summary>Reads the next raw input report.</summary>
    byte[] ReadRawReport();

    /// <summary>Writes a raw UART data report (F0-FE).</summary>
    void WriteRawReport(ReadOnlySpan<byte> report);

    /// <summary>Dequeues a UART interrupt report received while reading UART data.</summary>
    bool TryReadInterruptReport(out byte[] report);

    /// <summary>Writes supplied bytes to the UART.</summary>
    void Write(ReadOnlySpan<byte> data);

    /// <summary>Reads available UART bytes into the destination buffer.</summary>
    int Read(Span<byte> buffer);

    /// <summary>Reads one UART report's available payload without requiring a destination buffer.</summary>
    byte[] Read();

    /// <summary>Sets or clears the UART break condition.</summary>
    void SetBreak(bool enabled);
}
