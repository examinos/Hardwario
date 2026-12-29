using FT260;
using FT260.Interfaces;
using FT260.Types;
using INA219;

namespace INA219.Tests;

[TestClass]
public sealed class Ina219BehaviorTests
{
    [TestMethod]
    public void ConfigurationAndRegisterWritesUseMsbFirstByteOrder()
    {
        var transport = new FakeI2cTransport();
        var monitor = new Ina219(transport);

        monitor.InitializeWithCurrentLsb(0.002, 0.001);

        CollectionAssert.AreEqual(new byte[] { 0x05, 0x50, 0x00 }, transport.Writes[0].Data);
        CollectionAssert.AreEqual(new byte[] { 0x00, 0x39, 0x9F }, transport.Writes[1].Data);
        Assert.AreEqual((ushort)0x5000, Ina219.CalculateCalibration(0.002, 0.001));
    }

    [TestMethod]
    public void RegisterReadReconstructsMsbFirstValue()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x39, 0x9F]);
        var monitor = new Ina219(transport);

        ushort value = monitor.ReadBusVoltageRegister();

        Assert.AreEqual((ushort)0x399F, value);
        Assert.AreEqual((byte)0x40, transport.ReadAddresses.Single());
        CollectionAssert.AreEqual(new byte[] { 0x02 }, transport.RegisterSelectors.Single());
    }

    [TestMethod]
    public void ShuntVoltageConversionPreservesSignedValues()
    {
        Assert.AreEqual(10e-6, Ina219.ConvertShuntVoltageVolts(1), 1e-12);
        Assert.AreEqual(0, Ina219.ConvertShuntVoltageVolts(0), 0);
        Assert.AreEqual(-10e-6, Ina219.ConvertShuntVoltageVolts(-1), 1e-12);
    }

    [TestMethod]
    public void BusVoltageConversionIgnoresStatusBits()
    {
        const ushort measurement = 0x5D98;
        double expected = (measurement >> 3) * 0.004;

        Assert.AreEqual(expected, Ina219.ConvertBusVoltageVolts(measurement), 1e-12);
        Assert.AreEqual(
            Ina219.ConvertBusVoltageVolts((ushort)(measurement & 0xFFF8)),
            Ina219.ConvertBusVoltageVolts((ushort)(measurement | 0x0007)),
            0);
    }

    [TestMethod]
    public void DatasheetReferenceExampleConvertsBusCurrentAndPower()
    {
        Assert.AreEqual(11.98, Ina219.ConvertBusVoltageVolts(0x5D98), 0.001);
        Assert.AreEqual(10.0, Ina219.ConvertCurrentAmps(0x2710, 0.001), 1e-12);
        Assert.AreEqual(119.8, Ina219.ConvertPowerWatts(0x1766, 0.001), 1e-12);
    }

    [TestMethod]
    public void ConfigurationEncodingMatchesPowerOnDefaults()
    {
        ushort configuration = Ina219.EncodeConfiguration(
            Ina219BusVoltageRange.Volts32,
            Ina219ShuntPgaRange.Millivolts320,
            Ina219AdcMode.Bits12,
            Ina219AdcMode.Bits12,
            Ina219OperatingMode.ShuntAndBusContinuous);

        Assert.AreEqual(Ina219.PowerOnConfiguration, configuration);
        Assert.AreEqual((ushort)0, (ushort)(configuration & 0xC000));
    }

    [TestMethod]
    public void ReadConfigurationFlagsDecodesEveryNamedDefaultSetting()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x39, 0x9F]);
        var monitor = new Ina219(transport);

        Ina219ConfigurationFlags flags = monitor.ReadConfigurationFlags();

        Assert.AreEqual(
            Ina219ConfigurationFlags.BusVoltageRange32V |
            Ina219ConfigurationFlags.ShuntPgaRange320mV |
            Ina219ConfigurationFlags.BusAdcBits12 |
            Ina219ConfigurationFlags.ShuntAdcBits12 |
            Ina219ConfigurationFlags.OperatingModeShuntAndBusContinuous,
            flags);
        StringAssert.Contains(flags.ToString(), nameof(Ina219ConfigurationFlags.BusVoltageRange32V));
        StringAssert.Contains(flags.ToString(), nameof(Ina219ConfigurationFlags.ShuntPgaRange320mV));
    }

    [TestMethod]
    public void WriteConfigurationFlagsEncodesNamedSettingsWithoutRawBitValues()
    {
        var transport = new FakeI2cTransport();
        var monitor = new Ina219(transport);
        Ina219ConfigurationFlags flags =
            Ina219ConfigurationFlags.BusVoltageRange16V |
            Ina219ConfigurationFlags.ShuntPgaRange80mV |
            Ina219ConfigurationFlags.BusAdcBits10 |
            Ina219ConfigurationFlags.ShuntAdcSamples4 |
            Ina219ConfigurationFlags.OperatingModeShuntAndBusContinuous;

        monitor.WriteConfigurationFlags(flags);

        CollectionAssert.AreEqual(new byte[] { 0x00, 0x08, 0xD7 }, transport.Writes.Single().Data);
    }

    [TestMethod]
    public void UpdateConfigurationFlagsChangesSelectedGroupsAndPreservesTheRest()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x39, 0x9F]);
        var monitor = new Ina219(transport);

        monitor.UpdateConfigurationFlags(
            Ina219ConfigurationFlags.BusVoltageRange16V |
            Ina219ConfigurationFlags.ShuntPgaRange80mV);

        CollectionAssert.AreEqual(new byte[] { 0x00, 0x09, 0x9F }, transport.Writes.Single().Data);
    }

    [TestMethod]
    public void ConfigurationFlagWritesRejectMissingOrConflictingChoices()
    {
        var transport = new FakeI2cTransport();
        var monitor = new Ina219(transport);

        Assert.Throws<ArgumentException>(() => monitor.WriteConfigurationFlags(Ina219ConfigurationFlags.None));
        Assert.Throws<ArgumentException>(() => monitor.WriteConfigurationFlags(
            Ina219ConfigurationFlags.BusVoltageRange16V |
            Ina219ConfigurationFlags.BusVoltageRange32V |
            Ina219ConfigurationFlags.ShuntPgaRange80mV |
            Ina219ConfigurationFlags.BusAdcBits12 |
            Ina219ConfigurationFlags.ShuntAdcBits12 |
            Ina219ConfigurationFlags.OperatingModeShuntAndBusContinuous));
        Assert.AreEqual(0, transport.Writes.Count);
    }

    [TestMethod]
    public void CalibrationRejectsInvalidOrUnrepresentableValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Ina219.CalculateCalibration(0, 0.001));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ina219.CalculateCalibration(0.002, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ina219.CalculateCalibration(1e-9, 1e-9));
    }

    [TestMethod]
    public void ConstructorAcceptsOnlyIna219SevenBitAddressRange()
    {
        var transport = new FakeI2cTransport();

        Assert.AreEqual((byte)0x40, new Ina219(transport).Address);
        Assert.AreEqual((byte)0x4F, new Ina219(transport, 0x4F).Address);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Ina219(transport, 0x50));
    }
}

