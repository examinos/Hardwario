﻿using FT260.Types;

namespace FT260.Reports
{
    public static partial class Ft260Reports
    {
        /// <summary>Creates a B0 GPIO Write Request feature-output report (AN_394 section 4.7.1).</summary>
        public static byte[] CreateGpioWriteReport(Ft260GpioState state) =>
            [
                0xB0,
                (byte)state.Values,
                (byte)state.Directions,
                (byte)state.ExtendedValues,
                (byte)state.ExtendedDirections
            ];



        /// <summary>Creates a B0 GPIO Read Request feature-input report (AN_394 section 4.7.2).</summary>
        public static byte[] CreateGpioReadReport() =>
            [0xB0, 0, 0, 0, 0];


        /// <summary>Parses a B0 GPIO Read Request feature-input report (AN_394 section 4.7.2).</summary>
        public static Ft260GpioState ParseGpioState(byte[] report) =>
            ValidateReport(report, 0xB0, 5)
                ? new(
                    (Ft260GpioPins)(report[1] & 0x3F),
                    (Ft260GpioPins)(report[2] & 0x3F),
                    (Ft260GpioEx)report[3],
                    (Ft260GpioEx)report[4])
                : throw InvalidReport("Invalid GPIO report.");



        /// <summary>Parses a B1 Interrupt Input Report (AN_394 section 4.8).</summary>
        public static Ft260InterruptStatus ParseInterruptStatus(byte[] report) =>
            ValidateReport(report, 0xB1, 3)
                ? new(
                    (report[1] & 0x01) != 0,
                    (Ft260UartInterruptFlags)(report[2] & 0x0F))
                : throw InvalidReport("Invalid Interrupt report.");
    }
}
