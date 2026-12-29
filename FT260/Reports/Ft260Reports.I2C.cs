﻿using FT260.Types;

namespace FT260.Reports
{
    public static partial class Ft260Reports
    {
        public const int MaximumI2cDataLength = 60;

        /// <summary>Creates a C0 Get I2C Status feature-input report (AN_394 section 4.5.1).</summary>
        public static byte[] CreateI2cStatusReport() =>
            [0xC0, 0, 0, 0, 0];


        /// <summary>Parses a C0 Get I2C Status feature-input report (AN_394 section 4.5.1).</summary>
        public static Ft260I2cStatus ParseI2cStatus(byte[] r) =>
            ValidateReport(r, 0xC0, 5)
                ? new(
                    (Ft260I2cBusStatus)r[1],
                    (ushort)(r[2] | r[3] << 8))
                : throw InvalidReport("Invalid I2C Status report.");



        /// <summary>Creates an I2C Write Request interrupt-output report (AN_394 section 4.5.2).</summary>
        public static byte[] CreateI2cWriteReport(
            byte slaveAddress,
            Ft260I2cFlags flags,
            ReadOnlySpan<byte> data)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(slaveAddress, (byte)0x7F);
            ArgumentOutOfRangeException.ThrowIfZero(data.Length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(data.Length, MaximumI2cDataLength);
            if (!Enum.IsDefined(flags))
                throw new ArgumentOutOfRangeException(nameof(flags), flags, "Unsupported I2C condition.");

            int payloadSize = (data.Length + 3) & ~3;

            byte[] report = new byte[4 + payloadSize];

            report[0] = (byte)(0xD0 + payloadSize / 4 - 1);
            report[1] = slaveAddress;
            report[2] = (byte)flags;
            report[3] = (byte)data.Length;

            data.CopyTo(report.AsSpan(4));

            return report;
        }


        /// <summary>Creates an I2C Read Request interrupt-output report (AN_394 section 4.5.3).</summary>
        public static byte[] CreateI2cReadReport(
            byte slaveAddress,
            Ft260I2cFlags flags,
            ushort length)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(slaveAddress, (byte)0x7F);
            ArgumentOutOfRangeException.ThrowIfZero(length);
            if (!Enum.IsDefined(flags))
                throw new ArgumentOutOfRangeException(nameof(flags), flags, "Unsupported I2C condition.");

            return [
                0xC2,
                slaveAddress,
                (byte)flags,
                (byte)length,
                (byte)(length >> 8)
            ];
        }


        /// <summary>Parses an I2C Input Report (AN_394 section 4.5.4).</summary>
        public static byte[] ParseI2cInputReport(byte[] report, int expectedLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedLength);

            if (report.Length < 2 || report[0] is < 0xD0 or > 0xDE)
                throw InvalidReport("Invalid I2C Input Report.");

            int length = report[1];
            int reportCapacity = (report[0] - 0xD0 + 1) * 4;
            if (length is < 1 or > MaximumI2cDataLength ||
                length > expectedLength ||
                length > report.Length - 2 ||
                length > reportCapacity)
                throw InvalidReport("Invalid I2C Input Report.");

            return report.AsSpan(2, length).ToArray();
        }



        public static void ValidateI2cOutputReport(byte[] report)
        {
            if (report.Length == 0)
                throw InvalidReport("I2C output report is empty.");

            if (report[0] == 0xC2)
            {
                if (report.Length != 5 ||
                    report[1] > 0x7F ||
                    !Enum.IsDefined((Ft260I2cFlags)report[2]) ||
                    (report[3] | report[4] << 8) == 0)
                    throw InvalidReport("Malformed C2 I2C read request.");

                return;
            }

            if (report[0] is < 0xD0 or > 0xDE ||
                report.Length < 5 ||
                report[1] > 0x7F ||
                !Enum.IsDefined((Ft260I2cFlags)report[2]))
                throw InvalidReport("Malformed I2C data report header.");

            int length = report[3];
            int reportCapacity = (report[0] - 0xD0 + 1) * 4;

            if (length is < 1 or > MaximumI2cDataLength ||
                length > reportCapacity ||
                report.Length != reportCapacity + 4)
                throw InvalidReport($"Malformed I2C data length {length} for report ID 0x{report[0]:X2}.");
        }
    }
}
