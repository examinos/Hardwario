using FT260;
using FT260.Interfaces;

namespace FT260.Sensors;

/// <summary>
/// MPL3115A2 pressure and altitude driver closely following the Hardwario TWR SDK implementation.
/// </summary>
public sealed class Mpl3115a2 : IDisposable
{
    private const int DelayRun = 1500;
    private const int DelayInitialization = 1500;
    private const int DelayMeasurement = 1500;

    private readonly IFt260I2c _i2c;
    private readonly Ft260I2cChannel? _i2cChannel;
    private readonly byte _i2cAddress;
    private readonly SemaphoreSlim _measurementLock = new(1, 1);

    private Action<Mpl3115a2, Mpl3115a2Event>? _eventHandler;
    private TimeSpan? _updateInterval;
    private CancellationTokenSource? _taskIntervalCancellation;
    private Task? _taskInterval;

    private Mpl3115a2State _state = Mpl3115a2State.Initialize;
    private long _tickReady;
    private byte _regOutPMsbAltitude;
    private byte _regOutPCsbAltitude;
    private byte _regOutPLsbAltitude;
    private byte _regOutTMsbAltitude;
    private byte _regOutTLsbAltitude;
    private byte _regOutPMsbPressure;
    private byte _regOutPCsbPressure;
    private byte _regOutPLsbPressure;
    private byte _regOutTMsbPressure;
    private byte _regOutTLsbPressure;
    private bool _altitudeValid;
    private bool _pressureValid;
    private bool _measurementActive;
    private bool _disposed;

    /// <summary>Gets whether the last altitude value is valid.</summary>
    public bool IsAltitudeValid => _altitudeValid;

    /// <summary>Gets whether the last pressure value is valid.</summary>
    public bool IsPressureValid => _pressureValid;

    /// <summary>Gets whether a measurement is currently active.</summary>
    public bool IsMeasurementActive => _measurementActive;


    public float? SiteAltitudeMeter { get; set; }
    public float? ReferenceSeaLevelPressurePascal { get; set; }


    /// <summary>Initializes an MPL3115A2 driver using the specified I2C transport.</summary>
    public Mpl3115a2(IFt260I2c i2c, Ft260I2cChannel? i2cChannel = null, byte i2cAddress = 0x60)
    {
        _i2c = i2c ?? throw new ArgumentNullException(nameof(i2c));
        _i2cChannel = i2cChannel;
        _i2cAddress = i2cAddress;
        _tickReady = Environment.TickCount64 + DelayRun;
    }

