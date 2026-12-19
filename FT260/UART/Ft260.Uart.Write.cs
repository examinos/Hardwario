using HidSharp;

namespace FT260;

public sealed partial class Ft260Uart
{
    /// <summary>Writes all supplied bytes, split into FT260 UART reports of at most 60 bytes.</summary>
    /// <param name="data">Bytes to transmit; an empty payload is a no-op.</param>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="IOException">The HID transport fails while transmitting.</exception>
    public void Write(ReadOnlySpan<byte> data)
    {
        lock (_writeSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureUartOpen();
                stream = _stream!;
            }

            int dataOffset = 0;
            while (dataOffset < data.Length)
            {
                int chunkLength = Math.Min(MaximumPayloadLength, data.Length - dataOffset);
                byte[] report = Ft260ReportProtocol.BuildUartDataReport(data.Slice(dataOffset, chunkLength));
                stream.Write(report, 0, report.Length);
                dataOffset += chunkLength;
            }
        }
    }

    /// <summary>Sets or clears the UART break condition.</summary>
    public void SetBreak(bool enabled)
    {
        lock (_writeSync)
        lock (_sync)
        {
            EnsureUartOpen();
            Span<byte> parameters = stackalloc byte[] { enabled ? (byte)1 : (byte)0 };
            _stream!.SetFeature(Ft260ReportProtocol.BuildSystemRequest(
                Ft260SystemRequest.SetUartBreaking,
                parameters));
        }
    }

}
