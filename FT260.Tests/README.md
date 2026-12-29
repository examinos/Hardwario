# FT260 projects

`FT260` contains the FT260 HID, I2C, and UART drivers. The I2C transport is
exposed to sensor libraries through the documented, minimal `IFt260I2c` contract.
The UART interface is exposed separately as `Ft260Uart` because the chip uses a
dedicated USB HID interface for UART. Sensor libraries are separate projects:
`MCP4725`, `INA219`, and `TMP112`. Each sensor library has its own project and
behavior tests (`MCP4725.Tests`, `INA219.Tests`, and `TMP112.Tests`); `FT260.Tests`
contains controller, I2C, and UART tests.

Create and open `Ft260Uart` to configure the UART (default 115200 8N1 with no
flow control), then use `Write(ReadOnlySpan<byte>)` and `Read(Span<byte>)` for
raw bytes. `Read` waits up to `TimeoutMs` for the first report, returns available
bytes without waiting to fill the supplied buffer, and buffers any remainder.
The FT260 UART is one serial connection, even where board wiring exposes it on
more than one pin pair. This API does not provide UART device addressing or
protocol-level framing. Use a higher-level protocol with coordinated transmitters
if multiple devices share the UART RX line.

Use `IFt260I2c.WriteOnChannel` or `WriteReadOnChannel` to select a Bridge I2C
branch and perform its transfer atomically. Register-oriented drivers can use the
`WriteRegister8`, `WriteRegister16`, `ReadRegister8`, and `ReadRegister16` helpers;
each selects the mux branch at `0x70` immediately before its device transfer.
`SelectChannel` remains available for explicit mux selection, but callers sharing
the transport must not separate it from a later transfer without synchronization.

`Ft260BehaviorTests` uses a fake HID stream and is safe to run without hardware.
`Ft260HardwareTests` communicates with the physical FT260 bridge and is tagged
with the `Hardware` test category. Those tests open the bridge through its
configured VID/PID, initialize the I2C clock at 100 kHz, inspect controller
reports, and briefly toggle the status LED before restoring its original state.
Run the `Hardware` category only with the intended device connected.
