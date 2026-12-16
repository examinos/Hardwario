using System.Diagnostics;
using FT260;

namespace INA219;

/// <summary>
/// Device-level driver for the Texas Instruments INA219 current and power monitor.
/// The minimal I2C transport is supplied by the caller; this class does not own it.
/// </summary>
public sealed class Ina219
{
    public const byte DefaultAddress = 0x40;
    public const byte MinimumAddress = 0x40;
    public const byte MaximumAddress = 0x4F;
    public const ushort PowerOnConfiguration = 0x399F;

    private const ushort ResetMask = 1 << 15;
    private const ushort CalibrationUsedBitsMask = 0xFFFE;
    private const ushort BusVoltageDataMask = 0xFFF8;
    private const ushort ConversionReadyMask = 1 << 1;
    private const ushort MathOverflowMask = 1;
    private const double ShuntVoltageVoltsPerBit = 10e-6;
    private const double BusVoltageVoltsPerBit = 0.004;
    private const double CalibrationNumerator = 0.04096;

    private readonly IFt260I2c _bridge;
    private Ina219BusVoltageRange _busVoltageRange = Ina219BusVoltageRange.Volts32;
    private Ina219ShuntPgaRange _shuntPgaRange = Ina219ShuntPgaRange.Millivolts320;
    private Ina219AdcMode _busAdcMode = Ina219AdcMode.Bits12;
    private Ina219AdcMode _shuntAdcMode = Ina219AdcMode.Bits12;
    private Ina219OperatingMode _operatingMode = Ina219OperatingMode.ShuntAndBusContinuous;
    private double? _currentLsbAmps;
    private ushort? _calibrationValue;

    /// <summary>Creates a driver for an INA219 at a 7-bit I2C address.</summary>
    public Ina219(IFt260I2c bridge, byte address = DefaultAddress)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        if (address is < MinimumAddress or > MaximumAddress)
            throw new ArgumentOutOfRangeException(nameof(address), "INA219 address must be in the range 0x40-0x4F.");

