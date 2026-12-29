using FT260.Types;

namespace FT260.Interfaces;

/// <summary>Controller-level I2C operations backed by FT260 A1/C0 reports.</summary>
public interface IFt260I2cController
{
    /// <summary>Resets the FT260 I2C controller.</summary>
    void ResetI2c();

    /// <summary>Sets the FT260 I2C clock speed in kHz.</summary>
    void SetI2cClock(int clockKhz);

    /// <summary>Reads the current FT260 I2C controller status.</summary>
    Ft260I2cStatus GetI2cStatus();
}
