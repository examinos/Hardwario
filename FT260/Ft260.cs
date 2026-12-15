using HidSharp;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace FT260;

public sealed class Ft260 : IDisposable
{
    public const int DefaultVid = 0x0403;
    public const int DefaultPid = 0x6030;

    public Ft260(
        int vendorId = DefaultVid,
        int productId = DefaultPid)
        : this(FindI2cDevice(vendorId, productId))
    {
    }

    public Ft260(HidDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
    }

    private const byte ReportChipVersion = 0xA0;
    private const byte ReportSystemStatus = 0xA1;
    private const byte ReportGpio = 0xB0;
    private const byte ReportI2cStatus = 0xC0;
    private const byte ReportI2cRead = 0xC2;
    private const byte ReportI2cDataMin = 0xD0;

    private const byte SetSystemClock = 0x01;
    private const byte SetI2cMode = 0x02;
    private const byte SetUartMode = 0x03;
    private const byte ResetI2cCommand = 0x20;
    private const byte SetI2cClockCommand = 0x22;

    private const byte I2cConditionStart = 0x02;
    private const byte I2cConditionRepeatedStart = 0x03;
    private const byte I2cConditionStop = 0x04;
    private const byte I2cConditionStartAndStop = 0x06;
    private const byte I2cConditionRepeatedStartAndStop = 0x07;

    private const int HidReportSize = 64;
    private const int MaxWritePayload = 60;
    private const int MaxReadPayload = 60;

    private readonly HidDevice _device;
    private readonly object _sync = new();
    private HidStream? _stream;
    private int _timeoutMs = 1000;
    private int _preTransferDelayMs = 10;

