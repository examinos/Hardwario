namespace FT260.Types;

[Flags]
public enum Ft260GpioEx : byte
{
    None = 0,
    GpioA = 1 << 0,
    GpioB = 1 << 1,
    GpioC = 1 << 2,
    GpioD = 1 << 3,
    GpioE = 1 << 4,
    GpioF = 1 << 5,
    GpioG = 1 << 6,
    GpioH = 1 << 7
}