internal sealed class FakeI2cTransport : IFt260I2c
{
    private readonly object _sync = new();

    public List<(byte Address, byte[] Data)> Writes { get; } = [];
    public List<byte> ReadAddresses { get; } = [];
    public List<byte[]> RegisterSelectors { get; } = [];
    public List<Ft260I2cChannel> SelectedChannels { get; } = [];
    public Queue<byte[]> ReadResults { get; } = new();

    public void ResetI2c() { }

    public void SetI2cClock(int clockKhz) { }

    public Ft260I2cStatus GetI2cStatus() => throw new NotSupportedException();

    public byte[] ReadRawReport() => throw new NotSupportedException();

    public void WriteRawReport(ReadOnlySpan<byte> report) => throw new NotSupportedException();

    public void SelectChannel(Ft260I2cChannel channel)
    {
        lock (_sync)
            SelectedChannels.Add(channel);
    }

    public void WriteOnChannel(Ft260I2cChannel? channel, byte address, ReadOnlySpan<byte> data)
    {
        lock (_sync)
        {
            if (channel is { } selectedChannel)
                SelectedChannels.Add(selectedChannel);
            Writes.Add((address, data.ToArray()));
        }
    }

    public byte[] WriteReadOnChannel(
        Ft260I2cChannel? channel,
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength)
    {
        lock (_sync)
        {
            if (channel is { } selectedChannel)
                SelectedChannels.Add(selectedChannel);
            return ReadWriteCore(address, writeData);
        }
    }

    public byte[] Read(byte address, int length) => throw new NotSupportedException();

    public void Write(byte address, ReadOnlySpan<byte> data)
    {
        lock (_sync)
            Writes.Add((address, data.ToArray()));
    }

    public byte[] WriteRead(byte address, ReadOnlySpan<byte> writeData, int readLength)
    {
        lock (_sync)
            return ReadWriteCore(address, writeData);
    }

    private byte[] ReadWriteCore(byte address, ReadOnlySpan<byte> writeData)
    {
        ReadAddresses.Add(address);
        RegisterSelectors.Add(writeData.ToArray());
        return ReadResults.Dequeue();
    }
}
