using FT260;
using FT260.Interfaces;

namespace FT260.Sensors;

/// <summary>
/// TMP112 temperature sensor driver based on the Hardwario TWR SDK implementation.
/// Uses one-shot temperature conversions over I2C.
/// </summary>
public sealed class Tmp112 : IDisposable
{
    private const byte TemperatureRegister = 0x00;
    private const byte ConfigurationRegister = 0x01;

    private const int InitializationDelay = 50;
    private const int MeasurementDelay = 50;

    private readonly IFt260I2c _i2c;
    private readonly byte _address;
    private readonly Ft260I2cChannel? _channel;

    private readonly SemaphoreSlim _measurementLock = new(1, 1);

    private CancellationTokenSource? _periodicCancellation;
    private Task? _periodicTask;

    private Tmp112State _state = Tmp112State.Initialize;

    private ushort _temperatureRegister;
    private bool _temperatureValid;
    private bool _measurementActive;
    private bool _disposed;

    /// <summary>Raised when a measurement completes or fails.</summary>
    public event EventHandler<Tmp112Event>? SensorEvent;

    /// <summary>Gets whether the last temperature value is valid.</summary>
    public bool IsTemperatureValid => _temperatureValid;

    /// <summary>Gets whether a measurement is currently active.</summary>
    public bool IsMeasurementActive => _measurementActive;

    /// <summary>
    /// Initializes a TMP112 driver using the specified I2C transport.
    /// </summary>
    public Tmp112(
        IFt260I2c i2c,
        byte address = 0x48,
        Ft260I2cChannel? channel = null)
    {
        _i2c = i2c ?? throw new ArgumentNullException(nameof(i2c));

        if (address is < 0x48 or > 0x4B)
            throw new ArgumentOutOfRangeException(nameof(address));

        _address = address;
        _channel = channel;
    }

    /// <summary>
    /// Performs one temperature measurement using the original TMP112 state sequence.
    /// Returns false if another measurement is already running.
    /// </summary>
    public async Task<bool> MeasureAsync(
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (!await _measurementLock.WaitAsync(0, cancellationToken))
            return false;

        _measurementActive = true;

        try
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

                        SensorEvent?.Invoke(this, Tmp112Event.Error);

                        _state = Tmp112State.Initialize;

                        return false;
                    }

                    case Tmp112State.Initialize:
                    {
                        _state = Tmp112State.Error;

                        try
                        {
                            _i2c.WriteRegister16(
                                _channel,
                                _address,
                                ConfigurationRegister,
                                0x0180);
                        }
                        catch (Exception ex) when (
                            ex is IOException or TimeoutException or Ft260Exception)
                        {
                            continue;
                        }

                        _state = Tmp112State.Measure;

                        await Task.Delay(
                            InitializationDelay,
                            cancellationToken);

                        break;
                    }

                    case Tmp112State.Measure:
                    {
                        _state = Tmp112State.Error;

                        try
                        {
                            _i2c.WriteRegister8(
                                _channel,
                                _address,
                                ConfigurationRegister,
                                0x81);
                        }
                        catch (Exception ex) when (
                            ex is IOException or TimeoutException or Ft260Exception)
                        {
                            continue;
                        }

                        _state = Tmp112State.Read;

                        await Task.Delay(
                            MeasurementDelay,
                            cancellationToken);

                        break;
                    }

                    case Tmp112State.Read:
                    {
                        _state = Tmp112State.Error;

                        try
                        {
                            byte configuration = _i2c.ReadRegister8(
                                _channel,
                                _address,
                                ConfigurationRegister);

                            if ((configuration & 0x81) != 0x81)
                                continue;

                            _temperatureRegister = _i2c.ReadRegister16(
                                _channel,
                                _address,
                                TemperatureRegister);
                        }
                        catch (Exception ex) when (
                            ex is IOException or TimeoutException or Ft260Exception)
                        {
                            continue;
                        }

                        _temperatureValid = true;
                        _state = Tmp112State.Update;

                        break;
                    }

                    case Tmp112State.Update:
                    {
                        _measurementActive = false;

                        SensorEvent?.Invoke(this, Tmp112Event.Update);

                        _state = Tmp112State.Measure;

                        return true;
                    }

                    default:
                        _state = Tmp112State.Error;
                        break;
                }
            }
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

    /// <summary>
    /// Gets the last valid raw 12-bit signed temperature value.
    /// </summary>
    public bool TryGetTemperatureRaw(out short raw)
    {
        raw = 0;

        if (!_temperatureValid)
            return false;

        raw = (short)((short)_temperatureRegister >> 4);
        return true;
    }

    /// <summary>Gets the last valid temperature in degrees Celsius.</summary>
    public bool TryGetTemperatureCelsius(out float celsius)
    {
        celsius = 0;

        if (!TryGetTemperatureRaw(out short raw))
            return false;

        celsius = raw / 16f;
        return true;
    }

    /// <summary>Gets the last valid temperature in degrees Fahrenheit.</summary>
    public bool TryGetTemperatureFahrenheit(out float fahrenheit)
    {
        fahrenheit = 0;

        if (!TryGetTemperatureCelsius(out float celsius))
            return false;

        fahrenheit = celsius * 1.8f + 32f;
        return true;
    }

    /// <summary>Gets the last valid temperature in kelvin.</summary>
    public bool TryGetTemperatureKelvin(out float kelvin)
    {
        kelvin = 0;

        if (!TryGetTemperatureCelsius(out float celsius))
            return false;

        kelvin = Math.Max(0f, celsius + 273.15f);
        return true;
    }

    /// <summary>
    /// Starts periodic temperature measurements.
    /// </summary>
    public void SetUpdateInterval(TimeSpan? interval)
    {
        ThrowIfDisposed();

        _periodicCancellation?.Cancel();

        if (interval is null)
            return;

        if (interval.Value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(interval));

        var cancellation = new CancellationTokenSource();

        _periodicCancellation = cancellation;

        _periodicTask = RunPeriodicAsync(
            interval.Value,
            cancellation.Token);
    }

    private async Task RunPeriodicAsync(
        TimeSpan interval,
        CancellationToken cancellationToken)
    {
        try
        {
            await MeasureAsync(cancellationToken);

            using var timer = new PeriodicTimer(interval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
                await MeasureAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>
    /// Stops periodic measurements and places the sensor in shutdown mode.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _periodicCancellation?.Cancel();

        _i2c.WriteRegister16(
            _channel,
            _address,
            ConfigurationRegister,
            0x0180);

        _disposed = true;
    }
}
