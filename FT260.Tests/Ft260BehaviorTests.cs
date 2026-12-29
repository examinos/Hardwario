﻿using FT260.Interfaces;
using FT260.Reports;
using FT260.Types;
using HidSharp;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace FT260.Tests;

[TestClass]
public sealed class Ft260BehaviorTests
{
    [TestMethod]
    public void ReportCatalogCoversDocumentedReportIdFamilies()
    {
        Assert.IsTrue(Ft260Reports.IsKnownReportId(0xA0));
        Assert.IsTrue(Ft260Reports.IsKnownReportId(0xB1));
        Assert.IsTrue(Ft260Reports.IsKnownReportId(0xDF));
        Assert.IsTrue(Ft260Reports.IsKnownReportId(0xE2));
        Assert.IsTrue(Ft260Reports.IsKnownReportId(0xFE));
        Assert.IsFalse(Ft260Reports.IsKnownReportId(0xC1));
    }

    [TestMethod]
    public void I2cDriverReadsTypedFeatureReports()
    {
        var stream = new FakeHidStream();
        stream.FeatureResponses[0xA0] = [0xA0, 0x02, 0x60, 0x02, 0x00, .. new byte[59]];
        stream.FeatureResponses[0xA1] = [0xA1, 0x00, 0x01, 0x00, 0x01, 0x01, 0x04, .. new byte[57]];
        stream.FeatureResponses[0xB0] = [0xB0, 0x01, 0x02, 0x80, 0x80, .. new byte[59]];
        using var device = CreateDriver(stream);

        Ft260ChipVersion chipVersion = device.System.GetChipVersion();
        Ft260SystemStatus systemStatus = device.System.GetSystemStatus();
        Ft260GpioState gpioState = device.Gpio.GetGpioState();
        Ft260I2cStatus i2cStatus = device.I2c.GetI2cStatus();

        Assert.AreEqual((ushort)0x0260, chipVersion.PartNumber);
        Assert.AreEqual((byte)2, chipVersion.MinorVersion);
        Assert.AreEqual((byte)0, chipVersion.MajorVersion);
        Assert.AreEqual(Ft260SystemClock.Mhz24, systemStatus.Clock);
        Assert.AreEqual(Ft260GpioEx.GpioH, gpioState.ExtendedValues);
        Assert.AreEqual((ushort)100, i2cStatus.ClockKhz);
        CollectionAssert.AreEqual(new byte[] { 0xA0, 0xA1, 0xB0, 0xC0 }, stream.FeatureRequestIds.ToArray());
    }

