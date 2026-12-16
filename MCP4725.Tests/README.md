# MCP4725 projects

`MCP4725` is the DAC driver library. It references `FT260` only for the small
`IFt260I2c` transport contract. `MCP4725.Tests` contains DAC behavior tests and
hardware integration tests; the latter are tagged `Hardware` and can change the
connected device's volatile DAC setting. Those tests select mux channel 0 at
address `0x70`, scan `0x60`-`0x67`, and restore the original DAC code in a
`finally` block. Run the `Hardware` category only with the intended hardware
connected. Normal behavior tests do not require hardware.

The driver uses `Mcp4725PowerDownMode` to select normal output, 1 kOhm, 100 kOhm,
or high-impedance power-down behavior. `ReadState()` returns the volatile DAC code,
mode, ready state, and power-on-reset status. `SetDacCode(code, mode)` only updates
volatile registers. EEPROM writes are deliberately explicit via `WriteEeprom(code, mode)`
because the EEPROM has limited write endurance; `ReadEepromState()` reads its saved
code and mode. Ordinary `SetVoltage` and `SetDacCode` calls never write EEPROM.
