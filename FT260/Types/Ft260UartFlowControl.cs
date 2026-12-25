namespace FT260.Types;

public enum Ft260UartFlowControl : byte
{
    Disabled = 0,
    RtsCts = 1,
    DtrDsr = 2,
    XonXoff = 3,
    NoFlowControl = 4
}

