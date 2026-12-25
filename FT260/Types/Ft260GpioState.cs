namespace FT260.Types;

/// <summary>GPIO values and directions (AN_394 section 4.7).</summary>
public sealed record Ft260GpioState(
    Ft260Gpio Values,
    Ft260Gpio Directions,
    Ft260GpioEx ExtendedValues,
    Ft260GpioEx ExtendedDirections);

