namespace FT260;

/// <summary>Decoded fields from the 0xB0 GPIO feature-input/output report.</summary>
/// <remarks>Byte 1 contains GPIO0-5 values (bit n is GPIO n); byte 2 contains their directions (0 input, 1 output). Byte 3 contains GPIOA-H values (bit 0=A through bit 7=H); byte 4 contains their directions with the same 0=input, 1=output encoding. Bits 6-7 of bytes 1-2 are not assigned to GPIO pins.</remarks>
public sealed record Ft260GpioState(
    byte Gpio0To5Values,
    byte Gpio0To5Directions,
    byte GpioAToHValues,
    byte GpioAToHDirections,
    byte[] RawReport);
