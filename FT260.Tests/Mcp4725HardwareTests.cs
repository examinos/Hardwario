using FT260;

namespace FT260.Tests;

[TestClass]
[TestCategory("Hardware")]
[DoNotParallelize]
public sealed class Mcp4725HardwareTests
{
    private const byte I2cMuxAddress = 0x70;
    private const byte I2cMuxChannel0 = 0x01;
    private const int ReferenceVoltageMillivolts = 3300;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void RespondsAndReturnsDacRegister()
    {
        using Ft260 bridge = OpenBridge();
        SelectMuxChannel0(bridge);

        byte address = Mcp4725.FindMcp4725Address(bridge);
        var dac = new Mcp4725(bridge, address, ReferenceVoltageMillivolts);
        ushort dacCode = dac.GetDacCode();

        TestContext.WriteLine($"MCP4725 at 0x{address:X2}: DAC code 0x{dacCode:X3}.");
    }

    [TestMethod]
    public void WriteChangesAndRestoresOriginalDacCode()
    {
        using Ft260 bridge = OpenBridge();
        SelectMuxChannel0(bridge);

        byte address = Mcp4725.FindMcp4725Address(bridge);
        var dac = new Mcp4725(bridge, address, ReferenceVoltageMillivolts);
        ushort originalCode = dac.GetDacCode();
        ushort testCode = originalCode == Mcp4725.MaximumDacCode
            ? (ushort)(Mcp4725.MaximumDacCode - 1)
            : (ushort)(originalCode + 1);
        int testVoltageMillivolts = (int)(((long)testCode * ReferenceVoltageMillivolts + Mcp4725.MaximumDacCode) / 4096);

        try
        {
            dac.SetVoltage(testVoltageMillivolts);
            ushort actualCode = dac.GetDacCode();
            Assert.AreEqual(testCode, actualCode, "MCP4725 did not return the changed DAC code.");
            TestContext.WriteLine($"MCP4725 at 0x{address:X2}: DAC code changed from 0x{originalCode:X3} to 0x{actualCode:X3}.");
        }
        finally
        {
            dac.SetDacCode(originalCode);
            ushort restoredCode = dac.GetDacCode();
            Assert.AreEqual(originalCode, restoredCode, "MCP4725 original DAC code was not restored.");
        }
    }

    private static void SelectMuxChannel0(Ft260 bridge)
    {
        bridge.Write(I2cMuxAddress, [I2cMuxChannel0]);
    }

    private static Ft260 OpenBridge()
    {
        var bridge = new Ft260();
        try
        {
            bridge.Open();
            return bridge;
        }
        catch
        {
            bridge.Dispose();
            throw;
        }
    }
}