    /// <summary>Stops periodic measurements and places the sensor in standby mode.</summary>
    public void Deinit()
    {
        if (_disposed)
            return;

        _taskIntervalCancellation?.Cancel();
        _i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x26, 0x04);
        _disposed = true;
    }

    /// <summary>Sets the callback invoked when a measurement completes or fails.</summary>
    public void SetEventHandler(Action<Mpl3115a2, Mpl3115a2Event>? eventHandler)
    {
        ThrowIfDisposed();
        _eventHandler = eventHandler;
    }

    /// <summary>Starts periodic measurements, or disables them when set to null.</summary>
    public void SetUpdateInterval(TimeSpan? interval)
    {
        ThrowIfDisposed();

        if (interval is { } value && value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval));

        _updateInterval = interval;
        _taskIntervalCancellation?.Cancel();

        if (_updateInterval is null)
            return;

        var cancellation = new CancellationTokenSource();
        _taskIntervalCancellation = cancellation;
        _taskInterval = TaskIntervalAsync(cancellation.Token);

        _ = Measure();
    }

    /// <summary>Performs one altitude and pressure measurement.</summary>
    /// <returns>False if another measurement is already running or the sequence fails.</returns>
    public async Task<bool> Measure(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (!await _measurementLock.WaitAsync(0, cancellationToken))
            return false;

        _measurementActive = true;

        try
        {
            return await TaskMeasureAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _state = Mpl3115a2State.Initialize;
            throw;
        }
        finally
        {
            _measurementActive = false;
            _measurementLock.Release();
        }
    }

    /// <summary>Gets the last valid altitude in meters.</summary>
    public bool GetAltitudeMeter(out float meter)
    {
        meter = 0;

        if (!_altitudeValid)
            return false;

        int outPa = unchecked((int)(
            (uint)_regOutPMsbAltitude << 24 |
            (uint)_regOutPCsbAltitude << 16 |
            (uint)(_regOutPLsbAltitude & 0xF0) << 8));

        meter = outPa / 65536f;

        return true;
    }

    /// <summary>
    /// Gets altitude calculated from atmospheric pressure and the configured
    /// reference sea-level pressure.
    /// </summary>
    public bool GetCorrectedAltitudeMeter(out float meter)
    {
        meter = 0;

        if (ReferenceSeaLevelPressurePascal is not { } referencePressure ||
            referencePressure <= 0 ||
            !GetPressurePascal(out float pressure))
            return false;

        meter = (float)(44330.0 *
            (1 - Math.Pow(pressure / referencePressure, 0.1903)));

        return true;
    }

    /// <summary>Gets the last valid pressure in pascals.</summary>
    public bool GetPressurePascal(out float pascal)
    {
        pascal = 0;

        if (!_pressureValid)
            return false;

        uint outP =
            (uint)_regOutPMsbPressure << 16 |
            (uint)_regOutPCsbPressure << 8 |
            _regOutPLsbPressure;

        pascal = outP / 64f;

        return true;
    }

    /// <summary>
    /// Gets atmospheric pressure reduced to sea level using the configured site altitude.
    /// </summary>
    public bool GetSeaLevelPressurePascal(out float pascal)
    {
        pascal = 0;

        if (SiteAltitudeMeter is not { } altitude ||
            !GetPressurePascal(out float pressure))
            return false;

        pascal = (float)(pressure /
            Math.Pow(1 - altitude / 44330.0, 5.255));

        return true;
    }

    private async Task TaskIntervalAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (_updateInterval is { } interval)
            {
                await Task.Delay(interval, cancellationToken);
                await Measure(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task<bool> TaskMeasureAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (_state)
            {
                case Mpl3115a2State.Error:
                    {
                        _altitudeValid = false;
                        _pressureValid = false;
                        _measurementActive = false;

                        _eventHandler?.Invoke(this, Mpl3115a2Event.Error);

                        _state = Mpl3115a2State.Initialize;

                        return false;
                    }

                case Mpl3115a2State.Initialize:
                    {
                        _state = Mpl3115a2State.Error;

                        // reset sensor
                        _i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x26, 0x04);

                        _state = Mpl3115a2State.MeasureAltitude;

                        _tickReady = Environment.TickCount64 + DelayInitialization;
                        await Task.Delay(DelayInitialization, cancellationToken);

                        break;
                    }

                case Mpl3115a2State.MeasureAltitude:
                    {
                        _state = Mpl3115a2State.Error;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x26, 0xB8))
                            continue;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x13, 0x07))
                            continue;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x26, 0xBA))
                            continue;

                        _state = Mpl3115a2State.ReadAltitude;

                        _tickReady = Environment.TickCount64 + DelayMeasurement;
                        await Task.Delay(DelayMeasurement, cancellationToken);

                        break;
                    }

                case Mpl3115a2State.ReadAltitude:
                    {
                        _state = Mpl3115a2State.Error;

                        if (!_i2c.TryMemoryRead8(_i2cChannel, _i2cAddress, 0x00, out byte regStatus))
                            continue;

                        if ((regStatus & 0x04) == 0)
                            continue;

                        if (!TryMemoryRead(0x01, 5, out byte[] buffer))
                            continue;

                        _regOutPMsbAltitude = buffer[0];
                        _regOutPCsbAltitude = buffer[1];
                        _regOutPLsbAltitude = buffer[2];
                        _regOutTMsbAltitude = buffer[3];
                        _regOutTLsbAltitude = buffer[4];

                        _altitudeValid = true;

                        _state = Mpl3115a2State.MeasurePressure;

                        continue;
                    }

                case Mpl3115a2State.MeasurePressure:
                    {
                        _state = Mpl3115a2State.Error;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x26, 0x38))
                            continue;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x13, 0x07))
                            continue;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x26, 0x3A))
                            continue;

                        _state = Mpl3115a2State.ReadPressure;

                        _tickReady = Environment.TickCount64 + DelayMeasurement;
                        await Task.Delay(DelayMeasurement, cancellationToken);

                        break;
                    }

                case Mpl3115a2State.ReadPressure:
                    {
                        _state = Mpl3115a2State.Error;

                        if (!_i2c.TryMemoryRead8(_i2cChannel, _i2cAddress, 0x00, out byte regStatus))
                            continue;

                        if ((regStatus & 0x04) == 0)
                            continue;

                        if (!TryMemoryRead(0x01, 5, out byte[] buffer))
                            continue;

                        _regOutPMsbPressure = buffer[0];
                        _regOutPCsbPressure = buffer[1];
                        _regOutPLsbPressure = buffer[2];
                        _regOutTMsbPressure = buffer[3];
                        _regOutTLsbPressure = buffer[4];

                        _pressureValid = true;

                        _state = Mpl3115a2State.Update;

                        continue;
                    }

                case Mpl3115a2State.Update:
                    {
                        _measurementActive = false;

                        _eventHandler?.Invoke(this, Mpl3115a2Event.Update);

                        _state = Mpl3115a2State.MeasureAltitude;

                        return true;
                    }

                default:
                    _state = Mpl3115a2State.Error;
                    continue;
            }
        }
    }

    private bool TryMemoryRead(byte register, int length, out byte[] value)
    {
        try
        {
            value = _i2c.WriteRead(_i2cAddress, [register], length, _i2cChannel);
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or TimeoutException or Ft260Exception)
        {
            value = [];
            return false;
        }
    }

    //private static async Task WaitUntilReadyAsync(CancellationToken cancellationToken)
    //{
    //    long delay = Math.Max(0, DelayRun);
    //    await Task.Delay((int)delay, cancellationToken);
    //}

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <inheritdoc />
    public void Dispose() => Deinit();
}
