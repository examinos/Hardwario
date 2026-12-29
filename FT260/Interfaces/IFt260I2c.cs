using FT260.Types;

namespace FT260.Interfaces;

/// <summary>Selects one of an I2C mux's supported branches.</summary>
public enum Ft260I2cChannel : byte
{
    /// <summary>Selects I2C branch 0.</summary>
    Channel0 = 0x01,

    /// <summary>Selects I2C branch 1.</summary>
    Channel1 = 0x02
}

/// <summary>
/// Minimal 7-bit I2C transport used by sensor drivers. Implementations must keep each
/// <see cref="WriteRead(byte, ReadOnlySpan{byte}, int)"/> operation atomic with respect to other transfers.
/// Channel-aware operations must serialize channel selection and the following transfer as one operation.
/// </summary>
public interface IFt260I2c
{
    /// <summary>Resets the I2C controller.</summary>
    void ResetI2c();

    /// <summary>Sets the I2C clock speed in kHz.</summary>
    void SetI2cClock(int clockKhz);

    /// <summary>Reads the current I2C controller and bus status.</summary>
    Ft260I2cStatus GetI2cStatus();

    /// <summary>Reads the next raw C2, D0-DE, or interrupt input report.</summary>
    byte[] ReadRawReport();

    /// <summary>Sends a raw C2 or D0-DE I2C output report.</summary>
    void WriteRawReport(ReadOnlySpan<byte> report);

    /// <summary>Selects an I2C mux branch. The selection remains active until changed or the mux is reset.</summary>
    /// <param name="channel">The branch to select.</param>
    /// <exception cref="ArgumentOutOfRangeException">The channel is not supported.</exception>
    /// <exception cref="IOException">The transport fails.</exception>
    /// <exception cref="Ft260Exception">The FT260 reports an I2C error.</exception>
    /// <exception cref="TimeoutException">The transfer times out.</exception>
    void SelectChannel(Ft260I2cChannel channel);

    /// <summary>Writes to an address, selecting the optional mux channel atomically with the transfer.</summary>
    /// <param name="channel">The mux channel to select, or null to leave the current selection unchanged.</param>
    /// <param name="address">The unshifted 7-bit target address.</param>
    /// <param name="data">A non-empty payload.</param>
    void WriteOnChannel(Ft260I2cChannel? channel, byte address, ReadOnlySpan<byte> data);

    /// <summary>Performs a combined write/read, selecting the optional mux channel atomically with the transfer.</summary>
    /// <param name="channel">The mux channel to select, or null to leave the current selection unchanged.</param>
    /// <param name="address">The unshifted 7-bit target address.</param>
    /// <param name="writeData">A non-empty command or register selector.</param>
    /// <param name="readLength">The positive number of bytes to read.</param>
    /// <returns>The bytes read, in device-defined order.</returns>
    byte[] WriteReadOnChannel(
        Ft260I2cChannel? channel,
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength);

    /// <summary>Reads exactly <paramref name="readLength"/> bytes from a 7-bit I2C address.</summary>
    /// <param name="address">The unshifted 7-bit target address (0x00-0x7F).</param>
    /// <param name="readLength">The positive number of bytes to read.</param>
    /// <returns>The bytes read, in device-defined order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The address or length is invalid.</exception>
    /// <exception cref="IOException">The transport fails.</exception>
    /// <exception cref="Ft260Exception">The FT260 reports an I2C error.</exception>
    /// <exception cref="TimeoutException">The transfer times out.</exception>
    byte[] Read(byte address, int readLength);

    /// <summary>Reads exactly <paramref name="buffer"/>.Length bytes into a caller-provided buffer.</summary>
    /// <param name="address">The unshifted 7-bit target address (0x00-0x7F).</param>
    /// <param name="buffer">A destination for the bytes read; must not be empty.</param>
    /// <returns>The number of bytes read, equal to <paramref name="buffer"/>.Length on success.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The address or buffer length is invalid.</exception>
    /// <exception cref="IOException">The transport fails.</exception>
    /// <exception cref="Ft260Exception">The FT260 reports an I2C error.</exception>
    /// <exception cref="TimeoutException">The transfer times out.</exception>
    int Read(byte address, Span<byte> buffer)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(buffer.Length);
        byte[] readData = Read(address, buffer.Length);
        readData.CopyTo(buffer);
        return readData.Length;
    }

    /// <summary>Writes the supplied bytes to a 7-bit I2C address.</summary>
    /// <param name="address">The unshifted 7-bit target address (0x00-0x7F).</param>
    /// <param name="data">A non-empty payload.</param>
    /// <exception cref="ArgumentOutOfRangeException">The address is invalid.</exception>
    /// <exception cref="ArgumentException">The payload is empty.</exception>
    /// <exception cref="IOException">The transport fails.</exception>
    /// <exception cref="Ft260Exception">The FT260 reports an I2C error.</exception>
    /// <exception cref="TimeoutException">The transfer times out.</exception>
    void Write(byte address, ReadOnlySpan<byte> data);

    /// <summary>
    /// Writes a non-empty prefix and reads a positive number of bytes using a repeated START,
    /// without releasing the I2C bus between the write and read phases.
    /// </summary>
    /// <param name="address">The unshifted 7-bit target address (0x00-0x7F).</param>
    /// <param name="writeData">The non-empty command or register selector.</param>
    /// <param name="readLength">The positive number of bytes to read.</param>
    /// <returns>The bytes read, in device-defined order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The address or read length is invalid.</exception>
    /// <exception cref="ArgumentException">The write payload is empty.</exception>
    /// <exception cref="IOException">The transport fails.</exception>
    /// <exception cref="Ft260Exception">The FT260 reports an I2C error.</exception>
    /// <exception cref="TimeoutException">The transfer times out.</exception>
    byte[] WriteRead(byte address, ReadOnlySpan<byte> writeData, int readLength);
}
