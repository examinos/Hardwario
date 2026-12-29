# FT260 low-level report layer

Reference: [FTDI AN_394 User Guide for FT260, v1.3](https://www.ftdichip.com/Support/Documents/AppNotes/AN_394_User_Guide_for_FT260.pdf), especially sections 4.1-4.8. Offsets below include the report ID at byte 0.

The report API, enums, and decoded status records are organized as individual source files in `Reports/`. `Reports/Ft260Reports.cs` and its partials contain report builders, validators, and parsers organized in the order of AN_394 sections 4.4-4.8. `Ft260` represents one physical device and exposes separate `I2c`, `Gpio`, `System`, and `Uart` capability objects. I2C, GPIO, and system operations share HID interface 0 internally; UART uses HID interface 1. The shared streams and lifecycle are implementation details of the composed HID transports, not inheritance exposed by the capability classes. AN_394 specifies a maximum HID report size of 64 bytes including the ID; individual data report IDs select smaller payload capacities. Multi-byte numbers specified by the guide are little-endian.

## Report ID catalog (AN_394 §4.3)

| ID | AN_394 type / direction | Structure and implementation |
|---|---|---|
| `A0` | Feature input | Chip code; `GetChipVersion()` returns the decoded `Ft260ChipVersion` record and raw report. |
| `A1` | Feature input / feature output | System status / system setting requests; `GetSystemStatus`, `SetSystemRequest`. |
| `B0` | Feature input / feature output | GPIO read/write state; `GetGpioState`, `BuildGpioReport`, `SetFeatureReport`. |
| `B1` | Interrupt input (UART interface) | UART/external interrupt flags; validated and queued as `Ft260UartInterruptStatus` while reading UART data. |
| `C0` | Feature input | I2C status; `GetI2cStatus()`. |
| `C2` | Interrupt output | I2C read request; `BuildI2cReadRequest`. |
| `D0`-`DE` | Interrupt input / interrupt output | I2C read data / write request; 4-60-byte capacity in four-byte steps. |
| `E0` | Feature input | UART settings/status; `GetUartStatus()`. |
| `E2` | Feature input | UART RI and DCD state; `GetModemStatus()`. |
| `F0`-`FE` | Interrupt input / interrupt output | UART receive/transmit data; 4-60-byte capacity in four-byte steps. |

AN_394 v1.3 does not list `DF`; the enum retains it for compatibility, but this library does not assign it a documented structure or use it for overflow. `C1` and `E1` are not listed. For data reports, ID `D0+n` or `F0+n` selects capacity `4*(n+1)` bytes. Thus IDs D0/D1/.../DE and F0/F1/.../FE have capacities 4/8/.../60 bytes. The length field gives the valid payload length, which must not exceed the selected capacity. Builders return a compact buffer containing the header and valid bytes; any unused capacity is not part of the valid payload.

`Ft260I2cCondition` values documented by AN_394 for byte 2 are `00` no condition, `02` START, `03` repeated START, `04` STOP, and `06` START_AND_STOP. Repeated START does not send master code in High-Speed mode. `07` is retained in the API for compatibility but is not specified in AN_394 v1.3; its device behavior is not guaranteed. I2C addresses in this API are unshifted 7-bit values (`00`-`7F`).

## Byte layouts and values

### Feature reports

| ID / direction | Byte offset | Meaning and allowed values |
|---|---:|---|
| `A0` Feature In | 0 | Report ID `A0`. |
| | 1-2 | Chip part number; example `02 60` = `0x0260`. |
| | 3 | Minor version; example `02`. |
| | 4 | Major version; example `00`. Together example bytes 1-4 are chip code `0260 0200`. |
| | 5-12 | Reserved. |
| `A1` Feature In (status) | 0 | Report ID `A1`. |
| | 1 | `chip_mode`: bit 0 = DCNF0 pin, bit 1 = DCNF1 pin. |
| | 2 | `clk_ctl`: 0 = 12 MHz, 1 = 24 MHz, 2 = 48 MHz. |
| | 3 | Suspend: 0 = not suspended, 1 = suspended. |
| | 4 | PWREN/ready: 0 = not ready (suspended or before USB enumeration), 1 = ready. |
| | 5 | I2C enabled: 0 = disabled, 1 = enabled. |
| | 6 | UART mode: 0 = off/GPIO, 1 = RTS/CTS, 2 = DTR/DSR, 3 = XON/XOFF, 4 = no flow control. |
| | 7 | HID-over-I2C: 0 = not configured, 1 = configured and operating as HID-over-I2C bridge. |
| | 8 | GPIO2 function: 0 = GPIO, 1 = SUSPOUT, 2 = PWREN# (active low), 4 = TX_LED. |
| | 9 | GPIOA function: 0 = GPIO, 3 = TX_ACTIVE, 4 = TX_LED. |
| | 10 | GPIOG function: 0 = GPIO, 2 = PWREN# (active low), 5 = RX_LED, 6 = BCD_DET. |
| | 11 | Suspend output polarity: 0 = active high, 1 = active low. |
| | 12 | Interrupt wakeup: 0 = disabled (pin is GPIO3), 1 = enabled (pin is interrupt/wakeup). |
| | 13 | `intr_cond`: bits 1:0 trigger (00 rising edge, 01 high level, 10 falling edge, 11 low level); bits 3:2 level duration (01 = 1 ms, 10 = 5 ms, 11 = 30 ms). Duration applies to level triggers. |
| | 14 | Power saving: 0 = disabled, 1 = enabled; after 5 seconds idle the system clock switches to 30 kHz. |
| | 15-25 | Reserved. The parser requires through byte 25; bytes after that are not assigned by this guide. |
| `B0` Feature In/Out | 0 | Report ID `B0`. |
| | 1 | GPIO0-5 values in bits 0-5 (bit n = GPIO n); bits 6-7 are not assigned to GPIO pins. |
| | 2 | GPIO0-5 directions: bit n = 0 input, 1 output. Bits 6-7 are not assigned to GPIO pins. |
| | 3 | GPIOA-H values: bit 0=A, 1=B, 2=C, 3=D, 4=E, 5=F, 6=G, 7=H. |
| | 4 | GPIOA-H directions in the same bit order: 0 input, 1 output. |
| `C0` Feature In | 0 | Report ID `C0`. |
| | 1 | I2C bus status: bit 0 controller busy (when set, other status bits are invalid); bit 1 error; bit 2 slave address NACK; bit 3 data NACK; bit 4 arbitration lost; bit 5 controller idle; bit 6 bus busy. Bit 7 is not defined by the guide. |
| | 2-3 | I2C bus-clock frequency in kHz, unsigned 16-bit little-endian (documented operating range 60-3400 kHz). |
| | 4 | Reserved. |
| `E0` Feature In | 0 | Report ID `E0`. |
| | 1 | UART flow control: 0 = off/GPIO, 1 = RTS/CTS, 2 = DTR/DSR, 3 = XON/XOFF, 4 = no flow control. |
| | 2-5 | Baud rate, unsigned 32-bit little-endian; documented range 1200-12,000,000 baud. |
| | 6 | Data bits: `07` = 7, `08` = 8. |
| | 7 | Parity: 0 = none, 1 = odd, 2 = even, 3 = high/mark, 4 = low/space. |
| | 8 | Stop bits: 0 = one, 2 = two. |
| | 9 | Break: 0 = off, 1 = on (TXD held in spacing state). |
| `E2` Feature In | 0 | Report ID `E2`. |
| | 1 | Bit 0 = UART DCD state; bit 1 = UART RI state. Other bits are not assigned by the guide. |
| `B1` Interrupt In | 0 | Report ID `B1`. |
| | 1 | Bit 0 = external interrupt status. |
| | 2 | Bit 0 = DCD interrupt occurred; bit 1 = DCD state; bit 2 = RI interrupt occurred; bit 3 = RI state. Other bits are not assigned by the guide. |

### Interrupt data reports

| ID / direction | Byte offset | Meaning and constraints |
|---|---:|---|
| `C2` Interrupt Out | 0 | Report ID `C2`. |
| | 1 | 7-bit I2C slave address (`00`-`7F`). |
| | 2 | I2C condition: `00`, `02`, `03`, `04`, or `06` as described above. |
| | 3-4 | Requested read length, unsigned 16-bit little-endian. |
| `D0`-`DE` Interrupt Out (I2C write) | 0 | Report ID selects maximum data capacity: `(ID - D0 + 1) * 4`, from 4 to 60 bytes. |
| | 1 | 7-bit I2C slave address (`00`-`7F`). |
| | 2 | I2C condition (`00`, `02`, `03`, `04`, `06`; `07` is not specified by AN_394 v1.3). |
| | 3 | Valid payload length, at least 1 and no greater than the ID capacity. |
| | 4 onward | Write payload; only `length` bytes are valid. A payload longer than 60 bytes is split across consecutive reports by the caller. |
| `D0`-`DE` Interrupt In (I2C read data) | 0 | Report ID indicates payload capacity; actual valid length is in byte 1. |
| | 1 | Valid payload length (1 through the ID capacity). |
| | 2 onward | Read data; only `length` bytes are valid. The response follows a `C2` request and may span multiple reports. |
| `F0`-`FE` Interrupt Out (UART write) | 0 | Report ID selects maximum data capacity: `(ID - F0 + 1) * 4`, from 4 to 60 bytes. |
| | 1 | Valid payload length, at least 1 and no greater than the ID capacity. |
| | 2 onward | UART transmit bytes; only `length` bytes are valid. Longer writes are split across reports. |
| `F0`-`FE` Interrupt In (UART receive) | 0 | Report ID indicates payload capacity; actual valid length is in byte 1. |
| | 1 | Valid payload length (1 through the ID capacity). |
| | 2 onward | UART receive bytes; only `length` bytes are valid. |

The report-ID capacity formula comes from the guide's stated 4-byte increments; the parser checks both the length field and the capacity selected by the ID. `DF` is deliberately not treated as an I2C data report because AN_394 v1.3 does not list it.

## A1 System Setting feature-output requests

For each request, byte 0 is `A1`, byte 1 is the request ID, and parameters start at byte 2. `BuildSystemRequest` emits a zero-padded 64-byte report; it checks that the request ID is catalogued and the parameter buffer fits, but leaves request-specific value/length validation to the caller. The rows below describe only request structures explicitly documented in AN_394 v1.3.

| Request | Parameter bytes and values |
|---|---|
| `01` Set System Clock | Byte 2: 0 = 12 MHz, 1 = 24 MHz, 2 = 48 MHz. |
| `02` Set I2C Mode | Byte 2: 0 = disabled (DIO5=>GPIO0, DIO6=>GPIO1), 1 = enabled (DIO5=SCL, DIO6=SDA). |
| `03` Set UART Mode | Byte 2: 0 = off and UART pins become GPIO; 1 = RTS/CTS (GPIOB=RTSN, GPIOE=CTSN); 2 = DTR/DSR (GPIOF=DTRN, GPIOH=DSRN); 3 = XON/XOFF; 4 = no flow control. XON defaults to `11`, XOFF to `13`; request `49` changes them. |
| `05` Enable Interrupt/Wakeup | Byte 2: 0 = disable interrupt/wakeup and switch pin to GPIO3; 1 = enable interrupt/wakeup and disable GPIO3. |
| `06` Select GPIO2 Function | Byte 2: 0 = GPIO, 1 = SUSPOUT, 2 = PWREN# (active low), 4 = TX_LED. |
| `07` Enable UART DCD/RI | Byte 2: 0 = disable DCD/RI and switch pins to GPIO4/GPIO5; 1 = enable DCD/RI pins. |
| `08` Select GPIOA Function | Byte 2: 0 = GPIO, 3 = TX_ACTIVE, 4 = TX_LED. |
| `09` Select GPIOG Function | Byte 2: 0 = GPIO, 2 = PWREN# (active low), 5 = RX_LED, 6 = BCD_DET. |
| `0A` Set Interrupt Trigger Condition | Byte 2: trigger type 0 = rising edge, 1 = high level, 2 = falling edge, 3 = low level. Byte 3: level duration 1 = 1 ms, 2 = 5 ms, 3 = 30 ms; used only for high/low level triggers. |
| `0B` Set Suspend Output Polarity | Byte 2: 0 = active high, 1 = active low. |
| `0C` Enable UART RI Wakeup | Byte 2: 0 = disabled, 1 = enabled. |
| `0D` Set UART RI Wakeup Config | Byte 2: 0 = rising edge, 1 = falling edge (default). |
| `20` I2C Reset | No parameter bytes; resets the I2C master controller. |
| `22` Set I2C Clock Speed | Bytes 2-3: unsigned 16-bit little-endian speed in kHz, range 60-3400. An unsupported speed falls back to 100 kHz. |
| `40` UART Reset | No parameter bytes; resets the UART controller. |
| `41` Configure UART | Byte 2 flow control (0-4 as for request `03`); bytes 3-6 unsigned 32-bit little-endian baud (1200-12,000,000); byte 7 data bits (`07` or `08`); byte 8 parity (0-4); byte 9 stop bits (0 or 2); byte 10 break (0 or 1). |
| `42` Set UART Baud Rate | Bytes 2-5 unsigned 32-bit little-endian baud, range 1200-12,000,000. |
| `43` Set UART Data Bit | Byte 2: `07` = 7 data bits, `08` = 8 data bits. |
| `44` Set UART Parity | Byte 2: 0 = none, 1 = odd, 2 = even, 3 = high/mark, 4 = low/space. |
| `45` Set UART Stop Bit | Byte 2: 0 = one stop bit, 2 = two stop bits. |
| `46` Set UART Breaking | Byte 2: 0 = no break, 1 = break (TXD held in spacing state). |
| `49` Set UART XON/XOFF | Byte 2 = XON character; byte 3 = XOFF character. |

The catalog also contains `10`, `11`, `50`-`53`, and `61`-`65`. AN_394 v1.3 does not define their parameter layouts or value ranges, so this library lists those enum values without asserting wire semantics. Do not infer request validity merely from the presence of an enum member.

## API notes

`GetChipVersion`, `GetSystemStatus`, `GetGpioState`, `GetI2cStatus`, `GetUartStatus`, and `GetModemStatus` read their feature reports individually and return typed decoded results. System and chip-version records preserve the raw report where applicable. UART interrupt reports are queued as typed `Ft260UartInterruptStatus` values. Data report helpers validate I2C/UART report IDs, capacities, and length fields. Feature report transport helpers remain available for less common reports and request codes.

Raw reads can consume an input report awaited by a higher-level operation; raw writes bypass high-level sequencing and I2C status handling. Do not mix raw and high-level transfers concurrently on the same interface. AN_394 defines chip capabilities, not the Bridge Module's PCB routing: whether a pin/function is physically available depends on that board's wiring.
