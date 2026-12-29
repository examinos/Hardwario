using FT260.Types;
using HidSharp;

namespace FT260;

/// <summary>
/// One physical FT260 device. Protocol-specific operations are exposed through
/// <see cref="I2c"/>, <see cref="Gpio"/>, <see cref="System"/>, and <see cref="Uart"/>.
/// </summary>
public sealed class Ft260 : IDisposable
{
    public const int DefaultVid = 0x0403;
    public const int DefaultPid = 0x6030;

    private readonly object _sync = new();
    private readonly Ft260HidTransport _controlTransport;
    private readonly Ft260HidTransport _uartTransport;

    public Ft260(
        int vendorId = DefaultVid,
        int productId = DefaultPid,
        Ft260UartConfiguration? uartConfiguration = null)
        : this(
            FindInterface(vendorId, productId, "mi_00", "I2C/GPIO/system"),
            FindInterface(vendorId, productId, "mi_01", "UART"),
            uartConfiguration)
    {
    }

    public Ft260(
        HidDevice controlDevice,
        HidDevice uartDevice,
        Ft260UartConfiguration? uartConfiguration = null)
    {
        _controlTransport = new Ft260HidTransport(
            controlDevice,
            "FT260 I2C/GPIO/system interface could not be opened.",
            "FT260 I2C/GPIO/system interface is not open.");
        _uartTransport = new Ft260HidTransport(
            uartDevice,
            "FT260 UART interface could not be opened.",
            "FT260 UART interface is not open.");

        I2c = new Ft260I2c(_controlTransport);
        Gpio = new Ft260Gpio(_controlTransport);
        System = new Ft260System(_controlTransport);
        Uart = new Ft260Uart(_uartTransport, uartConfiguration ?? Ft260UartConfiguration.Default);
    }

    public Ft260I2c I2c { get; }

    public Ft260Gpio Gpio { get; }

    public Ft260System System { get; }

    public Ft260Uart Uart { get; }

    /// <summary>Read/write timeout applied to both FT260 HID interfaces.</summary>
    public int TimeoutMs
    {
        get => _controlTransport.TimeoutMs;
        set
        {
            _controlTransport.TimeoutMs = value;
            Uart.SetTimeout(value);
        }
    }

    /// <summary>Opens and initializes both HID interfaces of the FT260.</summary>
    public void Open()
    {
        lock (_sync)
        {
            if (_controlTransport.IsOpen && _uartTransport.IsOpen)
                return;

            _controlTransport.Open();

            try
            {
                System.GetChipVersion();
                System.GetSystemStatus();
                System.SetSystemClock(Ft260SystemClock.Mhz24);
                System.SetI2cMode(true);
                I2c.ResetI2c();
                I2c.SetI2cClock(I2c.InitialClockKhz);
                Uart.Open();
            }
            catch
            {
                Uart.Close();
                _controlTransport.Close();
                throw;
            }
        }
    }

    /// <summary>Closes both FT260 HID interfaces.</summary>
    public void Close()
    {
        lock (_sync)
        {
            Uart.Close();
            _controlTransport.Close();
        }
    }

    public void Dispose() => Close();

    private static HidDevice FindInterface(
        int vendorId,
        int productId,
        string interfacePathMarker,
        string interfaceName)
    {
        HidDevice[] devices = DeviceList.Local
            .GetHidDevices(vendorId, productId)
            .Where(device => device.DevicePath.Contains(interfacePathMarker, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return devices.Length switch
        {
            1 => devices[0],
            0 => throw new InvalidOperationException(
                $"FT260 {interfaceName} interface {vendorId:X4}:{productId:X4} was not found."),
            _ => throw new InvalidOperationException(
                $"Multiple FT260 {interfaceName} interfaces {vendorId:X4}:{productId:X4} were found; select a specific HID device.")
        };
    }
}
