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
                byte[] report = new byte[chunkLength + 2];
                report[0] = GetUartDataReportId(chunkLength);
                report[1] = checked((byte)chunkLength);
                data.Slice(dataOffset, chunkLength).CopyTo(report.AsSpan(2));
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
            byte[] report = new byte[64];
            report[0] = ReportSystemSetting;
            report[1] = SetUartBreakCommand;
            report[2] = enabled ? (byte)1 : (byte)0;
            _stream!.SetFeature(report);
        }
    }

    private static byte GetUartDataReportId(int dataLength)
    {
        return checked((byte)(ReportUartDataMin + (dataLength - 1) / 4));
    }
}
