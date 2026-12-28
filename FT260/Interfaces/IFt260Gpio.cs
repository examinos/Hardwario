using FT260.Types;

namespace FT260.Interfaces;

/// <summary>GPIO read and write operations for an FT260 device.</summary>
public interface IFt260Gpio
{
    /// <summary>Reads GPIO values and directions from feature report B0.</summary>
    Ft260GpioState GetGpioState();

    /// <summary>Writes GPIO values and directions using feature report B0.</summary>
    /// <param name="state">GPIO0-GPIO5 and GPIOA-GPIOH values and directions.</param>
    void SetGpioState(Ft260GpioState state);
}
