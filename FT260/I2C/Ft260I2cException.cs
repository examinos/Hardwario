using FT260.Types;

namespace FT260;

public sealed class Ft260I2cException(Ft260I2cStatus status) : Ft260Exception(CreateMessage(status))
{
    public Ft260I2cStatus Status { get; } = status;

    private static string CreateMessage(Ft260I2cStatus status)
    {
        List<string> errors = [];

        if (status.AddressNotAcknowledged)
            errors.Add("adresa nebyla potvrzena (NACK)");
        if (status.DataNotAcknowledged)
            errors.Add("data nebyla potvrzena (NACK)");
        if (status.ArbitrationLost)
            errors.Add("ztracena arbitráž");
        if (errors.Count == 0)
            errors.Add("obecná chyba řadiče");

        return $"FT260 I2C chyba: {string.Join(", ", errors)}; status={status}.";
    }
}
