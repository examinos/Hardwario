namespace FT260.Types;

/// <summary>Decoded chip identification from the 0xA0 chip-version feature report.</summary>
/// <remarks>Bytes 1-2 contain the chip part number in big-endian order; bytes 3 and 4 contain the minor and major versions.</remarks>
public sealed record Ft260ChipVersion(
    ushort PartNumber,
    byte MinorVersion,
    byte MajorVersion);
