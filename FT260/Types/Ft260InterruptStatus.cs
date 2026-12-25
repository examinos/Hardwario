namespace FT260.Types;

/// <summary>Decoded fields from the 0xB1 interrupt-input report.</summary>
public sealed record Ft260InterruptStatus(
    bool ExternalInterrupt,
    Ft260UartInterruptFlags UartInterrupts);

