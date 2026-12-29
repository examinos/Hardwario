using System.Diagnostics;
using FT260;
using FT260.Interfaces;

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

    private readonly IFt260I2c _i2c;
    private readonly Ft260I2cChannel? _i2cChannel;
    private Ina219BusVoltageRange _busVoltageRange = Ina219BusVoltageRange.Volts32;
    private Ina219ShuntPgaRange _shuntPgaRange = Ina219ShuntPgaRange.Millivolts320;
    private Ina219AdcMode _busAdcMode = Ina219AdcMode.Bits12;
    private Ina219AdcMode _shuntAdcMode = Ina219AdcMode.Bits12;
    private Ina219OperatingMode _operatingMode = Ina219OperatingMode.ShuntAndBusContinuous;
    private double? _currentLsbAmps;
    private ushort? _calibrationValue;

    /// <summary>Creates a driver for an INA219 at a 7-bit I2C address.</summary>
    public Ina219(
        IFt260I2c i2c,
        byte address = DefaultAddress,
        Ft260I2cChannel? i2cChannel = null)
    {
        _i2c = i2c ?? throw new ArgumentNullException(nameof(i2c));
        if (address is < MinimumAddress or > MaximumAddress)
            throw new ArgumentOutOfRangeException(nameof(address), "INA219 address must be in the range 0x40-0x4F.");

        Address = address;
        _i2cChannel = i2cChannel;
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

    /// <summary>Reads the configuration as named setting flags.</summary>
    public Ina219ConfigurationFlags ReadConfigurationFlags() =>
        DecodeConfigurationFlags(ReadConfigurationRegister());

    /// <summary>Writes a complete configuration assembled from named setting flags.</summary>
    /// <param name="configuration">Exactly one choice from each setting group.</param>
    /// <exception cref="ArgumentException">A setting group is missing or has multiple choices.</exception>
    public void WriteConfigurationFlags(Ina219ConfigurationFlags configuration)
    {
        ValidateCompleteConfigurationFlags(configuration);
        var decoded = DecodeConfigurationOptions(configuration);
        ushort registerValue = EncodeConfiguration(
            decoded.BusVoltageRange,
            decoded.ShuntPgaRange,
            decoded.BusAdcMode,
            decoded.ShuntAdcMode,
            decoded.OperatingMode);

        WriteRegister(Ina219Register.Configuration, registerValue);
        _busVoltageRange = decoded.BusVoltageRange;
        _shuntPgaRange = decoded.ShuntPgaRange;
        _busAdcMode = decoded.BusAdcMode;
        _shuntAdcMode = decoded.ShuntAdcMode;
        _operatingMode = decoded.OperatingMode;
    }

    /// <summary>Changes one or more configuration groups while preserving all unspecified settings.</summary>
    /// <remarks>This performs a read followed by a write; callers sharing the device must synchronize the complete update.</remarks>
    /// <param name="changes">One named choice for each group to change; unspecified groups are preserved.</param>
    /// <exception cref="ArgumentException">A changed group has multiple choices, or no group was specified.</exception>
    public void UpdateConfigurationFlags(Ina219ConfigurationFlags changes)
    {
        ValidateConfigurationFlagChanges(changes);
        Ina219ConfigurationFlags current = ReadConfigurationFlags();
        Ina219ConfigurationFlags updated = ReplaceConfigurationGroups(current, changes);
        WriteConfigurationFlags(updated);
    }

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

    private static Ina219ConfigurationFlags DecodeConfigurationFlags(ushort registerValue)
    {
        var options = DecodeConfigurationOptions(
            (Ina219BusVoltageRange)((registerValue >> 13) & 0x01),
            (Ina219ShuntPgaRange)((registerValue >> 11) & 0x03),
            (Ina219AdcMode)((registerValue >> 7) & 0x0F),
            (Ina219AdcMode)((registerValue >> 3) & 0x0F),
            (Ina219OperatingMode)(registerValue & 0x07));
        return options;
    }

    private static Ina219ConfigurationFlags DecodeConfigurationOptions(
        Ina219BusVoltageRange busVoltageRange,
        Ina219ShuntPgaRange shuntPgaRange,
        Ina219AdcMode busAdcMode,
        Ina219AdcMode shuntAdcMode,
        Ina219OperatingMode operatingMode) =>
        GetBusVoltageRangeFlag(busVoltageRange) |
        GetShuntPgaRangeFlag(shuntPgaRange) |
        GetBusAdcModeFlag(busAdcMode) |
        GetShuntAdcModeFlag(shuntAdcMode) |
        GetOperatingModeFlag(operatingMode);

    private static (Ina219BusVoltageRange BusVoltageRange,
        Ina219ShuntPgaRange ShuntPgaRange,
        Ina219AdcMode BusAdcMode,
        Ina219AdcMode ShuntAdcMode,
        Ina219OperatingMode OperatingMode) DecodeConfigurationOptions(Ina219ConfigurationFlags configuration)
    {
        ValidateCompleteConfigurationFlags(configuration);
        return (
            (configuration & Ina219ConfigurationFlags.BusVoltageRangeMask) switch
            {
                Ina219ConfigurationFlags.BusVoltageRange16V => Ina219BusVoltageRange.Volts16,
                Ina219ConfigurationFlags.BusVoltageRange32V => Ina219BusVoltageRange.Volts32,
                _ => throw new ArgumentException("Invalid bus voltage range flag.", nameof(configuration))
            },
            (configuration & Ina219ConfigurationFlags.ShuntPgaRangeMask) switch
            {
                Ina219ConfigurationFlags.ShuntPgaRange40mV => Ina219ShuntPgaRange.Millivolts40,
                Ina219ConfigurationFlags.ShuntPgaRange80mV => Ina219ShuntPgaRange.Millivolts80,
                Ina219ConfigurationFlags.ShuntPgaRange160mV => Ina219ShuntPgaRange.Millivolts160,
                Ina219ConfigurationFlags.ShuntPgaRange320mV => Ina219ShuntPgaRange.Millivolts320,
                _ => throw new ArgumentException("Invalid shunt PGA range flag.", nameof(configuration))
            },
            GetBusAdcMode(configuration),
            GetShuntAdcMode(configuration),
            GetOperatingMode(configuration));
    }

    private static Ina219AdcMode GetBusAdcMode(Ina219ConfigurationFlags configuration) =>
        (configuration & Ina219ConfigurationFlags.BusAdcModeMask) switch
        {
            Ina219ConfigurationFlags.BusAdcBits9 => Ina219AdcMode.Bits9,
            Ina219ConfigurationFlags.BusAdcBits10 => Ina219AdcMode.Bits10,
            Ina219ConfigurationFlags.BusAdcBits11 => Ina219AdcMode.Bits11,
            Ina219ConfigurationFlags.BusAdcBits12 => Ina219AdcMode.Bits12,
            Ina219ConfigurationFlags.BusAdcSamples2 => Ina219AdcMode.Samples2,
            Ina219ConfigurationFlags.BusAdcSamples4 => Ina219AdcMode.Samples4,
            Ina219ConfigurationFlags.BusAdcSamples8 => Ina219AdcMode.Samples8,
            Ina219ConfigurationFlags.BusAdcSamples16 => Ina219AdcMode.Samples16,
            Ina219ConfigurationFlags.BusAdcSamples32 => Ina219AdcMode.Samples32,
            Ina219ConfigurationFlags.BusAdcSamples64 => Ina219AdcMode.Samples64,
            Ina219ConfigurationFlags.BusAdcSamples128 => Ina219AdcMode.Samples128,
            _ => throw new ArgumentException("Invalid bus ADC mode flag.", nameof(configuration))
        };

    private static Ina219AdcMode GetShuntAdcMode(Ina219ConfigurationFlags configuration) =>
        (configuration & Ina219ConfigurationFlags.ShuntAdcModeMask) switch
        {
            Ina219ConfigurationFlags.ShuntAdcBits9 => Ina219AdcMode.Bits9,
            Ina219ConfigurationFlags.ShuntAdcBits10 => Ina219AdcMode.Bits10,
            Ina219ConfigurationFlags.ShuntAdcBits11 => Ina219AdcMode.Bits11,
            Ina219ConfigurationFlags.ShuntAdcBits12 => Ina219AdcMode.Bits12,
            Ina219ConfigurationFlags.ShuntAdcSamples2 => Ina219AdcMode.Samples2,
            Ina219ConfigurationFlags.ShuntAdcSamples4 => Ina219AdcMode.Samples4,
            Ina219ConfigurationFlags.ShuntAdcSamples8 => Ina219AdcMode.Samples8,
            Ina219ConfigurationFlags.ShuntAdcSamples16 => Ina219AdcMode.Samples16,
            Ina219ConfigurationFlags.ShuntAdcSamples32 => Ina219AdcMode.Samples32,
            Ina219ConfigurationFlags.ShuntAdcSamples64 => Ina219AdcMode.Samples64,
            Ina219ConfigurationFlags.ShuntAdcSamples128 => Ina219AdcMode.Samples128,
            _ => throw new ArgumentException("Invalid shunt ADC mode flag.", nameof(configuration))
        };

    private static Ina219OperatingMode GetOperatingMode(Ina219ConfigurationFlags configuration) =>
        (configuration & Ina219ConfigurationFlags.OperatingModeMask) switch
        {
            Ina219ConfigurationFlags.OperatingModePowerDown => Ina219OperatingMode.PowerDown,
            Ina219ConfigurationFlags.OperatingModeShuntVoltageTriggered => Ina219OperatingMode.ShuntVoltageTriggered,
            Ina219ConfigurationFlags.OperatingModeBusVoltageTriggered => Ina219OperatingMode.BusVoltageTriggered,
            Ina219ConfigurationFlags.OperatingModeShuntAndBusTriggered => Ina219OperatingMode.ShuntAndBusTriggered,
            Ina219ConfigurationFlags.OperatingModeAdcOff => Ina219OperatingMode.AdcOff,
            Ina219ConfigurationFlags.OperatingModeShuntVoltageContinuous => Ina219OperatingMode.ShuntVoltageContinuous,
            Ina219ConfigurationFlags.OperatingModeBusVoltageContinuous => Ina219OperatingMode.BusVoltageContinuous,
            Ina219ConfigurationFlags.OperatingModeShuntAndBusContinuous => Ina219OperatingMode.ShuntAndBusContinuous,
            _ => throw new ArgumentException("Invalid operating mode flag.", nameof(configuration))
        };

    private static Ina219ConfigurationFlags ReplaceConfigurationGroups(
        Ina219ConfigurationFlags current,
        Ina219ConfigurationFlags changes)
    {
        Ina219ConfigurationFlags updated = current;
        updated = ReplaceGroup(updated, changes, Ina219ConfigurationFlags.BusVoltageRangeMask);
        updated = ReplaceGroup(updated, changes, Ina219ConfigurationFlags.ShuntPgaRangeMask);
        updated = ReplaceGroup(updated, changes, Ina219ConfigurationFlags.BusAdcModeMask);
        updated = ReplaceGroup(updated, changes, Ina219ConfigurationFlags.ShuntAdcModeMask);
        updated = ReplaceGroup(updated, changes, Ina219ConfigurationFlags.OperatingModeMask);
        return updated;
    }

    private static Ina219ConfigurationFlags ReplaceGroup(
        Ina219ConfigurationFlags current,
        Ina219ConfigurationFlags changes,
        Ina219ConfigurationFlags groupMask)
    {
        Ina219ConfigurationFlags groupChange = changes & groupMask;
        return groupChange == Ina219ConfigurationFlags.None
            ? current
            : (current & ~groupMask) | groupChange;
    }

    private static void ValidateConfigurationFlagChanges(Ina219ConfigurationFlags changes)
    {
        if ((changes & ~Ina219ConfigurationFlags.All) != 0 || changes == Ina219ConfigurationFlags.None)
            throw new ArgumentException("Specify one or more valid INA219 configuration choices.", nameof(changes));

        ValidateOptionalSingleChoice(changes, Ina219ConfigurationFlags.BusVoltageRangeMask, nameof(changes));
        ValidateOptionalSingleChoice(changes, Ina219ConfigurationFlags.ShuntPgaRangeMask, nameof(changes));
        ValidateOptionalSingleChoice(changes, Ina219ConfigurationFlags.BusAdcModeMask, nameof(changes));
        ValidateOptionalSingleChoice(changes, Ina219ConfigurationFlags.ShuntAdcModeMask, nameof(changes));
        ValidateOptionalSingleChoice(changes, Ina219ConfigurationFlags.OperatingModeMask, nameof(changes));
    }

    private static void ValidateCompleteConfigurationFlags(Ina219ConfigurationFlags configuration)
    {
        if ((configuration & ~Ina219ConfigurationFlags.All) != 0)
            throw new ArgumentException("Configuration contains unsupported flags.", nameof(configuration));

        ValidateRequiredSingleChoice(configuration, Ina219ConfigurationFlags.BusVoltageRangeMask, nameof(configuration));
        ValidateRequiredSingleChoice(configuration, Ina219ConfigurationFlags.ShuntPgaRangeMask, nameof(configuration));
        ValidateRequiredSingleChoice(configuration, Ina219ConfigurationFlags.BusAdcModeMask, nameof(configuration));
        ValidateRequiredSingleChoice(configuration, Ina219ConfigurationFlags.ShuntAdcModeMask, nameof(configuration));
        ValidateRequiredSingleChoice(configuration, Ina219ConfigurationFlags.OperatingModeMask, nameof(configuration));
    }

    private static void ValidateRequiredSingleChoice(
        Ina219ConfigurationFlags configuration,
        Ina219ConfigurationFlags groupMask,
        string parameterName)
    {
        if (!IsSingleFlag(configuration & groupMask))
            throw new ArgumentException("Configuration must contain exactly one choice from every setting group.", parameterName);
    }

    private static void ValidateOptionalSingleChoice(
        Ina219ConfigurationFlags configuration,
        Ina219ConfigurationFlags groupMask,
        string parameterName)
    {
        Ina219ConfigurationFlags choice = configuration & groupMask;
        if (choice != Ina219ConfigurationFlags.None && !IsSingleFlag(choice))
            throw new ArgumentException("Specify at most one choice from each setting group.", parameterName);
    }

    private static bool IsSingleFlag(Ina219ConfigurationFlags value)
    {
        ulong bits = (ulong)value;
        return bits != 0 && (bits & (bits - 1)) == 0;
    }

    private static Ina219ConfigurationFlags GetBusVoltageRangeFlag(Ina219BusVoltageRange value) => value switch
    {
        Ina219BusVoltageRange.Volts16 => Ina219ConfigurationFlags.BusVoltageRange16V,
        Ina219BusVoltageRange.Volts32 => Ina219ConfigurationFlags.BusVoltageRange32V,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    private static Ina219ConfigurationFlags GetShuntPgaRangeFlag(Ina219ShuntPgaRange value) => value switch
    {
        Ina219ShuntPgaRange.Millivolts40 => Ina219ConfigurationFlags.ShuntPgaRange40mV,
        Ina219ShuntPgaRange.Millivolts80 => Ina219ConfigurationFlags.ShuntPgaRange80mV,
        Ina219ShuntPgaRange.Millivolts160 => Ina219ConfigurationFlags.ShuntPgaRange160mV,
        Ina219ShuntPgaRange.Millivolts320 => Ina219ConfigurationFlags.ShuntPgaRange320mV,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    private static Ina219ConfigurationFlags GetBusAdcModeFlag(Ina219AdcMode value) => value switch
    {
        Ina219AdcMode.Bits9 => Ina219ConfigurationFlags.BusAdcBits9,
        Ina219AdcMode.Bits10 => Ina219ConfigurationFlags.BusAdcBits10,
        Ina219AdcMode.Bits11 => Ina219ConfigurationFlags.BusAdcBits11,
        Ina219AdcMode.Bits12 => Ina219ConfigurationFlags.BusAdcBits12,
        Ina219AdcMode.Samples2 => Ina219ConfigurationFlags.BusAdcSamples2,
        Ina219AdcMode.Samples4 => Ina219ConfigurationFlags.BusAdcSamples4,
        Ina219AdcMode.Samples8 => Ina219ConfigurationFlags.BusAdcSamples8,
        Ina219AdcMode.Samples16 => Ina219ConfigurationFlags.BusAdcSamples16,
        Ina219AdcMode.Samples32 => Ina219ConfigurationFlags.BusAdcSamples32,
        Ina219AdcMode.Samples64 => Ina219ConfigurationFlags.BusAdcSamples64,
        Ina219AdcMode.Samples128 => Ina219ConfigurationFlags.BusAdcSamples128,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    private static Ina219ConfigurationFlags GetShuntAdcModeFlag(Ina219AdcMode value) => value switch
    {
        Ina219AdcMode.Bits9 => Ina219ConfigurationFlags.ShuntAdcBits9,
        Ina219AdcMode.Bits10 => Ina219ConfigurationFlags.ShuntAdcBits10,
        Ina219AdcMode.Bits11 => Ina219ConfigurationFlags.ShuntAdcBits11,
        Ina219AdcMode.Bits12 => Ina219ConfigurationFlags.ShuntAdcBits12,
        Ina219AdcMode.Samples2 => Ina219ConfigurationFlags.ShuntAdcSamples2,
        Ina219AdcMode.Samples4 => Ina219ConfigurationFlags.ShuntAdcSamples4,
        Ina219AdcMode.Samples8 => Ina219ConfigurationFlags.ShuntAdcSamples8,
        Ina219AdcMode.Samples16 => Ina219ConfigurationFlags.ShuntAdcSamples16,
        Ina219AdcMode.Samples32 => Ina219ConfigurationFlags.ShuntAdcSamples32,
        Ina219AdcMode.Samples64 => Ina219ConfigurationFlags.ShuntAdcSamples64,
        Ina219AdcMode.Samples128 => Ina219ConfigurationFlags.ShuntAdcSamples128,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    private static Ina219ConfigurationFlags GetOperatingModeFlag(Ina219OperatingMode value) => value switch
    {
        Ina219OperatingMode.PowerDown => Ina219ConfigurationFlags.OperatingModePowerDown,
        Ina219OperatingMode.ShuntVoltageTriggered => Ina219ConfigurationFlags.OperatingModeShuntVoltageTriggered,
        Ina219OperatingMode.BusVoltageTriggered => Ina219ConfigurationFlags.OperatingModeBusVoltageTriggered,
        Ina219OperatingMode.ShuntAndBusTriggered => Ina219ConfigurationFlags.OperatingModeShuntAndBusTriggered,
        Ina219OperatingMode.AdcOff => Ina219ConfigurationFlags.OperatingModeAdcOff,
        Ina219OperatingMode.ShuntVoltageContinuous => Ina219ConfigurationFlags.OperatingModeShuntVoltageContinuous,
        Ina219OperatingMode.BusVoltageContinuous => Ina219ConfigurationFlags.OperatingModeBusVoltageContinuous,
        Ina219OperatingMode.ShuntAndBusContinuous => Ina219ConfigurationFlags.OperatingModeShuntAndBusContinuous,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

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
            return _i2c.ReadRegister16(_i2cChannel, Address, (byte)register);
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
            _i2c.WriteRegister16(_i2cChannel, Address, (byte)register, value);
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