    public int TimeoutMs
    {
        get
        {
            lock (_sync)
                return _timeoutMs;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);

            lock (_sync)
            {
                _timeoutMs = value;
                if (_stream != null)
                {
                    _stream.ReadTimeout = value;
                    _stream.WriteTimeout = value;
                }
            }
        }
    }

    public int PreTransferDelayMs
    {
        get
        {
            lock (_sync)
                return _preTransferDelayMs;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);

            lock (_sync)
                _preTransferDelayMs = value;
        }
    }

    public int InitialI2cClockKhz { get; set; } = 100;

    public void Open()
    {
        lock (_sync)
        {
            if (_stream != null)
                return;

            if (TimeoutMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(TimeoutMs));
            if (PreTransferDelayMs < 0)
                throw new ArgumentOutOfRangeException(nameof(PreTransferDelayMs));
            if (InitialI2cClockKhz is < 60 or > 3400)
                throw new ArgumentOutOfRangeException(nameof(InitialI2cClockKhz));

            var configuration = new OpenConfiguration();

            configuration.SetOption(
                OpenOption.Exclusive,
                true);

            if (!_device.TryOpen(configuration, out _stream))
                throw new InvalidOperationException(
                    "FT260 se nepodařilo otevřít.");

            try
            {
                _stream.ReadTimeout = TimeoutMs;
                _stream.WriteTimeout = TimeoutMs;

                InitializeController();
            }
            catch
            {
                Close();
                throw;
            }
        }
    }

    public void Close()
    {
        lock (_sync)
        {
            _stream?.Dispose();
            _stream = null;
        }
    }

    public void Dispose()
    {
        Close();
    }

    // ------------------------------------------------------------
    // Configuration
    // ------------------------------------------------------------

    public void ResetI2c()
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();

            report[0] = ReportSystemStatus;
            report[1] = ResetI2cCommand;

            _stream!.SetFeature(report);
        }
    }

    /// <summary>
    /// Reads the FT260 chip-version feature report. This is also a cheap
    /// liveness check after opening the HID device.
    /// </summary>
    public byte[] GetChipVersion()
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();
            report[0] = ReportChipVersion;
            _stream!.GetFeature(report);
            ValidateFeatureReport(report, ReportChipVersion);
            return report;
        }
    }

    public void SetI2cClock(int clockKhz)
    {
        lock (_sync)
        {
            EnsureOpen();

            if (clockKhz is < 60 or > 3400)
                throw new ArgumentOutOfRangeException(
                    nameof(clockKhz));

            byte[] report = CreateReport();

            report[0] = ReportSystemStatus;
            report[1] = SetI2cClockCommand;

            report[2] = (byte)(clockKhz & 0xff);
            report[3] = (byte)(clockKhz >> 8);

            _stream!.SetFeature(report);
        }
    }

    /// <summary>
    /// Sets the Hardwario Bridge status LED, connected to GPIOH.
    /// </summary>
    public void SetBridgeLed(bool enabled)
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();
            report[0] = ReportGpio;
            _stream!.GetFeature(report);

            if (report[0] != ReportGpio)
                throw new Ft260Exception(
                    $"Neočekávaný GPIO report 0x{report[0]:X2}.");

            const byte ledMask = 0x80;
            report[3] = enabled
                ? (byte)(report[3] | ledMask)
                : (byte)(report[3] & ~ledMask);
            report[4] |= ledMask;

            _stream.SetFeature(report);
        }
    }

    // ------------------------------------------------------------
    // Public I2C API
    // ------------------------------------------------------------

    public void Write(
        byte address,
        ReadOnlySpan<byte> data)
    {
        Write(address, data, retryTransientFailure: false);
    }

    /// <summary>
    /// Writes data and optionally retries once after a timeout or arbitration loss.
    /// Enable retry only when repeating the complete operation is safe for the target device.
    /// </summary>
    public void Write(
        byte address,
        ReadOnlySpan<byte> data,
        bool retryTransientFailure)
    {
        lock (_sync)
        {
            ValidateAddress(address);

            if (data.Length == 0)
                throw new ArgumentException(
                    "Write vyžaduje alespoň jeden byte.",
                    nameof(data));

            if (!retryTransientFailure)
            {
                WriteInternal(address, data);
                return;
            }

            byte[] retryBuffer = data.ToArray();
            ExecuteWithRetry(() => WriteInternal(address, retryBuffer));
        }
    }

    public byte[] Read(
        byte address,
        int length)
    {
        return Read(address, length, retryTransientFailure: false);
    }

    /// <summary>
    /// Reads data and optionally retries the complete operation once after a timeout or arbitration loss.
    /// </summary>
    public byte[] Read(
        byte address,
        int length,
        bool retryTransientFailure)
    {
        lock (_sync)
        {
            ValidateAddress(address);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

            if (retryTransientFailure)
            {
                return ExecuteWithRetry(() =>
                    ReadInternal(
                        address,
                        length,
                        repeatedStart: false));
            }

            return ReadInternal(
                address,
                length,
                repeatedStart: false);
        }
    }

    /// <summary>
    /// Typická I2C register transakce:
    ///
    /// START
    /// address + W
    /// writeData
    /// REPEATED START
    /// address + R
    /// readData
    /// STOP
    /// </summary>
    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength)
    {
        return WriteRead(
            address,
            writeData,
            readLength,
            retryTransientFailure: false);
    }

    /// <summary>
    /// Performs a combined write/read transaction and optionally retries the complete transaction once.
    /// Enable retry only when repeating both the write and read is safe for the target device.
    /// </summary>
    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength,
        bool retryTransientFailure)
    {
        lock (_sync)
        {
            ValidateAddress(address);

            if (writeData.Length == 0)
                throw new ArgumentException(
                    "WriteRead vyžaduje data k zápisu.",
                    nameof(writeData));

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);

            if (!retryTransientFailure)
            {
                WriteWithoutStop(address, writeData);
                return ReadInternal(
                    address,
                    readLength,
                    repeatedStart: true);
            }

            byte[] retryBuffer = writeData.ToArray();
            return ExecuteWithRetry(() =>
            {
                WriteWithoutStop(address, retryBuffer);
                return ReadInternal(
                    address,
                    readLength,
                    repeatedStart: true);
            });
        }
    }

    // ------------------------------------------------------------
    // Write implementation
    // ------------------------------------------------------------

    private void WriteInternal(
        byte address,
        ReadOnlySpan<byte> data)
    {
        int offset = 0;

        while (offset < data.Length)
        {
            int count = Math.Min(
                MaxWritePayload,
                data.Length - offset);

            bool first = offset == 0;
            bool last = offset + count == data.Length;

            WritePacket(
                address,
                data.Slice(offset, count),
                GetWriteCondition(first, last));

            offset += count;
        }
    }

    private void WriteWithoutStop(
        byte address,
        ReadOnlySpan<byte> data)
    {
        int offset = 0;

        while (offset < data.Length)
        {
            int count = Math.Min(
                MaxWritePayload,
                data.Length - offset);

            byte condition = offset == 0
                ? I2cConditionStart
                : (byte)0;

            WritePacket(
                address,
                data.Slice(offset, count),
                condition);

            offset += count;
        }
    }

    private void WritePacket(
        byte address,
        ReadOnlySpan<byte> payload,
        byte condition)
    {
        EnsureOpen();

        if (payload.Length is < 1 or > MaxWritePayload)
            throw new ArgumentOutOfRangeException(
                nameof(payload));

        byte[] report = CreateReport();

        report[0] = GetDataReportId(payload.Length);
        report[1] = address;
        report[2] = condition;
        report[3] = checked((byte)payload.Length);

        payload.CopyTo(report.AsSpan(4));

        if (PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _stream!.Write(report);
        WaitForIdle(expectBusBusy: (condition & I2cConditionStop) == 0);
    }

    // ------------------------------------------------------------
    // Read implementation
    // ------------------------------------------------------------

    private byte[] ReadInternal(
        byte address,
        int length,
        bool repeatedStart)
    {
        EnsureOpen();

        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, ushort.MaxValue);

        FlushInputReports();

        byte[] request = CreateReport();
        request[0] = ReportI2cRead;
        request[1] = address;
        request[2] = repeatedStart
            ? I2cConditionRepeatedStartAndStop
            : I2cConditionStartAndStop;
        request[3] = (byte)(length & 0xff);
        request[4] = (byte)(length >> 8);

        if (!repeatedStart && PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _stream!.Write(request);

        byte[] result = new byte[length];
        int received = 0;

        while (received < length)
        {
            byte[] report;
            try
            {
                report = _stream.Read();
            }
            catch (TimeoutException ex)
            {
                try
                {
                    WaitForIdle(expectBusBusy: false);
                }
                catch (Ft260I2cException)
                {
                    throw;
                }

                ResetAfterFailedTransfer();
                throw new TimeoutException(
                    "FT260 nevrátil I2C data report v nastaveném timeoutu.",
                    ex);
            }

            if (report.Length < 2)
                throw InvalidInputReport("Report je kratší než hlavička.");

            int packetLength = report[1];
            int remaining = length - received;

            if (packetLength is < 1 or > MaxReadPayload ||
                packetLength > remaining ||
                report.Length < packetLength + 2)
            {
                throw InvalidInputReport(
                    $"Neplatná délka payloadu {packetLength}, zbývá {remaining} bytů.");
            }

            byte expectedReportId = GetDataReportId(packetLength);
            if (report[0] != expectedReportId)
            {
                throw InvalidInputReport(
                    $"Neočekávané Report ID 0x{report[0]:X2}, " +
                    $"očekáváno 0x{expectedReportId:X2}.");
            }

            Buffer.BlockCopy(
                report,
                2,
                result,
                received,
                packetLength);
            received += packetLength;
        }

        WaitForIdle(expectBusBusy: false);
        return result;
    }

    // ------------------------------------------------------------
    // I2C status
    // ------------------------------------------------------------

    public Ft260I2cStatus GetI2cStatus()
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();
            report[0] = ReportI2cStatus;

            _stream!.GetFeature(report);

            if (report[0] != ReportI2cStatus)
                throw new Ft260Exception(
                    $"Neočekávaný status report 0x{report[0]:X2}.");

            ushort clockKhz = (ushort)(report[2] | (report[3] << 8));
            return new Ft260I2cStatus(report[1], clockKhz);
        }
    }

    private void WaitForIdle(bool expectBusBusy)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        while (true)
        {
            Ft260I2cStatus status = GetI2cStatus();

            if (!status.ControllerBusy)
            {
                if (status.Error)
                {
                    ResetAfterFailedTransfer();
                    throw new Ft260I2cException(status);
                }

                if (expectBusBusy)
                {
                    if (!status.BusBusy)
                    {
                        ResetAfterFailedTransfer();
                        throw new Ft260Exception(
                            "I2C bus měl zůstat BUS BUSY.");
                    }
                }
                else
                {
                    if (status.BusBusy)
                    {
                        CheckTimeout(stopwatch);
                        Thread.Sleep(1);
                        continue;
                    }

                    if (!status.Success)
                    {
                        ResetAfterFailedTransfer();
                        throw new Ft260Exception(
                            "FT260 nehlásí úspěšně dokončenou I2C transakci.");
                    }
                }

                return;
            }

            CheckTimeout(stopwatch);
            Thread.Sleep(1);
        }
    }

    // ------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------

    private void InitializeController()
    {
        GetChipVersion();

        byte[] system = CreateReport();
        system[0] = ReportSystemStatus;
        _stream!.GetFeature(system);
        ValidateFeatureReport(system, ReportSystemStatus);

        SetSystemFeature(SetSystemClock, 0x02);
        SetSystemFeature(SetI2cMode, 0x01);
        SetSystemFeature(SetUartMode, 0x00);
        ResetI2c();
        SetI2cClock(InitialI2cClockKhz);
    }

    private static void ValidateFeatureReport(byte[] report, byte expectedId)
    {
        if (report.Length < 2 || report[0] != expectedId)
            throw new Ft260Exception(
                $"Neočekávaný feature report 0x{report[0]:X2}, očekáváno 0x{expectedId:X2}.");
    }

    private void SetSystemFeature(
        byte command,
        byte value)
    {
        byte[] report = CreateReport();
        report[0] = ReportSystemStatus;
        report[1] = command;
        report[2] = value;

        _stream!.SetFeature(report);
    }

    private static byte GetWriteCondition(
        bool start,
        bool stop)
    {
        if (start && stop)
            return I2cConditionStartAndStop;

        if (start)
            return I2cConditionStart;

        if (stop)
            return I2cConditionStop;

        return 0;
    }

    private static byte GetDataReportId(int length)
    {
        if (length is < 1 or > MaxWritePayload)
            throw new ArgumentOutOfRangeException(
                nameof(length));

        return checked(
            (byte)(
                ReportI2cDataMin +
                (length - 1) / 4));
    }

    private void FlushInputReports()
    {
        EnsureOpen();

        int originalTimeout = _stream!.ReadTimeout;
        _stream.ReadTimeout = 1;

        try
        {
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    _stream.Read();
                }
                catch (TimeoutException)
                {
                    break;
                }
            }
        }
        finally
        {
            _stream.ReadTimeout = originalTimeout;
        }
    }

    private Ft260Exception InvalidInputReport(string message)
    {
        ResetAfterFailedTransfer();
        return new Ft260Exception($"Neplatný FT260 I2C input report: {message}");
    }

    private T ExecuteWithRetry<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            ResetAfterFailedTransfer();
            return operation();
        }
    }

    private void ExecuteWithRetry(Action operation)
    {
        ExecuteWithRetry(() =>
        {
            operation();
            return true;
        });
    }

    private static bool IsTransient(Exception exception)
    {
        return exception is TimeoutException ||
            exception is Ft260I2cException
            {
                Status.ArbitrationLost: true
            };
    }

    private void CheckTimeout(Stopwatch stopwatch)
    {
        if (stopwatch.ElapsedMilliseconds > TimeoutMs)
        {
            ResetAfterFailedTransfer();
            throw new TimeoutException(
                "Timeout při čekání na dokončení I2C transakce FT260.");
        }
    }

    private void ResetAfterFailedTransfer()
    {
        try
        {
            ResetI2c();
        }
        catch (IOException)
        {
            // Preserve the original transfer failure when the HID device is gone.
        }
        catch (InvalidOperationException)
        {
            // Preserve the original transfer failure when the stream is already closed.
        }
        catch (TimeoutException)
        {
            // Preserve the original transfer timeout when reset also times out.
        }
    }

    private void EnsureOpen()
    {
        if (_stream == null)
            throw new InvalidOperationException(
                "FT260 není otevřen.");
    }

    private static void ValidateAddress(byte address)
    {
        if (address > 0x7f)
            throw new ArgumentOutOfRangeException(
                nameof(address),
                "Je očekávána 7bitová I2C adresa.");
    }

    private static HidDevice FindI2cDevice(
        int vendorId,
        int productId)
    {
        HidDevice[] devices = DeviceList.Local
            .GetHidDevices(vendorId, productId)
            .ToArray();

        if (devices.Length == 0)
        {
            throw new InvalidOperationException(
                $"FT260 {vendorId:X4}:{productId:X4} nebyl nalezen.");
        }

        return devices
            .OrderByDescending(device =>
                device.DevicePath.Contains(
                    "mi_00",
                    StringComparison.OrdinalIgnoreCase))
            .First();
    }

    private static byte[] CreateReport()
    {
        return new byte[HidReportSize];
    }
}