    [TestMethod]
    public void LowLevelReportBuildersAndParsersUseDocumentedFields()
    {
        byte[] command = Ft260Reports.CreateSetUartModeReport(Ft260UartFlowControl.XonXoff);
        Assert.AreEqual(3, command.Length);
        CollectionAssert.AreEqual(new byte[] { 0xA1, 0x03, 0x03 }, command);

        byte[] i2cRequest = Ft260Reports.CreateI2cReadReport(
            0x60, Ft260I2cFlags.RepeatedStartAndStop, 0x1234);
        CollectionAssert.AreEqual(new byte[] { 0xC2, 0x60, 0x07, 0x34, 0x12 }, i2cRequest);

        byte[] i2cWrite = Ft260Reports.CreateI2cWriteReport(
            0x60, Ft260I2cFlags.StartAndStop, [0xAA, 0xBB]);
        CollectionAssert.AreEqual(new byte[] { 0xD0, 0x60, 0x06, 0x02, 0xAA, 0xBB }, i2cWrite[..6]);
        CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB },
            Ft260Reports.ParseI2cInputReport([0xD0, 0x02, 0xAA, 0xBB], 2));
        CollectionAssert.AreEqual(new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 },
            Ft260Reports.ParseI2cInputReport([0xD2, 0x05, 0x01, 0x02, 0x03, 0x04, 0x05], 5));
        Ft260Reports.ValidateI2cOutputReport(Ft260Reports.CreateI2cWriteReport(
            0x60, Ft260I2cFlags.StartAndStop, [0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09]));
        Assert.Throws<Ft260Exception>(() =>
            Ft260Reports.ParseI2cInputReport([0xD0, 0x05, 0x01, 0x02, 0x03, 0x04, 0x05], 5));

        byte[] uartWrite = Ft260Reports.CreateUartWriteReport([0x31, 0x32]);
        CollectionAssert.AreEqual(new byte[] { 0xF0, 0x02, 0x31, 0x32, 0x00, 0x00 }, uartWrite);
        CollectionAssert.AreEqual(new byte[] { 0x31, 0x32 },
            Ft260Reports.ParseUartInputReport(uartWrite));
    }

    [TestMethod]
    public void FeatureReportParsersExposeSystemGpioI2cAndUartFields()
    {
        byte[] system = new byte[64];
        system[0] = 0xA1;
        system[1] = 3;
        system[2] = 2;
        system[4] = 1;
        system[5] = 1;
        system[6] = 3;
        system[8] = 4;
        system[9] = 3;
        system[10] = 5;
        system[13] = 0x0B;
        system[14] = 1;
        Ft260SystemStatus systemStatus = Ft260Reports.ParseSystemStatus(system);
        Assert.AreEqual(Ft260ChipMode.Dcnf0 | Ft260ChipMode.Dcnf1, systemStatus.ChipMode);
        Assert.AreEqual(Ft260SystemClock.Mhz48, systemStatus.Clock);
        Assert.IsTrue(systemStatus.Ready);
        Assert.IsTrue(systemStatus.I2cEnabled);
        Assert.AreEqual(Ft260UartFlowControl.XonXoff, systemStatus.UartMode);
        Assert.AreEqual(Ft260Gpio2Function.TransmitLed, systemStatus.Gpio2Function);
        Assert.AreEqual(Ft260GpioAFunction.TransmitActive, systemStatus.GpioAFunction);
        Assert.AreEqual(Ft260GpioGFunction.ReceiveLed, systemStatus.GpioGFunction);
        Assert.AreEqual(Ft260InterruptTriggerCondition.LevelLow, systemStatus.InterruptTriggerCondition);
        Assert.AreEqual(Ft260InterruptLevelDuration.FiveMilliseconds, systemStatus.InterruptLevelDuration);
        Assert.IsTrue(systemStatus.PowerSavingEnabled);

        byte[] gpio = [0xB0, 0x01, 0x02, 0x80, 0x80];
        Ft260GpioState gpioState = Ft260Reports.ParseGpioState(gpio);
        Assert.AreEqual(Ft260GpioEx.GpioH, gpioState.ExtendedValues);
        Assert.AreEqual(Ft260GpioEx.GpioH, gpioState.ExtendedDirections);
        byte[] gpioOutput = Ft260Reports.CreateGpioWriteReport(gpioState with
        {
            ExtendedValues = Ft260GpioEx.GpioH | Ft260GpioEx.GpioA
        });
        Assert.AreEqual(5, gpioOutput.Length);
        Assert.AreEqual((byte)0x81, gpioOutput[3]);

        byte[] i2c = [0xC0, 0x61, 0x64, 0x00, 0x00];
        Ft260I2cStatus i2cStatus = Ft260Reports.ParseI2cStatus(i2c);
        Assert.IsTrue(i2cStatus.ControllerBusy);
        Assert.AreEqual((ushort)100, i2cStatus.ClockKhz);

        byte[] uart = [0xE0, 0x04, 0x80, 0x25, 0x00, 0x00, 0x08, 0x02, 0x00, 0x01];
        Ft260UartSettings uartStatus = Ft260Reports.ParseUartSettings(uart);
        Assert.AreEqual((uint)9600, uartStatus.BaudRate);
        Assert.AreEqual(Ft260UartParity.Even, uartStatus.Parity);
        Assert.IsTrue(uartStatus.Breaking);

        Ft260UartDcdRiStatus modemStatus = Ft260Reports.ParseUartDcdRiStatus([0xE2, 0x03]);
        Assert.IsTrue((modemStatus & Ft260UartDcdRiStatus.Dcd) != 0);
        Assert.IsTrue((modemStatus & Ft260UartDcdRiStatus.Ri) != 0);

        Ft260UartInterruptStatus interrupt = Ft260Reports.ParseUartInterruptStatus([0xB1, 0x01, 0x0F]);
        Assert.IsTrue(interrupt.ExternalInterrupt);
        Assert.IsTrue(interrupt.DcdInterrupt);
        Assert.IsTrue(interrupt.Dcd);
        Assert.IsTrue(interrupt.RingIndicatorInterrupt);
        Assert.IsTrue(interrupt.RingIndicator);
        Assert.Throws<Ft260Exception>(() => Ft260Reports.ParseSystemStatus([0xA1, .. new byte[14]]));
        Assert.Throws<Ft260Exception>(() => Ft260Reports.ParseI2cStatus([0xC0, 0, 0, 0]));
        Assert.Throws<Ft260Exception>(() => Ft260Reports.ParseUartInterruptStatus([0xB1, 0]));
    }

    [TestMethod]
    public void I2cDriverReadsSystemStatus()
    {
        var stream = new FakeHidStream();
        byte[] system = new byte[64];
        system[0] = 0xA1;
        system[4] = 1;
        system[5] = 1;
        system[6] = 4;
        stream.FeatureResponses[0xA1] = system;
        using var device = CreateDriver(stream);

        Ft260SystemStatus status = device.System.GetSystemStatus();

        Assert.IsTrue(status.Ready);
        Assert.IsTrue(status.I2cEnabled);
        Assert.AreEqual(Ft260UartFlowControl.NoFlowControl, status.UartMode);
    }

    [TestMethod]
    public void UartDriverReadsTypedStatusAndQueuesInterruptReports()
    {
        var stream = new FakeHidStream();
        byte[] system = new byte[26];
        system[0] = 0xA1;
        system[2] = 2;
        system[4] = 1;
        system[5] = 1;
        system[6] = 4;
        stream.FeatureResponses[0xA1] = system;
        stream.FeatureResponses[0xE0] = [0xE0, 0x04, 0x80, 0x25, 0, 0, 8, 0, 0, 0];
        stream.FeatureResponses[0xE2] = [0xE2, 0x03];
        stream.InputReports.Enqueue([0xB1, 0x01, 0x0F]);
        stream.InputReports.Enqueue([0xF0, 0x01, 0x42]);
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;
        driver.SetUartMode(Ft260UartFlowControl.XonXoff);

        Assert.AreEqual(Ft260UartFlowControl.NoFlowControl, driver.GetSystemStatus().UartMode);
        Assert.AreEqual((uint)9600, driver.GetUartSettings().BaudRate);
        Ft260UartDcdRiStatus modemStatus = driver.GetDcdRiStatus();
        Assert.IsTrue((modemStatus & Ft260UartDcdRiStatus.Dcd) != 0);
        Assert.IsTrue((modemStatus & Ft260UartDcdRiStatus.Ri) != 0);
        CollectionAssert.AreEqual(new byte[] { 0xA1, 0xE0, 0xE2 }, stream.FeatureRequestIds.ToArray());
        CollectionAssert.AreEqual(new byte[] { 0xA1, 0x03, 0x03, 0x00 }, stream.FeatureReports.Single()[..4]);
        Assert.AreEqual(1, driver.Read(new byte[1]));
        Assert.IsTrue(driver.TryReadInterruptStatus(out Ft260UartInterruptStatus? interrupt));
        Assert.IsNotNull(interrupt);
        Assert.IsTrue(interrupt.ExternalInterrupt);
        Assert.IsTrue(interrupt.DcdInterrupt);
        Assert.IsTrue(interrupt.Dcd);
        Assert.IsTrue(interrupt.RingIndicatorInterrupt);
        Assert.IsTrue(interrupt.RingIndicator);
        Assert.IsFalse(driver.TryReadInterruptStatus(out _));
    }

    [TestMethod]
    public void WriteDoesNotRetryByDefaultAfterTimeout()
    {
        var stream = new FakeHidStream();
        stream.WriteHandler = _ => throw new TimeoutException("simulated");
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        Assert.Throws<TimeoutException>(() => driver.Write(0x20, [0x01]));
        Assert.AreEqual(1, stream.WriteCount, "Default Write must not retry after timeout.");
    }

    [TestMethod]
    public void WriteUsesExactHidReportLengthAndSevenBitAddress()
    {
        var stream = new FakeHidStream();
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        driver.Write(0x60, [0x40, 0x80, 0x00]);

        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x60, 0x06, 0x03, 0x40, 0x80, 0x00 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void SelectChannelWritesTheMuxControlByteForEachBranch()
    {
        var stream = new FakeHidStream();
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        driver.SelectChannel(Ft260I2cChannel.Channel0);
        driver.SelectChannel(Ft260I2cChannel.Channel1);

        Assert.AreEqual(2, stream.OutputReports.Count);
        CollectionAssert.AreEqual(new byte[] { 0xD0, 0x70, 0x06, 0x01, 0x01 }, stream.OutputReports[0]);
        CollectionAssert.AreEqual(new byte[] { 0xD0, 0x70, 0x06, 0x01, 0x02 }, stream.OutputReports[1]);
    }

    [TestMethod]
    public void RegisterWriteSelectsMuxChannelWithTheRegisterTransfer()
    {
        var stream = new FakeHidStream();
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        IFt260I2cMemoryExtensions.WriteRegister16(
            driver,
            Ft260I2cChannel.Channel1,
            0x48,
            0x01,
            0x0180);

        Assert.AreEqual(2, stream.OutputReports.Count);
        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x70, 0x06, 0x01, 0x02 },
            stream.OutputReports[0]);
        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x48, 0x06, 0x03, 0x01, 0x01, 0x80 },
            stream.OutputReports[1]);
    }

    [TestMethod]
    public void RegisterReadSelectsMuxChannelAndDecodesBigEndianValue()
    {
        var stream = new FakeHidStream();
        stream.Statuses.Enqueue(0x20);
        stream.Statuses.Enqueue(0x60);
        stream.Statuses.Enqueue(0x20);
        stream.InputReports.Enqueue([0xD0, 0x02, 0x01, 0x90]);
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        ushort value = IFt260I2cMemoryExtensions.ReadRegister16(
            driver,
            Ft260I2cChannel.Channel1,
            0x48,
            0x00);

        Assert.AreEqual((ushort)0x0190, value);
        Assert.AreEqual(3, stream.OutputReports.Count);
        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x70, 0x06, 0x01, 0x02 },
            stream.OutputReports[0]);
        CollectionAssert.AreEqual(
            new byte[] { 0xC2, 0x48, 0x07, 0x02, 0x00 },
            stream.OutputReports[2]);
    }

    [TestMethod]
    public void SelectChannelRejectsUnsupportedEnumValue()
    {
        var stream = new FakeHidStream();
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        Assert.Throws<ArgumentOutOfRangeException>(() => driver.SelectChannel((Ft260I2cChannel)0x03));
        Assert.AreEqual(0, stream.OutputReports.Count);
    }

    [TestMethod]
    public void ReadUsesFiveByteHidRequestAndSevenBitAddress()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xD0, 0x03, 0x80, 0x00, 0x00]);
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        byte[] result = driver.Read(0x60, 3);

        CollectionAssert.AreEqual(new byte[] { 0x80, 0x00, 0x00 }, result);
        CollectionAssert.AreEqual(
            new byte[] { 0xC2, 0x60, 0x06, 0x03, 0x00 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void ReadReturnsRequestedBytes()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xD0, 0x03, 0x80, 0x00, 0xA5]);
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        byte[] result = driver.Read(0x60, 3);

        CollectionAssert.AreEqual(new byte[] { 0x80, 0x00, 0xA5 }, result);
        CollectionAssert.AreEqual(
            new byte[] { 0xC2, 0x60, 0x06, 0x03, 0x00 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void WriteReadIsAtomicAgainstConcurrentWrite()
    {
        using var firstWriteEntered = new ManualResetEventSlim();
        using var releaseFirstWrite = new ManualResetEventSlim();
        var stream = new FakeHidStream();
        stream.Statuses.Enqueue(0x40);
        stream.Statuses.Enqueue(0x20);
        stream.Statuses.Enqueue(0x20);
        stream.InputReports.Enqueue([0xD0, 0x01, 0xA5]);
        stream.WriteHandler = report =>
        {
            if (stream.WriteCount == 1 && report[0] >= 0xD0)
            {
                firstWriteEntered.Set();
                releaseFirstWrite.Wait(TimeSpan.FromSeconds(5));
            }
        };
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        Task<byte[]> combined = Task.Run(() => driver.WriteRead(0x20, [0x00], 1));
        Assert.IsTrue(firstWriteEntered.Wait(TimeSpan.FromSeconds(5)), "Combined transaction did not start.");

        Task concurrent = Task.Run(() => driver.Write(0x21, [0x02]));
        Thread.Sleep(100);
        Assert.AreEqual(1, stream.WriteCount, "Concurrent Write interleaved into WriteRead.");

        releaseFirstWrite.Set();
        CollectionAssert.AreEqual(new byte[] { 0xA5 }, combined.GetAwaiter().GetResult());
        concurrent.GetAwaiter().GetResult();
        Assert.AreEqual(3, stream.WriteCount, "Concurrent Write did not run after WriteRead completed.");
    }

    [TestMethod]
    public void TimeoutUpdatesOpenStreamAndSettingsAreValidated()
    {
        var stream = new FakeHidStream();
        using var device = CreateDriver(stream);

        device.TimeoutMs = 321;

        Assert.AreEqual(321, stream.ReadTimeout, "ReadTimeout was not updated immediately.");
        Assert.AreEqual(321, stream.WriteTimeout, "WriteTimeout was not updated immediately.");
        Assert.Throws<ArgumentOutOfRangeException>(() => device.TimeoutMs = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => device.I2c.PreTransferDelayMs = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => device.I2c.InitialClockKhz = 59);
        Assert.Throws<ArgumentOutOfRangeException>(() => device.I2c.InitialClockKhz = 3401);
    }

    [TestMethod]
    public void SetUartModeWritesRequestAndUpdatesConfiguration()
    {
        var stream = new FakeHidStream();
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;

        driver.SetUartMode(Ft260UartFlowControl.XonXoff);

        Assert.AreEqual(Ft260UartFlowControl.XonXoff, driver.Configuration.FlowControl);
        CollectionAssert.AreEqual(new byte[] { 0xA1, 0x03, 0x03, 0x00 }, stream.FeatureReports.Single()[..4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.SetUartMode((Ft260UartFlowControl)0xFF));
    }

    [TestMethod]
    public void RawI2cOutputRejectsMalformedReports()
    {
        var stream = new FakeHidStream();
        using var device = CreateDriver(stream);
        Ft260I2c driver = device.I2c;

        Assert.Throws<ArgumentException>(() => driver.WriteRawReport([0xC2, 0x60]));
        Assert.Throws<ArgumentException>(() => driver.WriteRawReport([0xD0, 0x60, 0x06, 0x05, 0x01]));
        Assert.AreEqual(0, stream.WriteCount);
    }

    [TestMethod]
    public void UartConfigurationWritesDefault115200EightNOneWithoutFlowControl()
    {
        var stream = new FakeHidStream();
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;

        Assert.AreEqual(Ft260UartConfiguration.Default, new Ft260UartConfiguration());
        driver.Configure(Ft260UartConfiguration.Default);

        byte[] report = stream.FeatureReports.Single();
        Assert.AreEqual(64, report.Length);
        CollectionAssert.AreEqual(
            new byte[] { 0xA1, 0x41, 0x04, 0x00, 0xC2, 0x01, 0x00, 0x08, 0x00, 0x00, 0x00 },
            report[..11]);
    }

    [TestMethod]
    public void UartConfigurationEncodesHardwareFlowControlAndFrameFormat()
    {
        var stream = new FakeHidStream();
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;
        var configuration = new Ft260UartConfiguration(
            9600,
            Ft260UartFlowControl.RtsCts,
            Ft260UartDataBits.Seven,
            Ft260UartParity.Even,
            Ft260UartStopBits.Two);

        driver.Configure(configuration);

        CollectionAssert.AreEqual(
            new byte[] { 0xA1, 0x41, 0x01, 0x80, 0x25, 0x00, 0x00, 0x07, 0x02, 0x02, 0x00 },
            stream.FeatureReports.Single()[..11]);
        Assert.AreEqual(configuration, driver.Configuration);
    }

    [TestMethod]
    public void UartRawWriteValidatesAndSendsOutputReport()
    {
        var stream = new FakeHidStream();
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;

        driver.WriteRawReport([0xF0, 0x01, 0x42, 0x00, 0x00, 0x00]);

        CollectionAssert.AreEqual(
            new byte[] { 0xF0, 0x01, 0x42, 0x00, 0x00, 0x00 },
            stream.OutputReports.Single());
        Assert.Throws<ArgumentException>(() => driver.WriteRawReport([0xF0, 0x05, 0x01]));
    }

    [TestMethod]
    public void UartWriteSplitsPayloadAtSixtyBytes()
    {
        var stream = new FakeHidStream();
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;
        byte[] payload = Enumerable.Range(0, 61).Select(value => (byte)value).ToArray();

        driver.Write(payload);

        Assert.AreEqual(2, stream.OutputReports.Count);
        Assert.AreEqual((byte)0xFE, stream.OutputReports[0][0]);
        Assert.AreEqual((byte)60, stream.OutputReports[0][1]);
        CollectionAssert.AreEqual(payload[..60], stream.OutputReports[0][2..]);
        CollectionAssert.AreEqual(new byte[] { 0xF0, 0x01, 60, 0x00, 0x00, 0x00 }, stream.OutputReports[1]);
    }

    [TestMethod]
    public void UartReadRetainsBytesNotCopiedToTheFirstBuffer()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xF0, 0x03, 0x10, 0x20, 0x30]);
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;
        byte[] first = new byte[2];
        byte[] second = new byte[2];

        Assert.AreEqual(2, driver.Read(first));
        Assert.AreEqual(1, driver.Read(second));
        CollectionAssert.AreEqual(new byte[] { 0x10, 0x20 }, first);
        Assert.AreEqual((byte)0x30, second[0]);
    }

    [TestMethod]
    public void UartReadReturnsAvailableReportPayloadWithoutBuffer()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xF0, 0x03, 0x10, 0x20, 0x30]);
        using var device = CreateUartDriver(stream);
        IFt260Uart uart = device.Uart;

        byte[] result = uart.Read();

        CollectionAssert.AreEqual(new byte[] { 0x10, 0x20, 0x30 }, result);
    }

    [TestMethod]
    public void UartReadRejectsMalformedInputReport()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xF0, 0x05, 0x01, 0x02]);
        using var device = CreateUartDriver(stream);

        Assert.Throws<Ft260Exception>(() => device.Uart.Read(new byte[8]));
    }

    [TestMethod]
    public void UartReadRejectsMalformedInterruptReport()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xB1, 0x01]);
        using var device = CreateUartDriver(stream);

        Assert.Throws<Ft260Exception>(() => device.Uart.Read(new byte[1]));
    }

    [TestMethod]
    public void UartWriteCanRunWhileReadWaitsForInput()
    {
        using var readStarted = new ManualResetEventSlim();
        using var releaseRead = new ManualResetEventSlim();
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xF0, 0x01, 0x42]);
        stream.ReadHandler = () =>
        {
            readStarted.Set();
            releaseRead.Wait();
        };
        using var device = CreateUartDriver(stream);
        Ft260Uart driver = device.Uart;

        Task<int> readTask = Task.Run(() => driver.Read(new byte[1]));
        Assert.IsTrue(readStarted.Wait(TimeSpan.FromSeconds(5)), "UART read did not start.");

        try
        {
            Task writeTask = Task.Run(() => driver.Write([0x24]));
            Assert.IsTrue(writeTask.Wait(TimeSpan.FromSeconds(1)), "UART write was blocked by the pending read.");
            writeTask.GetAwaiter().GetResult();
        }
        finally
        {
            releaseRead.Set();
        }

        Assert.AreEqual(1, readTask.GetAwaiter().GetResult());
        CollectionAssert.AreEqual(new byte[] { 0xF0, 0x01, 0x24, 0x00, 0x00, 0x00 }, stream.OutputReports.Single());
    }

    [TestMethod]
    public void UartConfigurationRejectsZeroBaudRate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Ft260(
            new FakeHidDevice(new FakeHidStream()),
            new FakeHidDevice(new FakeHidStream(), "fake-mi_01"),
            new Ft260UartConfiguration(BaudRate: 0)));
    }

    private static Ft260 CreateUartDriver(FakeHidStream stream)
    {
        var device = new Ft260(
            new FakeHidDevice(new FakeHidStream()),
            new FakeHidDevice(stream, "fake-mi_01"));
        AttachStream(device.Uart, "_transport", stream);
        return device;
    }

    private static Ft260 CreateDriver(FakeHidStream stream)
    {
        var device = new Ft260(
            new FakeHidDevice(stream),
            new FakeHidDevice(new FakeHidStream(), "fake-mi_01"));
        AttachStream(device, "_controlTransport", stream);
        device.I2c.PreTransferDelayMs = 0;
        return device;
    }

    private static void AttachStream(object owner, string transportFieldName, FakeHidStream stream)
    {
        object transport = owner.GetType()
            .GetField(transportFieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(owner)!;
        transport.GetType()
            .GetField("_stream", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(transport, stream);
    }
}

sealed class FakeHidDevice(FakeHidStream stream, string devicePath = "fake-mi_00") : HidDevice
{
    public override string DevicePath => devicePath;
    public override int ProductID => Ft260.DefaultPid;
    public override int VendorID => Ft260.DefaultVid;
    public override int ReleaseNumberBcd => 0x0100;
    public override int GetMaxFeatureReportLength() => 64;
    public override int GetMaxInputReportLength() => 64;
    public override int GetMaxOutputReportLength() => 64;
    public override string GetFileSystemName() => DevicePath;
    protected override DeviceStream OpenDeviceDirectly(OpenConfiguration openConfig) => stream;
}

sealed class FakeHidStream : HidStream
{
    private int _readTimeout = 1000;
    private int _writeTimeout = 1000;

    public FakeHidStream() : base((HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(FakeHidDevice)))
    {
    }

    public ConcurrentQueue<byte> Statuses { get; } = new();
    public ConcurrentQueue<byte[]> InputReports { get; } = new();
    public Dictionary<byte, byte[]> FeatureResponses { get; } = [];
    public List<byte> FeatureRequestIds { get; } = [];
    public Action<byte[]>? WriteHandler { get; set; }
    public Action? ReadHandler { get; set; }
    public List<byte[]> OutputReports { get; } = [];
    public List<byte[]> FeatureReports { get; } = [];
    public int WriteCount { get; private set; }
    public int ResetCount { get; private set; }

    public override int ReadTimeout
    {
        get => _readTimeout;
        set => _readTimeout = value;
    }

    public override int WriteTimeout
    {
        get => _writeTimeout;
        set => _writeTimeout = value;
    }

    public override void GetFeature(byte[] buffer, int offset, int count)
    {
        byte reportId = buffer[offset];
        FeatureRequestIds.Add(reportId);
        if (reportId == 0xC0)
        {
            buffer[offset + 1] = Statuses.TryDequeue(out byte status) ? status : (byte)0x20;
            buffer[offset + 2] = 100;
            return;
        }

        if (FeatureResponses.TryGetValue(reportId, out byte[]? response))
        {
            response.CopyTo(buffer, offset);
            return;
        }

        if (reportId == 0xB0)
            return;

        throw new InvalidOperationException($"Unexpected feature report 0x{reportId:X2}.");
    }

    public override void SetFeature(byte[] buffer, int offset, int count)
    {
        FeatureReports.Add(buffer.AsSpan(offset, count).ToArray());
        if (buffer[offset] == 0xA1 && buffer[offset + 1] == 0x20)
            ResetCount++;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ReadHandler?.Invoke();
        if (ReadTimeout == 1)
            throw new TimeoutException();

        if (!InputReports.TryDequeue(out byte[]? report))
            throw new TimeoutException();

        report.CopyTo(buffer, offset);
        return report.Length;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        WriteCount++;
        byte[] report = buffer.AsSpan(offset, count).ToArray();
        OutputReports.Add(report);
        WriteHandler?.Invoke(report);
    }
}
