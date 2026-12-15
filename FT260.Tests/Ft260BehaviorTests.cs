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

sealed class FakeHidDevice(FakeHidStream stream) : HidDevice
{
    public override string DevicePath => "fake-mi_00";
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
    public List<byte[]> OutputReports { get; } = [];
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
        if (buffer[offset] == 0xA1 && buffer[offset + 1] == 0x20)
            ResetCount++;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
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
