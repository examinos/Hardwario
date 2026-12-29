using HidSharp;
using FT260.Reports;

namespace FT260;

public sealed partial class Ft260Uart
{
    /// <summary>Writes a raw UART data report (F0-FE) to the UART HID interface.</summary>
    public void WriteRawReport(ReadOnlySpan<byte> report)
    {
        try
        {
            Ft260Reports.ValidateUartOutputReport(report.ToArray());
        }
        catch (Ft260Exception exception)
        {
            throw new ArgumentException(exception.Message, nameof(report), exception);
        }

        lock (_writeSync)
        {
            HidStream stream;
            lock (_transport.Sync)
                stream = _transport.Stream;

            byte[] copy = report.ToArray();
            stream.Write(copy, 0, copy.Length);
        }
    }

    /// <summary>Writes all supplied bytes, split into FT260 UART reports of at most 60 bytes.</summary>
    /// <param name="data">Bytes to transmit; an empty payload is a no-op.</param>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="IOException">The HID transport fails while transmitting.</exception>
    public void Write(ReadOnlySpan<byte> data)
    {
        lock (_writeSync)
        {
            HidStream stream;
            lock (_transport.Sync)
                stream = _transport.Stream;

            int dataOffset = 0;
            while (dataOffset < data.Length)
            {
                int chunkLength = Math.Min(MaximumPayloadLength, data.Length - dataOffset);
                byte[] report = Ft260Reports.CreateUartWriteReport(data.Slice(dataOffset, chunkLength));
                stream.Write(report, 0, report.Length);
                dataOffset += chunkLength;
            }
        }
    }

    /// <summary>Sets or clears the UART break condition.</summary>
    public void SetUartBreaking(bool breaking)
    {
        lock (_writeSync)
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartBreakingReport(breaking));
    }

}
