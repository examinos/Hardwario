﻿using FT260.Types;

namespace FT260.Reports
{
    public static partial class Ft260Reports
    {
        /// <summary>Creates a feature-input buffer for A0 Chip Version (AN_394 section 4.4.1).</summary>
        public static byte[] CreateChipVersionReport() =>
            [0xA0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

        /// <summary>Validates and decodes the A0 Chip Version feature input (AN_394 section 4.4.1).</summary>
        public static Ft260ChipVersion ParseChipVersion(byte[] r) => ValidateReport(r, 0xA0, 13)
            ? new((ushort)(r[1] << 8 | r[2]), r[3], r[4])
            : throw InvalidReport("Invalid Chip Version report.");




        /// <summary>Creates a feature-input buffer for A1 Get System Status (AN_394 section 4.4.2).</summary>
        public static byte[] CreateSystemStatusReport() =>
            [0xA1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

        /// <summary>Decodes A1 Get System Status (AN_394 section 4.4.2): status bytes 1-14 and reserved bytes 15-25.</summary>
        public static Ft260SystemStatus ParseSystemStatus(byte[] report) => ValidateReport(report, 0xA1, 26)
            ? new (
                (Ft260ChipMode)report[1], 
                (Ft260SystemClock)report[2], 
                report[3] != 0, 
                report[4] != 0, 
                report[5] != 0,
                (Ft260UartFlowControl)report[6], 
                report[7] != 0,
                (Ft260Gpio2Function)report[8], 
                (Ft260GpioAFunction)report[9], 
                (Ft260GpioGFunction)report[10],
                report[11] != 0, 
                report[12] != 0,
                (Ft260InterruptTriggerCondition)(report[13] & 0x03),
                (Ft260InterruptLevelDuration)((report[13] >> 2) & 0x03),
                report[14] != 0)
            : throw InvalidReport("Invalid System Status report.");



        /// <summary>Creates an A1 Set System Clock feature-output report (AN_394 section 4.4.3).</summary>
        public static byte[] CreateSetSystemClockReport(Ft260SystemClock clock) =>
            [0xA1, 0x01, (byte)clock];


        /// <summary>Creates an A1 Set I2C Mode feature-output report (AN_394 section 4.4.4).</summary>
        public static byte[] CreateSetI2cModeReport(bool enabled) =>
            [0xA1, 0x02, enabled ? (byte)1 : (byte)0];


        /// <summary>Creates an A1 Set UART Mode feature-output report (AN_394 section 4.4.5).</summary>
        public static byte[] CreateSetUartModeReport(Ft260UartFlowControl mode) =>
            [0xA1, 0x03, (byte)mode];


        /// <summary>Creates an A1 Enable Interrupt/Wake Up feature-output report (AN_394 section 4.4.6).</summary>
        public static byte[] CreateEnableInterruptWakeupReport(bool enabled) =>
            [0xA1, 0x05, enabled ? (byte)1 : (byte)0];


        /// <summary>Creates an A1 Select GPIO2 Function feature-output report (AN_394 section 4.4.7).</summary>
        public static byte[] CreateSelectGpio2FunctionReport(Ft260Gpio2Function function) =>
            [0xA1, 0x06, (byte)function];


        /// <summary>Creates an A1 Enable UART DCD RI feature-output report (AN_394 section 4.4.8).</summary>
        public static byte[] CreateEnableUartDcdRiReport(bool enabled) =>
            [0xA1, 0x07, enabled ? (byte)1 : (byte)0];


        /// <summary>Creates an A1 Select GPIOA Function feature-output report (AN_394 section 4.4.9).</summary>
        public static byte[] CreateSelectGpioAFunctionReport(Ft260GpioAFunction function) =>
            [0xA1, 0x08, (byte)function];


        /// <summary>Creates an A1 Select GPIOG Function feature-output report (AN_394 section 4.4.10).</summary>
        public static byte[] CreateSelectGpioGFunctionReport(Ft260GpioGFunction function) =>
            [0xA1, 0x09, (byte)function];


        /// <summary>Creates an A1 Set Interrupt Trigger Condition feature-output report (AN_394 section 4.4.11).</summary>
        public static byte[] CreateSetInterruptTriggerConditionReport(
            Ft260InterruptTriggerCondition condition,
            Ft260InterruptLevelDuration duration) =>
            [0xA1, 0x0A, (byte)condition, (byte)duration];


        /// <summary>Creates an A1 Set Suspend Out Polarity feature-output report (AN_394 section 4.4.12).</summary>
        public static byte[] CreateSetSuspendOutPolarityReport(bool activeLow) =>
            [0xA1, 0x0B, activeLow ? (byte)1 : (byte)0];


        /// <summary>Creates an A1 Enable UART RI Wakeup feature-output report (AN_394 section 4.4.13).</summary>
        public static byte[] CreateEnableUartRiWakeupReport(bool enabled) =>
            [0xA1, 0x0C, enabled ? (byte)1 : (byte)0];


        /// <summary>Creates an A1 Set UART RI Wakeup Config feature-output report (AN_394 section 4.4.14).</summary>
        public static byte[] CreateSetUartRiWakeupConfigReport(Ft260UartRiWakeup config) =>
            [0xA1, 0x0D, (byte)config];


        /// <summary>Creates an A1 I2C Reset feature-output report (AN_394 section 4.4.15).</summary>
        public static byte[] CreateI2cResetReport() =>
            [0xA1, 0x20];


        /// <summary>Creates an A1 Set I2C Clock Speed feature-output report (AN_394 section 4.4.16).</summary>
        /// <param name="speedKHz">I2C clock speed in kHz (60–3400).</param>
        /// <exception cref="ArgumentOutOfRangeException">Clock speed is outside the supported range.</exception>
        public static byte[] CreateSetI2cClockSpeedReport(ushort speedKHz) =>
            speedKHz is >= 60 and <= 3400
                ? [0xA1, 0x22, (byte)speedKHz, (byte)(speedKHz >> 8)]
                : throw new ArgumentOutOfRangeException(nameof(speedKHz), speedKHz, "I2C clock speed must be between 60 and 3400 kHz.");




        /// <summary>Creates an A1 UART Reset feature-output report (AN_394 section 4.4.17).</summary>
        public static byte[] CreateUartResetReport() =>
            [0xA1, 0x40];


        /// <summary>Creates an A1 Configure UART feature-output report (AN_394 section 4.4.18).</summary>
        public static byte[] CreateConfigureUartReport(
            Ft260UartFlowControl flowControl,
            uint baudRate,
            Ft260UartDataBits dataBits,
            Ft260UartParity parity,
            Ft260UartStopBits stopBits,
            bool breaking) =>
            baudRate is >= 1200 and <= 12_000_000
                ? [
                    0xA1, 0x41,
            (byte)flowControl,
            (byte)baudRate,
            (byte)(baudRate >> 8),
            (byte)(baudRate >> 16),
            (byte)(baudRate >> 24),
            (byte)dataBits,
            (byte)parity,
            (byte)stopBits,
            breaking ? (byte)1 : (byte)0
                  ]
                : throw new ArgumentOutOfRangeException(nameof(baudRate), baudRate, "UART baud rate must be between 1200 and 12000000.");


        /// <summary>Creates an A1 Set UART Baud Rate feature-output report (AN_394 section 4.4.19).</summary>
        public static byte[] CreateSetUartBaudRateReport(uint baudRate) =>
            baudRate is >= 1200 and <= 12_000_000
                ? [0xA1, 0x42, (byte)baudRate, (byte)(baudRate >> 8), (byte)(baudRate >> 16), (byte)(baudRate >> 24)]
                : throw new ArgumentOutOfRangeException(nameof(baudRate), baudRate, "UART baud rate must be between 1200 and 12000000.");


        /// <summary>Creates an A1 Set UART Data Bit feature-output report (AN_394 section 4.4.20).</summary>
        public static byte[] CreateSetUartDataBitsReport(Ft260UartDataBits dataBits) =>
            [0xA1, 0x43, (byte)dataBits];


        /// <summary>Creates an A1 Set UART Parity feature-output report (AN_394 section 4.4.21).</summary>
        public static byte[] CreateSetUartParityReport(Ft260UartParity parity) =>
            [0xA1, 0x44, (byte)parity];


        /// <summary>Creates an A1 Set UART Stop Bit feature-output report (AN_394 section 4.4.22).</summary>
        public static byte[] CreateSetUartStopBitsReport(Ft260UartStopBits stopBits) =>
            [0xA1, 0x45, (byte)stopBits];


        /// <summary>Creates an A1 Set UART Breaking feature-output report (AN_394 section 4.4.23).</summary>
        public static byte[] CreateSetUartBreakingReport(bool breaking) =>
            [0xA1, 0x46, breaking ? (byte)1 : (byte)0];


        /// <summary>Creates an A1 Set UART XON/XOFF feature-output report (AN_394 section 4.4.24).</summary>
        public static byte[] CreateSetUartXonXoffReport(byte xon, byte xoff) =>
            [0xA1, 0x49, xon, xoff];

    }
}
