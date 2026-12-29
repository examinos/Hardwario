using FT260;
using FT260.Interfaces;

namespace FT260.Sensors;

/// <summary>
/// TMP112 temperature sensor driver closely following the Hardwario TWR SDK implementation.
/// Uses one-shot temperature conversions over I2C.
/// </summary>
public sealed class Tmp112 : IDisposable
{
    private const int DelayInitialization = 50;
    private const int DelayMeasurement = 50;

    private readonly IFt260I2c _i2c;
    private readonly Ft260I2cChannel? _i2cChannel;
    private readonly byte _i2cAddress;
    private readonly SemaphoreSlim _measurementLock = new(1, 1);

    private Action<Tmp112, Tmp112Event>? _eventHandler;
    private TimeSpan? _updateInterval;
    private CancellationTokenSource? _taskIntervalCancellation;
    private Task? _taskInterval;

    private Tmp112State _state = Tmp112State.Initialize;
    private ushort _regTemperature;
    private bool _temperatureValid;
    private bool _measurementActive;
    private bool _disposed;

    /// <summary>Gets whether the last temperature value is valid.</summary>
    public bool IsTemperatureValid => _temperatureValid;

    /// <summary>Gets whether a measurement is currently active.</summary>
    public bool IsMeasurementActive => _measurementActive;

    /// <summary>Initializes a TMP112 driver using the specified I2C transport.</summary>
    public Tmp112(IFt260I2c i2c, Ft260I2cChannel? i2cChannel = null, byte i2cAddress = 0x48)
    {
        _i2c = i2c ?? throw new ArgumentNullException(nameof(i2c));

        if (i2cAddress is < 0x48 or > 0x4B)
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
        _i2c.WriteRegister16(_i2cChannel, _i2cAddress, 0x01, 0x0180);
        _disposed = true;
    }

    /// <summary>Sets the callback invoked when a measurement completes or fails.</summary>
    public void SetEventHandler(Action<Tmp112, Tmp112Event>? eventHandler)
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
    /// Performs one temperature measurement using the original TMP112 state sequence.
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
            _state = Tmp112State.Initialize;
            throw;
        }
        finally
        {
            _measurementActive = false;
            _measurementLock.Release();
        }
    }

    /// <summary>Gets the last valid raw 12-bit signed temperature value.</summary>
    public bool GetTemperatureRaw(out short raw)
    {
        raw = 0;

        if (!_temperatureValid)
            return false;

        raw = (short)((short)_regTemperature >> 4);

        return true;
    }

    /// <summary>Gets the last valid temperature in degrees Celsius.</summary>
    public bool GetTemperatureCelsius(out float celsius)
    {
        celsius = 0;

        if (!GetTemperatureRaw(out short raw))
            return false;

        celsius = raw / 16f;

        return true;
    }

    /// <summary>Gets the last valid temperature in degrees Fahrenheit.</summary>
    public bool GetTemperatureFahrenheit(out float fahrenheit)
    {
        fahrenheit = 0;

        if (!GetTemperatureCelsius(out float celsius))
            return false;

        fahrenheit = celsius * 1.8f + 32f;

        return true;
    }

    /// <summary>Gets the last valid temperature in kelvin.</summary>
    public bool GetTemperatureKelvin(out float kelvin)
    {
        kelvin = 0;

        if (!GetTemperatureCelsius(out float celsius))
            return false;

        kelvin = celsius + 273.15f;

        if (kelvin < 0f)
            kelvin = 0f;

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
                case Tmp112State.Error:
                    {
                        _temperatureValid = false;
                        _measurementActive = false;

                        _eventHandler?.Invoke(this, Tmp112Event.Error);

                        _state = Tmp112State.Initialize;

                        return false;
                    }

                case Tmp112State.Initialize:
                    {
                        _state = Tmp112State.Error;

                        if (!_i2c.TryMemoryWrite16(_i2cChannel, _i2cAddress, 0x01, 0x0180))
                            continue;

                        _state = Tmp112State.Measure;

                        await Task.Delay(DelayInitialization, cancellationToken);

                        break;
                    }

                case Tmp112State.Measure:
                    {
                        _state = Tmp112State.Error;

                        if (!_i2c.TryMemoryWrite8(_i2cChannel, _i2cAddress, 0x01, 0x81))
                            continue;

                        _state = Tmp112State.Read;

                        await Task.Delay(DelayMeasurement, cancellationToken);

                        break;
                    }

                case Tmp112State.Read:
                    {
                        _state = Tmp112State.Error;

                        if (!_i2c.TryMemoryRead8(_i2cChannel, _i2cAddress, 0x01, out byte regConfiguration))
                            continue;

                        if ((regConfiguration & 0x81) != 0x81)
                            continue;

                        if (!_i2c.TryMemoryRead16(_i2cChannel, _i2cAddress, 0x00, out _regTemperature))
                            continue;

                        _temperatureValid = true;
                        _state = Tmp112State.Update;

                        continue;
                    }

                case Tmp112State.Update:
                    {
                        _measurementActive = false;

                        _eventHandler?.Invoke(this, Tmp112Event.Update);

                        _state = Tmp112State.Measure;

                        return true;
                    }

                default:
                    _state = Tmp112State.Error;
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
