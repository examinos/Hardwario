namespace FT260.Types;

[Flags]
public enum Ft260ChipMode : byte
{
    None = 0,
    Dcnf0 = 1 << 0,
    Dcnf1 = 1 << 1
}