// ================================================================
// I2C status
// ================================================================

public readonly struct Ft260I2cStatus(
    byte raw,
    ushort clockKhz = 0)
{
    public byte Raw { get; } = raw;

    public ushort ClockKhz { get; } = clockKhz;

    public bool ControllerBusy =>
        (Raw & 0x01) != 0;

    public bool Error =>
        (Raw & 0x1e) != 0;

    public bool AddressNotAcknowledged =>
        (Raw & 0x04) != 0;

    public bool DataNotAcknowledged =>
        (Raw & 0x08) != 0;

    public bool ArbitrationLost =>
        (Raw & 0x10) != 0;

    public bool Success =>
        (Raw & 0x20) != 0;

    public bool BusBusy =>
        (Raw & 0x40) != 0;

    public override string ToString()
    {
        return $"0x{Raw:X2}";
    }
}


// ================================================================
// Exceptions
// ================================================================

public class Ft260Exception(string message) : Exception(message)
{
}

public sealed class Ft260I2cException(Ft260I2cStatus status) : Ft260Exception(CreateMessage(status))
{
    public Ft260I2cStatus Status { get; } = status;

    private static string CreateMessage(Ft260I2cStatus status)
    {
        List<string> errors = [];

        if (status.AddressNotAcknowledged)
            errors.Add("adresa nebyla potvrzena (NACK)");
        if (status.DataNotAcknowledged)
            errors.Add("data nebyla potvrzena (NACK)");
        if (status.ArbitrationLost)
            errors.Add("ztracena arbitráž");
        if (errors.Count == 0)
            errors.Add("obecná chyba řadiče");

        return $"FT260 I2C chyba: {string.Join(", ", errors)}; status={status}.";
    }
}
