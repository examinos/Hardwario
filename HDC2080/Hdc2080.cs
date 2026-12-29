using FT260;
using FT260.Interfaces;

namespace FT260.Sensors;

/// <summary>
/// HDC2080 humidity and temperature sensor driver closely following the Hardwario TWR SDK implementation.
/// </summary>
public sealed class Hdc2080 : IDisposable
{
    private const int DelayInitialization = 50;
    private const int DelayMeasurement = 50;

    private readonly IFt260I2c _i2c;
    private readonly Ft260I2cChannel? _i2cChannel;
    private readonly byte _i2cAddress;
    private readonly SemaphoreSlim _measurementLock = new(1, 1);

    private Action<Hdc2080, Hdc2080Event>? _eventHandler;
    private TimeSpan? _updateInterval;
    private CancellationTokenSource? _taskIntervalCancellation;
    private Task? _taskInterval;

    private Hdc2080State _state = Hdc2080State.Initialize;
    private ushort _regHumidity;
    private ushort _regTemperature;
    private bool _humidityValid;
    private bool _temperatureValid;
    private bool _measurementActive;
    private bool _disposed;

    /// <summary>Gets whether the last humidity value is valid.</summary>
    public bool IsHumidityValid => _humidityValid;

    /// <summary>Gets whether the last temperature value is valid.</summary>
    public bool IsTemperatureValid => _temperatureValid;

    /// <summary>Gets whether a measurement is currently active.</summary>
    public bool IsMeasurementActive => _measurementActive;

    /// <summary>Initializes an HDC2080 driver using the specified I2C transport.</summary>
    public Hdc2080(IFt260I2c i2c, Ft260I2cChannel? i2cChannel = null, byte i2cAddress = 0x40)
    {
        _i2c = i2c ?? throw new ArgumentNullException(nameof(i2c));

        if (i2cAddress is < 0x40 or > 0x41)
            throw new ArgumentOutOfRangeException(nameof(i2cAddress));

        _i2cChannel = i2cChannel;
        _i2cAddress = i2cAddress;
    }

    /// <summary>Stops periodic measurements and places the sensor in shutdown mode.</summary>
    public void Deinit()
    {
        if (_disposed)
            return;

        _taskIntervalCancellation?.Cancel();
        _i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x0E, 0x80);
        _disposed = true;
    }

    /// <summary>Sets the callback invoked when a measurement completes or fails.</summary>
    public void SetEventHandler(Action<Hdc2080, Hdc2080Event>? eventHandler)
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

    /// <summary>
    /// Performs one humidity and temperature measurement using the original HDC2080 state sequence.
    /// Returns false if another measurement is already running or the sequence fails.
    /// </summary>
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
            _state = Hdc2080State.Initialize;
            throw;
        }
        finally
        {
            _measurementActive = false;
            _measurementLock.Release();
        }
    }

    /// <summary>Gets the last valid raw humidity value.</summary>
    public bool GetHumidityRaw(out ushort raw)
    {
        raw = 0;

        if (!_humidityValid)
            return false;

        raw = _regHumidity;
        return true;
    }

    /// <summary>Gets the last valid humidity percentage.</summary>
    public bool GetHumidityPercentage(out float percentage)
    {
        percentage = 0;

        if (!GetHumidityRaw(out ushort raw))
            return false;

        percentage = raw / 65536f * 100f;

        if (percentage >= 100f)
            percentage = 100f;

        return true;
    }

    /// <summary>Gets the last valid raw temperature value.</summary>
    public bool GetTemperatureRaw(out ushort raw)
    {
        raw = 0;

        if (!_temperatureValid)
            return false;

        raw = _regTemperature;
        return true;
    }

    /// <summary>Gets the last valid temperature in degrees Celsius.</summary>
    public bool GetTemperatureCelsius(out float celsius)
    {
        celsius = 0;

        if (!GetTemperatureRaw(out ushort raw))
            return false;

        celsius = raw / 65536f * 165f - 40f;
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
                case Hdc2080State.Error:
                    {
                        _humidityValid = false;
                        _temperatureValid = false;
                        _measurementActive = false;

                        _eventHandler?.Invoke(this, Hdc2080Event.Error);

                        _state = Hdc2080State.Initialize;
                        return false;
                    }

                case Hdc2080State.Initialize:
                    {
                        _state = Hdc2080State.Error;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x0E, 0x80))
                            continue;

                        _state = Hdc2080State.Measure;
                        await Task.Delay(DelayInitialization, cancellationToken);
                        break;
                    }

                case Hdc2080State.Measure:
                    {
                        _state = Hdc2080State.Error;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x0F, 0x07))
                            continue;

                        _state = Hdc2080State.Read;
                        await Task.Delay(DelayMeasurement, cancellationToken);
                        break;
                    }

                case Hdc2080State.Read:
                    {
                        _state = Hdc2080State.Error;

                        if (!_i2c.TryMemoryRead8(_i2cChannel, _i2cAddress, 0x04, out byte regInterrupt))
                            continue;

                        if ((regInterrupt & 0x80) == 0)
                            continue;

                        if (!_i2c.TryMemoryRead16(_i2cChannel, _i2cAddress, 0x02, out _regHumidity))
                            continue;

                        if (!_i2c.TryMemoryRead16(_i2cChannel, _i2cAddress, 0x00, out _regTemperature))
                            continue;

                        _regTemperature = (ushort)((_regTemperature << 8) | (_regTemperature >> 8));
                        _regHumidity = (ushort)((_regHumidity << 8) | (_regHumidity >> 8));

                        _temperatureValid = true;
                        _humidityValid = true;
                        _state = Hdc2080State.Update;
                        continue;
                    }

                case Hdc2080State.Update:
                    {
                        _measurementActive = false;

                        _eventHandler?.Invoke(this, Hdc2080Event.Update);

                        _state = Hdc2080State.Measure;
                        return true;
                    }

                default:
                    _state = Hdc2080State.Error;
                    continue;
            }
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <inheritdoc />
    public void Dispose() => Deinit();
}
