using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using FT260;
using HidSharp;

namespace FT260.Tests;

[TestClass]
public sealed class Ft260BehaviorTests
{
    [TestMethod]
    public void WriteDoesNotRetryByDefaultAfterTimeout()
    {
        var stream = new FakeHidStream();
        stream.WriteHandler = _ => throw new TimeoutException("simulated");
        using var driver = CreateDriver(stream);

        Assert.Throws<TimeoutException>(() => driver.Write(0x20, [0x01]));
        Assert.AreEqual(1, stream.WriteCount, "Default Write must not retry after timeout.");
    }

    [TestMethod]
    public void WriteRetriesOnceWhenExplicitlyRequested()
    {
        var stream = new FakeHidStream();
        stream.Statuses.Enqueue(0x20);
        stream.WriteHandler = _ =>
        {
            if (stream.WriteCount == 1)
                throw new TimeoutException("simulated");
        };
        using var driver = CreateDriver(stream);

        driver.Write(0x20, [0x01], retryTransientFailure: true);

        Assert.AreEqual(2, stream.WriteCount, "Explicit retry must perform one second attempt.");
        Assert.AreEqual(1, stream.ResetCount, "Explicit retry must reset I2C before the second attempt.");
    }

    [TestMethod]
    public void WriteUsesExactHidReportLengthAndSevenBitAddress()
    {
        var stream = new FakeHidStream();
        using var driver = CreateDriver(stream);

        driver.Write(0x60, [0x40, 0x80, 0x00]);

        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x60, 0x06, 0x03, 0x40, 0x80, 0x00 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void SelectChannelWritesTheMuxControlByteForEachBranch()
    {
        var stream = new FakeHidStream();
        using var driver = CreateDriver(stream);

        driver.SelectChannel(Ft260I2cChannel.Channel0);
        driver.SelectChannel(Ft260I2cChannel.Channel1);

        Assert.AreEqual(2, stream.OutputReports.Count);
        CollectionAssert.AreEqual(new byte[] { 0xD0, 0x70, 0x06, 0x01, 0x01 }, stream.OutputReports[0]);
        CollectionAssert.AreEqual(new byte[] { 0xD0, 0x70, 0x06, 0x01, 0x02 }, stream.OutputReports[1]);
    }

    [TestMethod]
    public void SelectChannelRejectsUnsupportedEnumValue()
    {
        var stream = new FakeHidStream();
        using var driver = CreateDriver(stream);

        Assert.Throws<ArgumentOutOfRangeException>(() => driver.SelectChannel((Ft260I2cChannel)0x03));
        Assert.AreEqual(0, stream.OutputReports.Count);
    }

    [TestMethod]
    public void ReadUsesFiveByteHidRequestAndSevenBitAddress()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xD0, 0x03, 0x80, 0x00, 0x00]);
        using var driver = CreateDriver(stream);

        byte[] result = driver.Read(0x60, 3);

        CollectionAssert.AreEqual(new byte[] { 0x80, 0x00, 0x00 }, result);
        CollectionAssert.AreEqual(
            new byte[] { 0xC2, 0x60, 0x06, 0x03, 0x00 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void ReadFillsCallerBufferAndReturnsItsLength()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xD0, 0x03, 0x80, 0x00, 0xA5]);
        using var driver = CreateDriver(stream);
        IFt260I2c transport = driver;
        byte[] buffer = new byte[3];

        int bytesRead = transport.Read(0x60, buffer);

        Assert.AreEqual(3, bytesRead);
        CollectionAssert.AreEqual(new byte[] { 0x80, 0x00, 0xA5 }, buffer);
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
        using var driver = CreateDriver(stream);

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
        using var driver = CreateDriver(stream);

        driver.TimeoutMs = 321;

        Assert.AreEqual(321, stream.ReadTimeout, "ReadTimeout was not updated immediately.");
        Assert.AreEqual(321, stream.WriteTimeout, "WriteTimeout was not updated immediately.");
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.TimeoutMs = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.PreTransferDelayMs = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.InitialI2cClockKhz = 59);
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.InitialI2cClockKhz = 3401);
    }

    [TestMethod]
    public void UartConfigurationWritesDefault115200EightNOneWithoutFlowControl()
    {
        var stream = new FakeHidStream();
        using var driver = CreateUartDriver(stream);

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
        using var driver = CreateUartDriver(stream);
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
    public void UartWriteSplitsPayloadAtSixtyBytes()
    {
        var stream = new FakeHidStream();
        using var driver = CreateUartDriver(stream);
        byte[] payload = Enumerable.Range(0, 61).Select(value => (byte)value).ToArray();

        driver.Write(payload);

        Assert.AreEqual(2, stream.OutputReports.Count);
        Assert.AreEqual((byte)0xFE, stream.OutputReports[0][0]);
        Assert.AreEqual((byte)60, stream.OutputReports[0][1]);
        CollectionAssert.AreEqual(payload[..60], stream.OutputReports[0][2..]);
        CollectionAssert.AreEqual(new byte[] { 0xF0, 0x01, 60 }, stream.OutputReports[1]);
    }

    [TestMethod]
    public void UartReadRetainsBytesNotCopiedToTheFirstBuffer()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xF0, 0x03, 0x10, 0x20, 0x30]);
        using var driver = CreateUartDriver(stream);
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
        using var driver = CreateUartDriver(stream);
        IFt260Uart uart = driver;

        byte[] result = uart.Read();

        CollectionAssert.AreEqual(new byte[] { 0x10, 0x20, 0x30 }, result);
    }

    [TestMethod]
    public void UartReadRejectsMalformedInputReport()
    {
        var stream = new FakeHidStream();
        stream.InputReports.Enqueue([0xF0, 0x05, 0x01, 0x02]);
        using var driver = CreateUartDriver(stream);

        Assert.Throws<Ft260Exception>(() => driver.Read(new byte[8]));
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
        using var driver = CreateUartDriver(stream);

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
        CollectionAssert.AreEqual(new byte[] { 0xF0, 0x01, 0x24 }, stream.OutputReports.Single());
    }

    [TestMethod]
    public void UartConfigurationRejectsZeroBaudRate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Ft260Uart(new FakeHidDevice(new FakeHidStream()), new Ft260UartConfiguration(BaudRate: 0)));
    }

    private static Ft260Uart CreateUartDriver(FakeHidStream stream)
    {
        var driver = new Ft260Uart(new FakeHidDevice(stream, "fake-mi_01"));
        typeof(Ft260Uart)
            .GetField("_stream", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(driver, stream);
        return driver;
    }

    private static Ft260 CreateDriver(FakeHidStream stream)
    {
        var device = new FakeHidDevice(stream);
        var driver = new Ft260(device)
        {
            PreTransferDelayMs = 0
        };

        typeof(Ft260)
            .GetField("_stream", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(driver, stream);
        return driver;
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
        if (reportId == 0xC0)
        {
            buffer[offset + 1] = Statuses.TryDequeue(out byte status) ? status : (byte)0x20;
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
