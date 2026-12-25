namespace FT260.Reports
{
    public static partial class Tf260Reports
    {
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
            ArgumentOutOfRangeException.ThrowIfGreaterThan(data.Length, 60);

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

            return [
                0xC2,
                slaveAddress,
                (byte)flags,
                (byte)length,
                (byte)(length >> 8)
            ];
        }


        /// <summary>Parses an I2C Input Report (AN_394 section 4.5.4).</summary>
        public static byte[] ParseI2cInputReport(byte[] report) =>
            report.Length >= 2 &&
            report[0] is >= 0xD0 and <= 0xDE &&
            report[1] <= report.Length - 2 &&
            report[1] <= (report[0] - 0xD0 + 1) * 4
                ? report.AsSpan(2, report[1]).ToArray()
                : throw InvalidReport("Invalid I2C Input Report.");
    }
}