        Address = address;
    }

    /// <summary>The device's 7-bit I2C address.</summary>
    public byte Address { get; }

    /// <summary>True after this driver successfully writes a nonzero calibration value.</summary>
    public bool IsCalibrated => _calibrationValue.HasValue;

    /// <summary>Current_LSB in amperes per bit for the active calibration, or null if uncalibrated.</summary>
    public double? CurrentLsbAmps => _currentLsbAmps;

    /// <summary>Power_LSB in watts per bit for the active calibration, or null if uncalibrated.</summary>
    public double? PowerLsbWatts => _currentLsbAmps is double currentLsb
        ? 20 * currentLsb
        : null;

    /// <summary>
    /// Writes the configuration and programs calibration using the minimum useful Current_LSB
    /// (MaximumExpectedCurrentAmps / 32768). No shunt resistance is presumed by the driver.
    /// </summary>
    public void Initialize(
        double shuntResistanceOhms,
        double maximumExpectedCurrentAmps,
        Ina219BusVoltageRange busVoltageRange = Ina219BusVoltageRange.Volts32,
        Ina219ShuntPgaRange shuntPgaRange = Ina219ShuntPgaRange.Millivolts80,
        Ina219AdcMode busAdcMode = Ina219AdcMode.Bits12,
        Ina219AdcMode shuntAdcMode = Ina219AdcMode.Bits12,
        Ina219OperatingMode operatingMode = Ina219OperatingMode.ShuntAndBusContinuous)
    {
        ValidateConfiguration(busVoltageRange, shuntPgaRange, busAdcMode, shuntAdcMode, operatingMode);
        double currentLsbAmps = CalculateMinimumCurrentLsb(maximumExpectedCurrentAmps);
        ConfigureCalibration(shuntResistanceOhms, currentLsbAmps);
        WriteConfiguration(busVoltageRange, shuntPgaRange, busAdcMode, shuntAdcMode, operatingMode);
    }

    /// <summary>
    /// Writes the configuration and programs calibration with the caller-selected Current_LSB.
    /// The caller is responsible for selecting a Current_LSB large enough for the expected current.
    /// </summary>
    public void InitializeWithCurrentLsb(
        double shuntResistanceOhms,
        double currentLsbAmps,
        Ina219BusVoltageRange busVoltageRange = Ina219BusVoltageRange.Volts32,
        Ina219ShuntPgaRange shuntPgaRange = Ina219ShuntPgaRange.Millivolts320,
        Ina219AdcMode busAdcMode = Ina219AdcMode.Bits12,
        Ina219AdcMode shuntAdcMode = Ina219AdcMode.Bits12,
        Ina219OperatingMode operatingMode = Ina219OperatingMode.ShuntAndBusContinuous)
    {
        ValidateConfiguration(busVoltageRange, shuntPgaRange, busAdcMode, shuntAdcMode, operatingMode);
        ConfigureCalibration(shuntResistanceOhms, currentLsbAmps);
        WriteConfiguration(busVoltageRange, shuntPgaRange, busAdcMode, shuntAdcMode, operatingMode);
    }

    /// <summary>Resets the INA219 using RST. Reset clears the driver's active calibration state.</summary>
    public void Reset()
    {
        WriteRegister(Ina219Register.Configuration, ResetMask);
        _calibrationValue = null;
        _currentLsbAmps = null;
        _busVoltageRange = Ina219BusVoltageRange.Volts32;
        _shuntPgaRange = Ina219ShuntPgaRange.Millivolts320;
        _busAdcMode = Ina219AdcMode.Bits12;
        _shuntAdcMode = Ina219AdcMode.Bits12;
        _operatingMode = Ina219OperatingMode.ShuntAndBusContinuous;
    }

    /// <summary>Reads the raw, unsigned configuration register.</summary>
    public ushort ReadConfigurationRegister() => ReadRegister(Ina219Register.Configuration);

    /// <summary>Reads the signed raw shunt-voltage register.</summary>
    public short ReadShuntVoltageRegister() => unchecked((short)ReadRegister(Ina219Register.ShuntVoltage));

    /// <summary>Reads the raw bus-voltage register, including CNVR and OVF status bits.</summary>
    public ushort ReadBusVoltageRegister() => ReadRegister(Ina219Register.BusVoltage);

    /// <summary>Reads the unsigned raw power register.</summary>
    public ushort ReadPowerRegister() => ReadRegister(Ina219Register.Power);

    /// <summary>Reads the signed raw current register.</summary>
    public short ReadCurrentRegister() => unchecked((short)ReadRegister(Ina219Register.Current));

    /// <summary>Reads the raw calibration register.</summary>
    public ushort ReadCalibrationRegister() => ReadRegister(Ina219Register.Calibration);

    /// <summary>Reads shunt voltage in volts using the signed 10 microvolt-per-bit format.</summary>
    public double ReadShuntVoltageVolts() => ConvertShuntVoltageVolts(ReadShuntVoltageRegister());

    /// <summary>Reads bus voltage in volts; status bits are excluded from the conversion.</summary>
    public double ReadBusVoltageVolts() => ConvertBusVoltageVolts(ReadBusVoltageRegister());

    /// <summary>Reads CNVR from the bus-voltage register.</summary>
    public bool IsConversionReady => (ReadBusVoltageRegister() & ConversionReadyMask) != 0;

    /// <summary>Reads OVF from the bus-voltage register.</summary>
    public bool IsMathOverflow => (ReadBusVoltageRegister() & MathOverflowMask) != 0;

    /// <summary>
    /// Reads the INA219 Current register in amperes. Requires active calibration and throws
    /// rather than presenting a result as valid when the device reports OVF.
    /// </summary>
    public double ReadCurrentAmps()
    {
        double currentLsbAmps = _currentLsbAmps ?? throw new InvalidOperationException(
            "INA219 current is unavailable until calibration has been programmed.");
        ushort busRegister = ReadBusVoltageRegister();
        ThrowIfOverflow(busRegister);
        return ConvertCurrentAmps(ReadCurrentRegister(), currentLsbAmps);
    }

    /// <summary>
    /// Reads the INA219 Power register in watts. Requires active calibration and throws
    /// rather than presenting a result as valid when the device reports OVF.
    /// </summary>
    public double ReadPowerWatts()
    {
        double currentLsbAmps = _currentLsbAmps ?? throw new InvalidOperationException(
            "INA219 power is unavailable until calibration has been programmed.");
        ushort busRegister = ReadBusVoltageRegister();
        ThrowIfOverflow(busRegister);
        return ConvertPowerWatts(ReadPowerRegister(), currentLsbAmps);
    }

    /// <summary>Reads available voltage/status registers and calibrated current/power when valid.</summary>
    public Ina219Measurement ReadMeasurement()
    {
        ushort busRegister = ReadBusVoltageRegister();
        bool overflow = (busRegister & MathOverflowMask) != 0;
        bool calibrated = _currentLsbAmps.HasValue;
        double? currentAmps = null;
        double? powerWatts = null;

        if (calibrated && !overflow)
        {
            currentAmps = ConvertCurrentAmps(ReadCurrentRegister(), _currentLsbAmps!.Value);
            powerWatts = ConvertPowerWatts(ReadPowerRegister(), _currentLsbAmps.Value);
        }

        return new Ina219Measurement(
            ConvertBusVoltageVolts(busRegister),
            ConvertShuntVoltageVolts(ReadShuntVoltageRegister()),
            currentAmps,
            powerWatts,
            (busRegister & ConversionReadyMask) != 0,
            overflow,
            calibrated);
    }

    /// <summary>Reissues the configured triggered mode to start a new conversion.</summary>
    public void TriggerConversion()
    {
        if (!IsTriggered(_operatingMode))
            throw new InvalidOperationException("The configured INA219 operating mode is not triggered.");

        WriteRegister(Ina219Register.Configuration, EncodeConfiguration(
            _busVoltageRange,
            _shuntPgaRange,
            _busAdcMode,
            _shuntAdcMode,
            _operatingMode));
    }

    /// <summary>
    /// Polls CNVR until a triggered conversion completes or the supplied timeout elapses.
    /// Polling interval and timeout are explicit; no conversion-time delay is guessed.
    /// </summary>
    public void WaitForConversion(TimeSpan timeout, TimeSpan pollingInterval)
    {
        if (!IsTriggered(_operatingMode))
            throw new InvalidOperationException("The configured INA219 operating mode is not triggered.");
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pollingInterval, TimeSpan.Zero);

        Stopwatch stopwatch = Stopwatch.StartNew();
        while (true)
        {
            if (IsConversionReady)
                return;

            if (stopwatch.Elapsed >= timeout)
                throw new TimeoutException($"INA219 at 0x{Address:X2} conversion did not complete within {timeout}.");

            TimeSpan remaining = timeout - stopwatch.Elapsed;
            Thread.Sleep(pollingInterval < remaining ? pollingInterval : remaining);
        }
    }

    /// <summary>Minimum Current_LSB in amperes per bit for the supplied maximum expected current.</summary>
    public static double CalculateMinimumCurrentLsb(double maximumExpectedCurrentAmps)
    {
        ValidatePositiveFinite(maximumExpectedCurrentAmps, nameof(maximumExpectedCurrentAmps));
        return maximumExpectedCurrentAmps / 32768.0;
    }

    /// <summary>Calculates Calibration = trunc(0.04096 / (Current_LSB * Rshunt)).</summary>
    public static ushort CalculateCalibration(double shuntResistanceOhms, double currentLsbAmps)
    {
        ValidatePositiveFinite(shuntResistanceOhms, nameof(shuntResistanceOhms));
        ValidatePositiveFinite(currentLsbAmps, nameof(currentLsbAmps));

        double calibration = Math.Truncate(CalibrationNumerator / (currentLsbAmps * shuntResistanceOhms));
        if (!double.IsFinite(calibration) || calibration is < 1 or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(currentLsbAmps), "Calculated INA219 calibration must be in the range 1-65535.");

        ushort calibrationRegister = (ushort)((ushort)calibration & CalibrationUsedBitsMask);
        if (calibrationRegister == 0)
            throw new ArgumentOutOfRangeException(nameof(currentLsbAmps), "Calculated INA219 calibration must be nonzero after clearing unused bit 0.");

        return calibrationRegister;
    }

    /// <summary>Converts a signed raw shunt register value to volts (10 microvolts per bit).</summary>
    public static double ConvertShuntVoltageVolts(short rawValue) => rawValue * ShuntVoltageVoltsPerBit;

    /// <summary>Converts a bus register value to volts, ignoring its low three non-voltage bits.</summary>
    public static double ConvertBusVoltageVolts(ushort registerValue)
    {
        ushort busRaw = (ushort)((registerValue & BusVoltageDataMask) >> 3);
        return busRaw * BusVoltageVoltsPerBit;
    }

    /// <summary>Converts a signed current-register value to amperes using its calibration Current_LSB.</summary>
    public static double ConvertCurrentAmps(short rawValue, double currentLsbAmps)
    {
        ValidatePositiveFinite(currentLsbAmps, nameof(currentLsbAmps));
        return rawValue * currentLsbAmps;
    }

    /// <summary>Converts the unsigned power-register value to watts (Power_LSB = 20 * Current_LSB).</summary>
    public static double ConvertPowerWatts(ushort rawValue, double currentLsbAmps)
    {
        ValidatePositiveFinite(currentLsbAmps, nameof(currentLsbAmps));
        return rawValue * (20 * currentLsbAmps);
    }

    /// <summary>Encodes INA219 configuration fields; RST and reserved bit 14 are always zero.</summary>
    public static ushort EncodeConfiguration(
        Ina219BusVoltageRange busVoltageRange,
        Ina219ShuntPgaRange shuntPgaRange,
        Ina219AdcMode busAdcMode,
        Ina219AdcMode shuntAdcMode,
        Ina219OperatingMode operatingMode)
    {
        ValidateConfiguration(busVoltageRange, shuntPgaRange, busAdcMode, shuntAdcMode, operatingMode);
        return (ushort)(
            ((ushort)busVoltageRange << 13) |
            ((ushort)shuntPgaRange << 11) |
            ((ushort)busAdcMode << 7) |
            ((ushort)shuntAdcMode << 3) |
            (ushort)operatingMode);
    }

    private void ConfigureCalibration(double shuntResistanceOhms, double currentLsbAmps)
    {
        ushort calibration = CalculateCalibration(shuntResistanceOhms, currentLsbAmps);
        WriteRegister(Ina219Register.Calibration, calibration);
        _calibrationValue = calibration;
        _currentLsbAmps = currentLsbAmps;
    }

    private void WriteConfiguration(
        Ina219BusVoltageRange busVoltageRange,
        Ina219ShuntPgaRange shuntPgaRange,
        Ina219AdcMode busAdcMode,
        Ina219AdcMode shuntAdcMode,
        Ina219OperatingMode operatingMode)
    {
        ushort value = EncodeConfiguration(busVoltageRange, shuntPgaRange, busAdcMode, shuntAdcMode, operatingMode);
        WriteRegister(Ina219Register.Configuration, value);
        _busVoltageRange = busVoltageRange;
        _shuntPgaRange = shuntPgaRange;
        _busAdcMode = busAdcMode;
        _shuntAdcMode = shuntAdcMode;
        _operatingMode = operatingMode;
    }

    private ushort ReadRegister(Ina219Register register)
    {
        try
        {
            byte[] response = _bridge.WriteRead(Address, [(byte)register], 2);
            return (ushort)((response[0] << 8) | response[1]);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or TimeoutException or Ft260Exception)
        {
            throw new Ina219CommunicationException(Address, register, "read", exception);
        }
    }

    private void WriteRegister(Ina219Register register, ushort value)
    {
        try
        {
            _bridge.Write(Address, [(byte)register, (byte)(value >> 8), (byte)value]);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or TimeoutException or Ft260Exception)
        {
            throw new Ina219CommunicationException(Address, register, "write", exception);
        }
    }

    private void ThrowIfOverflow(ushort busRegister)
    {
        if ((busRegister & MathOverflowMask) != 0)
            throw new InvalidOperationException($"INA219 at 0x{Address:X2} reports math overflow; current/power data is not valid.");
    }

    private static bool IsTriggered(Ina219OperatingMode mode) => mode is
        Ina219OperatingMode.ShuntVoltageTriggered or
        Ina219OperatingMode.BusVoltageTriggered or
        Ina219OperatingMode.ShuntAndBusTriggered;

    private static void ValidateConfiguration(
        Ina219BusVoltageRange busVoltageRange,
        Ina219ShuntPgaRange shuntPgaRange,
        Ina219AdcMode busAdcMode,
        Ina219AdcMode shuntAdcMode,
        Ina219OperatingMode operatingMode)
    {
        if (!Enum.IsDefined(busVoltageRange))
            throw new ArgumentOutOfRangeException(nameof(busVoltageRange));
        if (!Enum.IsDefined(shuntPgaRange))
            throw new ArgumentOutOfRangeException(nameof(shuntPgaRange));
        if (!IsSupportedAdcMode(busAdcMode))
            throw new ArgumentOutOfRangeException(nameof(busAdcMode));
        if (!IsSupportedAdcMode(shuntAdcMode))
            throw new ArgumentOutOfRangeException(nameof(shuntAdcMode));
        if (!Enum.IsDefined(operatingMode))
            throw new ArgumentOutOfRangeException(nameof(operatingMode));
    }

    private static bool IsSupportedAdcMode(Ina219AdcMode mode) => mode is
        Ina219AdcMode.Bits9 or Ina219AdcMode.Bits10 or Ina219AdcMode.Bits11 or Ina219AdcMode.Bits12 or
        Ina219AdcMode.Samples2 or Ina219AdcMode.Samples4 or Ina219AdcMode.Samples8 or
        Ina219AdcMode.Samples16 or Ina219AdcMode.Samples32 or Ina219AdcMode.Samples64 or Ina219AdcMode.Samples128;

    private static void ValidatePositiveFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(parameterName, "Value must be finite and greater than zero.");
    }
}
