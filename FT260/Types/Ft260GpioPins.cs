namespace FT260.Types;

[Flags]
public enum Ft260GpioPins : byte
{
    None = 0,
    Gpio0 = 1 << 0,
    Gpio1 = 1 << 1,
    Gpio2 = 1 << 2,
    Gpio3 = 1 << 3,
    Gpio4 = 1 << 4,
    Gpio5 = 1 << 5
}

