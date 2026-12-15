# FT260 tests

`Ft260BehaviorTests` uses a fake HID stream and is safe to run without hardware.

`Ft260HardwareTests` communicates with the physical FT260 bridge and is tagged
with the `Hardware` test category. The category annotations distinguish these
hardware tests from the fake-HID unit tests in Test Explorer. Select the
`Hardware` category when running tests against a connected bridge; running those
tests accesses and can briefly change physical hardware.

The hardware tests open the bridge through the default FT260 VID/PID, which
initializes the controller and sets its I2C clock to 100 kHz. They read the
chip-version feature report and I2C status. The LED test briefly toggles the
bridge status LED and restores its original state, including when an assertion
fails. MCP4725-specific hardware tests are in `Mcp4725HardwareTests`. They select
mux channel 0 by writing `0x01` to address `0x70`, then use `Mcp4725` to scan
addresses `0x60`-`0x67`, read the DAC code, and test a volatile `SetVoltage` change
that is restored in a `finally` block. `Mcp4725BehaviorTests` covers voltage-to-code
conversion and address discovery without hardware. The driver writes command
`0x40`, not EEPROM command `0x60`.
